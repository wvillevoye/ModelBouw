using Microsoft.Extensions.Hosting;
using Treinbaan.Z21;

namespace Treinbaan.Baan;

/// <summary>
/// Laat locs geleidelijk optrekken en afremmen door steeds een kleine stap naar de Z21 te sturen.
/// Pakt iemand een andere regelaar, dan laat deze dienst de loc meteen los.
/// </summary>
public sealed class Rijder : BackgroundService
{
    private sealed class Rit
    {
        public double Stap; public int Doel, Verstuurd, Bevestigd, Pogingen; public bool Vooruit; public bool? Daarna; public int DaarnaDoel;
        public double PerSeconde; public DateTime Laatst, Klaar;
        /// <summary>Verstuurde standen die de Z21 nog moet terugmelden.</summary>
        public readonly Queue<(int Stap, DateTime Tijd)> Onderweg = new();
    }

    private readonly InstellingenOpslag _opslag;
    private readonly Z21Client _z21;
    private readonly Dictionary<int, Rit> _ritten = [];
    private readonly Lock _slot = new();

    /// <summary>Een loc is met een andere regelaar bediend, bijvoorbeeld de multiMAUS.</summary>
    public event Action<int>? Overgenomen;

    public Rijder(InstellingenOpslag opslag, Z21Client z21)
    {
        (_opslag, _z21) = (opslag, z21);
        z21.Ingegrepen += LaatLos;
        z21.LocGemeld += Gemeld;
    }

    public override void Dispose() { _z21.Ingegrepen -= LaatLos; _z21.LocGemeld -= Gemeld; base.Dispose(); }

    /// <summary>De snelheid waar de loc naartoe gaat; zonder lopende rit de gemelde snelheid.</summary>
    public int Doel(int adres) { lock (_slot) return _ritten.TryGetValue(adres, out var r) ? r.Doel : _z21.Loc(adres).Stap; }

    /// <param name="seconden">Tijd voor deze hele verandering. Leeg = volgens de instellingen.</param>
    public Task<Result> Zet(int adres, int doel, bool vooruit, double? seconden = null)
    {
        if (!_z21.Verbonden) return Task.FromResult(Result.Mislukt("Geen verbinding met de Z21."));
        doel = Math.Clamp(doel, 0, Z21Protocol.MaxStap);
        var i = _opslag.Huidig;
        lock (_slot)
        {
            var nu = _z21.Loc(adres);
            if (!_ritten.TryGetValue(adres, out var r)) r = new Rit { Stap = nu.Stap, Verstuurd = nu.Stap, Bevestigd = nu.Stap, Vooruit = nu.Vooruit };
            var keren = vooruit != r.Vooruit;
            if (seconden is null && !i.Rustig && !keren)
            {
                _ritten.Remove(adres);
                return _z21.Rijd(adres, doel, vooruit);
            }
            // Omkeren gaat altijd via stilstand, zodat de trein niet met een klap van richting wisselt.
            r.Doel = keren ? 0 : doel;
            r.Daarna = keren ? vooruit : null;
            r.DaarnaDoel = doel;
            var verschil = Math.Abs(r.Doel - r.Stap);
            r.PerSeconde = seconden is { } s ? Math.Max(1, verschil / Math.Max(.1, s)) : Optrekken(i) * (r.Doel < r.Stap ? 2 : 1);
            r.Pogingen = 0; r.Klaar = default;
            _ritten[adres] = r;
        }
        return Task.FromResult(Result.Ok());
    }

    private static double Optrekken(Instellingen i) => i.Rustig ? Z21Protocol.MaxStap / Math.Max(1, i.Optrektijd) : 1e6;

    /// <summary>Remt rustig. Is de loc al aan het stoppen, dan staat hij meteen stil.</summary>
    public Task<Result> Stop(int adres)
    {
        lock (_slot)
        {
            var nu = _z21.Loc(adres);
            if (_ritten.TryGetValue(adres, out var r) && r.Doel == 0 && r.Stap > 0)
            {
                _ritten.Remove(adres);
                return _z21.Rijd(adres, 0, r.Vooruit);
            }
            return Zet(adres, 0, r?.Vooruit ?? nu.Vooruit);
        }
    }

