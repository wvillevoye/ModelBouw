using Microsoft.Extensions.Hosting;
using Treinbaan.Z21;

namespace Treinbaan.Baan;

/// <summary>
/// Laat treinen zelf rijden: rondjes, stoppen bij het station, wachten en weer vertrekken.
/// Met een bezetmelder stopt de trein op de goede plek; zonder melder rijdt hij een vaste tijd.
/// Demo en echte Z21 gebruiken dezelfde meldingen, dus dezelfde code.
/// </summary>
public sealed class Dienstregeling : BackgroundService
{
    private enum Fase { Rijden, Remmen, Wachten }

    private sealed class Rit
    {
        public required Loc Loc; public required Dienst Dienst; public required bool Vooruit;
        public Fase Fase; public DateTime Sinds, LaatsteMelding; public int Ronde;
        public required Oog Station, Achter;
        public DateTime? WisselsFout;
        public bool Demo;
    }

    /// <summary>Let op het moment dat een trein een melder oprijdt. Kort knipperen door vuile wielen telt niet.</summary>
    private sealed class Oog(int adres, bool? bezet)
    {
        private DateTime? _vrij = bezet == true ? null : DateTime.MinValue;
        public int Adres => adres;
        public bool Komt(bool? nu, DateTime tijd)
        {
            if (adres == 0 || nu is null) return false;
            if (nu == false) { _vrij ??= tijd; return false; }
            var komt = _vrij is { } v && tijd - v > TimeSpan.FromSeconds(1.5);
            _vrij = null;
            return komt;
        }
    }

    /// <summary>Zo lang mag een trein wegblijven voordat we aannemen dat er iets mis is.</summary>
    private static readonly TimeSpan Vermist = TimeSpan.FromMinutes(3);

    private readonly InstellingenOpslag _opslag;
    private readonly Z21Client _z21;
    private readonly Rijder _rijder;
    private readonly DemoBaan _demo;
    private readonly Dictionary<int, Rit> _ritten = [];
    private readonly Lock _slot = new();
    /// <summary>Treinen die nog reden toen de verbinding wegviel; die stoppen zodra de Z21 terug is.</summary>
    private readonly Dictionary<int, bool> _naStoring = [];

    public string? Melding { get; private set; }
    public event Action? Gewijzigd;

    public Dienstregeling(InstellingenOpslag opslag, Z21Client z21, Rijder rijder, DemoBaan demo)
    {
        (_opslag, _z21, _rijder, _demo) = (opslag, z21, rijder, demo);
        z21.Ingegrepen += Ingegrepen;
        rijder.Overgenomen += Overgenomen;
    }

    public override void Dispose() { _z21.Ingegrepen -= Ingegrepen; _rijder.Overgenomen -= Overgenomen; base.Dispose(); }

    public void WisMelding() => Melding = null;
    public bool Rijdt(int adres) { lock (_slot) return _ritten.ContainsKey(adres); }

    /// <summary>Is er een melder waarmee deze dienst op de goede plek kan stoppen?</summary>
    public bool OpMelder(Dienst d) => _opslag.Huidig.MelderAdres(d.Binnen ? Melder.StationBinnen : Melder.StationBuiten) > 0;
    public bool KanInhalen(Dienst d) => d.Binnen && _opslag.Huidig.MelderAdres(Melder.AchterBinnen) > 0;

    public string Tekst(int adres)
    {
        lock (_slot)
        {
            if (!_ritten.TryGetValue(adres, out var r)) return "";
            var sinds = (DateTime.UtcNow - r.Sinds).TotalSeconds;
            return r.Fase switch
            {
                Fase.Remmen => "Remt voor het station",
                Fase.Wachten => $"Wacht nog {Math.Max(0, Math.Ceiling(r.Dienst.Wachttijd - sinds)):0} s",
                _ when r.Station.Adres > 0 => $"Rijdt, ronde {Math.Min(r.Ronde + 1, r.Dienst.Rondes)} van {r.Dienst.Rondes}",
                _ => $"Rijdt nog {Math.Max(0, Math.Ceiling(r.Dienst.Rijtijd - sinds)):0} s"
            };
        }
    }

