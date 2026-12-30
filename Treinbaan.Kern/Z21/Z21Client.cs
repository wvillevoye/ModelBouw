using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Treinbaan.Baan;

namespace Treinbaan.Z21;

/// <summary>Eén verbinding met de Z21 voor alle browsers. Houdt bij wat de Z21 meldt.</summary>
public sealed class Z21Client(InstellingenOpslag opslag, ILogger<Z21Client> log) : BackgroundService
{
    public sealed record LocStand(int Stap = 0, bool Vooruit = true, uint Functies = 0)
    {
        public bool Functie(int nr) => (Functies >> nr & 1) != 0;
    }

    private static readonly TimeSpan Ritme = TimeSpan.FromSeconds(2);
    private readonly ConcurrentDictionary<int, LocStand> _locs = new();
    private readonly ConcurrentDictionary<int, int> _wissels = new();
    private readonly ConcurrentDictionary<int, bool> _melders = new();
    private readonly SemaphoreSlim _schakel = new(1, 1);
    private volatile UdpClient? _udp;
    private CancellationTokenSource _herstart = new();
    private DateTime _laatste = DateTime.MinValue;

    public bool Verbonden { get; private set; }
    public bool Spanning { get; private set; }
    public bool Kortsluiting { get; private set; }
    public bool Gestopt { get; private set; }
    public SysteemStatus? Status { get; private set; }
    public event Action? Gewijzigd;
    /// <summary>De Z21 meldt de stand van een loc, ook als een andere regelaar die veranderde.</summary>
    public event Action<int, LocStand>? LocGemeld;
    /// <summary>Iemand stopt alles. Komt voor de opdracht zelf, zodat niets daarna nog snelheid geeft.</summary>
    public event Action? Ingegrepen;
    /// <summary>Alleen in de demo: hier meldt het plan waar de treinen zijn.</summary>
    public Z21Simulator? Nagebootst { get; private set; }

    public LocStand Loc(int adres) => _locs.GetValueOrDefault(adres) ?? new LocStand();

    /// <summary>null = de Z21 weet de stand nog niet.</summary>
    public bool? Afbuigend(Wissel w) => _wissels.GetValueOrDefault(w.Adres) switch { 1 => !w.Omgekeerd, 2 => w.Omgekeerd, _ => null };

    /// <summary>Is dit baanvak bezet? Adres 1 = module 1 ingang 1, adres 9 = module 2 ingang 1. null = onbekend.</summary>
    public bool? Bezet(int adres) => _melders.TryGetValue(adres, out var b) ? b : null;

    public Task<Result> Rijd(int adres, int stap, bool vooruit) => Stuur(Z21Protocol.ZetRijden(adres, stap, vooruit));
    public Task<Result> ZetFunctie(int adres, int nr, bool aan) => Stuur(Z21Protocol.ZetFunctie(adres, nr, aan));
    public Task<Result> ZetSpanning(bool aan) { if (!aan) Ingegrepen?.Invoke(); return Stuur(Z21Protocol.ZetSpanning(aan)); }
    public Task<Result> StopAlles() { Ingegrepen?.Invoke(); return Stuur(Z21Protocol.StopAlles()); }

    /// <summary>Zet alle rijdende locs stil; de railspanning blijft aan.</summary>
    public async Task StopLocs()
    {
        Ingegrepen?.Invoke();
        foreach (var (adres, l) in _locs) if (l.Stap > 0) await Rijd(adres, 0, l.Vooruit);
    }

    /// <summary>Begint opnieuw, bijvoorbeeld als de telefoon van netwerk wisselt.</summary>
    public void Herverbind() => _herstart.Cancel();

    /// <summary>null = de Z21 weet de stand nog niet. Uitgang 2 (groen) is aan, tenzij omgekeerd.</summary>
    public bool? Aan(Schakelaar s) => _wissels.GetValueOrDefault(s.Adres) switch { 1 => s.Omgekeerd, 2 => !s.Omgekeerd, _ => null };

    public Task<Result> ZetWissel(Wissel w, bool afbuigend) => Schakel(w.Adres, afbuigend == w.Omgekeerd);
    public Task<Result> ZetSchakelaar(Schakelaar s, bool aan) => Schakel(s.Adres, aan != s.Omgekeerd);

    private async Task<Result> Schakel(int adres, bool uitgang2)
    {
        await _schakel.WaitAsync(); // een voor een, zodat aandrijvingen niet tegelijk stroom vragen
        try
        {
            var r = await Stuur(Z21Protocol.ZetWissel(adres, uitgang2, true));
            if (!r.Gelukt) return r;
            await Task.Delay(150);
            return await Stuur(Z21Protocol.ZetWissel(adres, uitgang2, false));
        }
        finally { _schakel.Release(); }
    }