    public void LaatLos() { lock (_slot) _ritten.Clear(); }

    private void Gemeld(int adres, Z21Client.LocStand stand)
    {
        lock (_slot)
        {
            if (!_ritten.TryGetValue(adres, out var r)) return;
            while (r.Onderweg.TryPeek(out var oud) && DateTime.UtcNow - oud.Tijd > TimeSpan.FromSeconds(2)) r.Onderweg.Dequeue();
            var eigen = r.Onderweg.Any(o => Zelfde(o.Stap, stand.Stap));
            if (eigen) { while (!Zelfde(r.Onderweg.Peek().Stap, stand.Stap)) r.Onderweg.Dequeue(); r.Onderweg.Dequeue(); r.Bevestigd = stand.Stap; return; }
            // Zelfde snelheid nog eens gemeld, bijvoorbeeld omdat het licht aan ging.
            if (Zelfde(r.Bevestigd, stand.Stap) && (stand.Vooruit == r.Vooruit || stand.Stap == 0)) return;
            _ritten.Remove(adres);
            // Er was nog een eigen opdracht onderweg; die mag de andere regelaar niet ongedaan maken.
            if (r.Onderweg.Count > 0) _ = _z21.Rijd(adres, stand.Stap, stand.Vooruit);
        }
        Overgenomen?.Invoke(adres);
    }

    private static bool Zelfde(int a, int b) => a == b || a > 0 && b > 0 && Math.Abs(a - b) <= 1;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var klok = new PeriodicTimer(TimeSpan.FromMilliseconds(120));
        var vorige = DateTime.UtcNow;
        try
        {
            while (await klok.WaitForNextTickAsync(stop))
            {
                var nu = DateTime.UtcNow;
                var dt = Math.Min(.5, (nu - vorige).TotalSeconds);
                vorige = nu;
                lock (_slot)
                {
                    if (!_z21.Verbonden || !_z21.Spanning || _z21.Gestopt) { _ritten.Clear(); continue; }
                    foreach (var (adres, r) in _ritten.ToList()) Tik(adres, r, nu, dt);
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    private void Tik(int adres, Rit r, DateTime nu, double dt)
    {
        if (r.Stap != r.Doel)
        {
            var d = r.PerSeconde * dt;
            r.Stap = r.Stap < r.Doel ? Math.Min(r.Doel, r.Stap + d) : Math.Max(r.Doel, r.Stap - d);
        }
        // Naar boven afronden: pas bij het doel op 0, zodat 0 altijd echt stilstand betekent.
        var stap = (int)Math.Ceiling(r.Stap);
        if (stap != r.Verstuurd) { Verstuur(adres, r, stap, nu); return; }
        if (r.Stap != r.Doel) return;
        if (r.Klaar == default) r.Klaar = nu;
        if (r.Daarna is { } richting)
        {
            if (nu - r.Klaar < TimeSpan.FromMilliseconds(600)) return;
            (r.Vooruit, r.Daarna) = (richting, null);
            Verstuur(adres, r, 0, nu);
            (r.Doel, r.PerSeconde, r.Klaar) = (r.DaarnaDoel, Optrekken(_opslag.Huidig), default);
            return;
        }
        // UDP kan een bericht kwijtraken; de laatste stand moet zeker aankomen.
        if (nu - r.Laatst < TimeSpan.FromMilliseconds(600)) return;
        var stand = _z21.Loc(adres);
        if (Zelfde(stand.Stap, r.Doel) && stand.Vooruit == r.Vooruit || r.Pogingen++ >= 5) _ritten.Remove(adres);
        else Verstuur(adres, r, r.Doel, nu);
    }

    private void Verstuur(int adres, Rit r, int stap, DateTime nu)
    {
        r.Verstuurd = stap; r.Laatst = nu;
        r.Onderweg.Enqueue((stap, nu));
        _ = _z21.Rijd(adres, stap, r.Vooruit);
    }
}