    public async Task<Result> Start(Loc loc)
    {
        var i = _opslag.Huidig;
        var d = loc.Dienst!;
        if (!_z21.Verbonden) return Result.Mislukt("Geen verbinding met de Z21.");
        if (!_z21.Spanning || _z21.Gestopt) return Result.Mislukt("Alles staat stil. Kies eerst Weer vrijgeven.");
        lock (_slot) if (_ritten.Values.Any(r => r.Loc.Adres != loc.Adres && r.Dienst.Binnen == d.Binnen))
            return Result.Mislukt($"Op de {d.BaanNaam} rijdt al een dienst. Twee treinen op één baan zouden botsen.");

        if (i.Demo)
        {
            if (_demo.StaatBinnen(loc.Adres) != d.Binnen) return Result.Mislukt($"{loc.Naam} staat niet op de {d.BaanNaam}. Kies de andere baan of rijd hem er eerst heen.");
            foreach (var id in new[] { "W3", "W4", "W5", "W6", "W7" }) if (_z21.Afbuigend(i.Wissel(id)) != false) await _z21.ZetWissel(i.Wissel(id), false);
            if (d.Binnen && !StationKlopt()) foreach (var id in new[] { "W1", "W2" }) await _z21.ZetWissel(i.Wissel(id), false);
            await Task.Delay(100);
        }
        if (WisselsFout(d) is { } fout) return Result.Mislukt(fout);

        var nu = DateTime.UtcNow;
        Oog Maak(string melder) { var a = i.MelderAdres(melder); return new Oog(a, _z21.Bezet(a)); }
        var rit = new Rit
        {
            Loc = loc, Demo = i.Demo, Dienst = d, Vooruit = _z21.Loc(loc.Adres).Vooruit, Sinds = nu, LaatsteMelding = nu,
            Station = Maak(d.Binnen ? Melder.StationBinnen : Melder.StationBuiten), Achter = Maak(Melder.AchterBinnen)
        };
        Melding = null;
        lock (_slot) _ritten[loc.Adres] = rit;
        var uit = await Rijd(rit, Snelheid(d), OptrekTijd(d));
        Gewijzigd?.Invoke();
        return uit;
    }

    /// <summary>Beëindigt de dienst. Met remmen stopt de trein rustig; anders bedient iemand hem al zelf.</summary>
    public async Task<Result> Stop(int adres, bool remmen = true)
    {
        bool liep;
        lock (_slot) liep = _ritten.Remove(adres);
        if (!liep) return Result.Ok();
        Gewijzigd?.Invoke();
        return remmen ? await _rijder.Zet(adres, 0, _z21.Loc(adres).Vooruit, 2) : Result.Ok();
    }

    private static int Snelheid(Dienst d) => (int)Math.Round(d.Snelheid * Z21Protocol.MaxStap / 100.0);
    private double OptrekTijd(Dienst d) => _opslag.Huidig.Optrektijd * d.Snelheid / 100;
    /// <summary>Remtijd geldt bij 40%. Sneller rijden = korter remmen, zodat de trein op dezelfde plek stopt.</summary>
    private static double Remtijd(Dienst d) => d.Remtijd * 40 / d.Snelheid;

    private bool StationKlopt() => _z21.Afbuigend(_opslag.Huidig.Wissel("W1")) is { } a && _z21.Afbuigend(_opslag.Huidig.Wissel("W2")) == a;

    private string? WisselsFout(Dienst d)
    {
        var i = _opslag.Huidig;
        if (_z21.Afbuigend(i.Wissel("W3")) != false || _z21.Afbuigend(i.Wissel("W4")) != false) return "Zet eerst de overloop achter op Eigen baan. Kijk of er geen trein op de wissels staat.";
        if (_z21.Afbuigend(i.Wissel("W6")) != false || _z21.Afbuigend(i.Wissel("W7")) != false) return "Zet eerst de overloop voor op Eigen baan. Kijk of er geen trein op de wissels staat.";
        if (d.Binnen && _z21.Afbuigend(i.Wissel("W5")) != false) return "Zet eerst het opstelspoor op Voorbij. Kijk of er geen trein op de wissel staat.";
        if (d.Binnen && !StationKlopt()) return "Kies eerst Hoofdspoor of Inhaalspoor bij Station. Kijk of er geen trein op de wissels staat.";
        return null;
    }

    private void Ingegrepen()
    {
        // Eerst de diensten weg en dan pas de Rijder leeg: zo kan geen trein nog net vertrekken.
        lock (_slot) { if (_ritten.Count == 0) return; _ritten.Clear(); _rijder.LaatLos(); }
        Melding = "De dienstregeling is gestopt.";
        Gewijzigd?.Invoke();
    }

    /// <summary>De Z21 onthoudt de snelheid, dus zonder verbinding rijdt een echte trein gewoon door.</summary>
    private void VerbindingWeg()
    {
        lock (_slot)
        {
            var echt = _ritten.Values.Where(r => !r.Demo).ToList();
            if (echt.Count == 0) return; // de demo begint na het verbinden opnieuw
            foreach (var r in echt) _naStoring[r.Loc.Adres] = r.Vooruit;
            _ritten.Clear(); _rijder.LaatLos();
        }
        Melding = "De verbinding met de Z21 viel weg. Treinen kunnen nog rijden! Seinhuis stopt ze zodra de verbinding terug is.";
        Gewijzigd?.Invoke();
    }