    private async Task<Result> Stuur(byte[] b)
    {
        if (!Verbonden || _udp is not { } udp) return Result.Mislukt("Geen verbinding met de Z21.");
        try { await udp.SendAsync(b); return Result.Ok(); }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { return Result.Mislukt("Versturen naar de Z21 lukte niet."); }
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        void Opnieuw() => _herstart.Cancel();
        opslag.Gewijzigd += Opnieuw;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                _herstart = new CancellationTokenSource();
                using var samen = CancellationTokenSource.CreateLinkedTokenSource(stop, _herstart.Token);
                try { await Sessie(opslag.Huidig, samen.Token); }
                catch (OperationCanceledException) { }
                catch (Exception e)
                {
                    log.LogWarning(e, "Verbinding met de Z21 verbroken, nieuwe poging over 3 seconden");
                    try { await Task.Delay(3000, samen.Token); } catch (OperationCanceledException) { }
                }
                Verbonden = false;
                _locs.Clear(); _wissels.Clear(); _melders.Clear(); Status = null;
                Gewijzigd?.Invoke();
            }
        }
        finally { opslag.Gewijzigd -= Opnieuw; }
    }

    private async Task Sessie(Instellingen inst, CancellationToken stop)
    {
        using var simulator = inst.Demo ? new Z21Simulator(inst) : null;
        using var udp = new UdpClient(0);
        udp.Connect(simulator is null ? IPAddress.Parse(inst.Z21Adres) : IPAddress.Loopback, simulator?.Poort ?? inst.Poort);
        _udp = udp;
        Nagebootst = simulator;
        _laatste = DateTime.MinValue;
        using var eigen = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var ontvangen = Ontvang(udp, eigen.Token);
        try
        {
            while (true)
            {
                stop.ThrowIfCancellationRequested();
                try
                {
                    if (!Verbonden) await udp.SendAsync(Z21Protocol.ZetMeldingen(), stop);
                    await udp.SendAsync(Z21Protocol.VraagStatus(), stop);
                }
                catch (SocketException) { } // Z21 staat uit; blijf proberen
                await Task.Delay(Verbonden ? Ritme : TimeSpan.FromMilliseconds(500), stop);
                var leeft = DateTime.UtcNow - _laatste < Ritme * 3;
                if (leeft == Verbonden) continue;
                Verbonden = leeft;
                log.LogInformation("Z21 {Staat}", leeft ? "verbonden" : "niet bereikbaar");
                if (leeft)
                {
                    foreach (var l in inst.Locs) await udp.SendAsync(Z21Protocol.VraagLoc(l.Adres), stop);
                    foreach (var a in inst.Wissels.Select(w => w.Adres).Concat(inst.Schakelaars.Select(s => s.Adres))) await udp.SendAsync(Z21Protocol.VraagWissel(a), stop);
                    foreach (var groep in new[] { 0, 1 }) await udp.SendAsync(Z21Protocol.VraagMelders(groep), stop);
                }
                Gewijzigd?.Invoke();
            }
        }
        finally
        {
            try { udp.Send(Z21Protocol.Afmelden()); } catch (SocketException) { }
            _udp = null;
            Nagebootst = null;
            eigen.Cancel();
            await ontvangen;
        }
    }

    private async Task Ontvang(UdpClient udp, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var r = await udp.ReceiveAsync(stop);
                _laatste = DateTime.UtcNow;
                foreach (var b in Z21Protocol.Splits(r.Buffer))
                    if (Z21Protocol.Lees(b) is { } bericht) Verwerk(bericht);
            }
            catch (SocketException) { try { await Task.Delay(200, stop); } catch (OperationCanceledException) { return; } }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException) { return; }
        }
    }

    private void Verwerk(Z21Bericht bericht)
    {
        switch (bericht)
        {
            case LocInfo l: _locs[l.Adres] = new LocStand(l.Stap, l.Vooruit, l.Functies); if (l.Stap > 0) Gestopt = false; LocGemeld?.Invoke(l.Adres, _locs[l.Adres]); break;
            case MelderInfo m:
                for (var n = 0; n < m.Modules.Length * 8; n++) _melders[m.Groep * 80 + n + 1] = (m.Modules[n / 8] >> n % 8 & 1) != 0;
                break;
            case WisselInfo w: _wissels[w.Adres] = w.Stand; break;
            case Railspanning s: Spanning = s.Aan; Kortsluiting = s.Kortsluiting; if (s.Aan) Gestopt = false; break;
            case Noodstop: Gestopt = true; break;
            case SysteemStatus s: Status = s; Spanning = !s.SpanningUit; Kortsluiting = s.Kortsluiting; Gestopt = s.Noodstop; break;
        }
        Gewijzigd?.Invoke();
    }
}