    private async Task StopNaStoring()
    {
        // In de demo is er geen echte trein om te stoppen; dan blijft de waarschuwing staan.
        if (_naStoring.Count == 0 || _opslag.Huidig.Demo) return;
        foreach (var (adres, vooruit) in _naStoring.ToList())
            if ((await _z21.Rijd(adres, 0, vooruit)).Gelukt) _naStoring.Remove(adres);
        if (_naStoring.Count > 0) return;
        Melding = "De verbinding is terug. De treinen van de dienstregeling zijn gestopt.";
        Gewijzigd?.Invoke();
    }

    private void Overgenomen(int adres)
    {
        Rit? r;
        lock (_slot) if (!_ritten.Remove(adres, out r)) return;
        Melding = $"{r.Loc.Naam} is met een andere regelaar bediend. Zijn dienst is gestopt.";
        Gewijzigd?.Invoke();
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var klok = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        var tel = 0;
        try
        {
            while (await klok.WaitForNextTickAsync(stop))
            {
                if (_z21.Verbonden) await StopNaStoring();
                else VerbindingWeg();
                List<Rit> ritten;
                lock (_slot) ritten = [.. _ritten.Values];
                if (ritten.Count == 0) continue;
                if (!_z21.Verbonden || !_z21.Spanning || _z21.Gestopt) { Ingegrepen(); continue; }
                foreach (var r in ritten) await Tik(r, DateTime.UtcNow);
                if (++tel % 5 == 0) Gewijzigd?.Invoke();
            }
        }
        catch (OperationCanceledException) { }
    }

    private async Task Tik(Rit r, DateTime nu)
    {
        var d = r.Dienst;
        var komt = r.Station.Komt(_z21.Bezet(r.Station.Adres), nu);
        var achter = r.Achter.Komt(_z21.Bezet(r.Achter.Adres), nu);

        // Wissels van het station gaan een voor een om, dus even geduld voordat het een fout is.
        if (WisselsFout(d) is null) r.WisselsFout = null;
        else if (nu - (r.WisselsFout ??= nu) > TimeSpan.FromSeconds(2)) { await Afbreken(r, $"Een wissel staat verkeerd voor de dienst van {r.Loc.Naam}. De trein is gestopt."); return; }

        // Bij deze melder is de trein ver van W1 en W2, dus mogen ze om.
        if (achter && d.Inhalen && d.Binnen)
        {
            var i = _opslag.Huidig;
            var af = _z21.Afbuigend(i.Wissel("W1")) != true;
            foreach (var id in new[] { "W1", "W2" }) if (Loopt(r)) await _z21.ZetWissel(i.Wissel(id), af);
        }

        switch (r.Fase)
        {
            case Fase.Rijden:
                if (komt) { r.Ronde++; r.LaatsteMelding = nu; }
                if (r.Station.Adres > 0 ? komt && r.Ronde >= d.Rondes : nu - r.Sinds >= TimeSpan.FromSeconds(d.Rijtijd))
                {
                    (r.Fase, r.Sinds) = (Fase.Remmen, nu);
                    await Rijd(r, 0, Remtijd(d));
                }
                else if (r.Station.Adres > 0 && nu - r.LaatsteMelding > Vermist)
                    await Afbreken(r, $"{r.Loc.Naam} is al 3 minuten niet bij het station gemeld en is gestopt. Controleer de trein en de melder.");
                break;
            case Fase.Remmen:
                if (_z21.Loc(r.Loc.Adres).Stap == 0 && _rijder.Doel(r.Loc.Adres) == 0) (r.Fase, r.Sinds) = (Fase.Wachten, nu);
                break;
            case Fase.Wachten:
                if (nu - r.Sinds < TimeSpan.FromSeconds(d.Wachttijd)) break;
                (r.Fase, r.Sinds, r.LaatsteMelding, r.Ronde) = (Fase.Rijden, nu, nu, 0);
                await Rijd(r, Snelheid(d), OptrekTijd(d));
                break;
        }
    }

    private bool Loopt(Rit r) { lock (_slot) return _ritten.TryGetValue(r.Loc.Adres, out var x) && x == r; }

    /// <summary>Geeft alleen snelheid zolang de dienst loopt; zie ook <see cref="Ingegrepen"/>.</summary>
    private Task<Result> Rijd(Rit r, int stap, double seconden)
    {
        lock (_slot) return Loopt(r) ? _rijder.Zet(r.Loc.Adres, stap, r.Vooruit, seconden) : Task.FromResult(Result.Ok());
    }

    private async Task Afbreken(Rit r, string waarom)
    {
        await Stop(r.Loc.Adres);
        Melding = waarom;
        Gewijzigd?.Invoke();
    }
}
