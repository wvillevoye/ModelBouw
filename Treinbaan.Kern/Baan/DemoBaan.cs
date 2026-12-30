using Microsoft.Extensions.Hosting;
using Treinbaan.Z21;

namespace Treinbaan.Baan;

/// <summary>Laat in de demo treinen over het plan rijden. Met een echte Z21 is de plek van een trein niet bekend.</summary>
public sealed class DemoBaan(InstellingenOpslag opslag, Z21Client z21) : BackgroundService
{
    public sealed record Voertuig(double X, double Y, double Hoek, string Kleur, bool IsLoc, bool Licht, bool Vooruit, string Soort, double Lengte);

    public sealed record Auto(double X, double Y, double Hoek, string Kleur, bool Wacht);

    private sealed class Wagen { public required double S; public required string Kleur; public bool Wacht; }
    private sealed class Bak { public required string Stuk; public required double S; public string Soort = ""; public string? Kleur; public double Lengte; }
    private sealed class Trein { public required int Adres; public required string Kleur; public required Bak[] Bakken; }

    private const double Topsnelheid = 520; // mm per seconde bij 100%
    private const double Tussenruimte = 3;  // tussen de buffers
    private const double Autosnelheid = 110; // mm per seconde
    private const double Autolengte = 52;
    private const double Volgafstand = 80;   // hart op hart achter een andere auto
    private const double Sluitafstand = 800; // zo ver weg gaat de overweg vanzelf dicht
    private const double Oversteek = 270;    // van stopplek tot veilig voorbij de sporen
    private Wagen[] _wagens = [];
    private volatile bool _autosRijden = true;
    private bool? _gevraagd;
    private bool _opOverweg;
    private List<Trein> _treinen = [];
    private volatile IReadOnlyList<Voertuig> _beeld = [];

    public IReadOnlyList<Voertuig> Beeld => _beeld;
    public IReadOnlyList<Auto> Autos { get; private set; } = [];
    /// <summary>Alleen in de demo: daar weet de app waar de treinen zijn. Op de echte baan zijn sensoren nodig.</summary>
    public bool OverwegVanzelf { get; set; } = true;
    /// <summary>Uit: de auto's staan stil. Wie nog op een overweg is, rijdt eerst door tot hij vrij staat.</summary>
    public bool AutosRijden
    {
        get => _autosRijden;
        set { if (_autosRijden == value) return; _autosRijden = value; AutosGewijzigd?.Invoke(); }
    }
    public event Action? AutosGewijzigd;
    public string? Melding { get; private set; }
    public event Action? Getikt;

    public void WisMelding() => Melding = null;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        Zet();
        opslag.Gewijzigd += Zet;
        using var klok = new PeriodicTimer(TimeSpan.FromMilliseconds(80));
        try
        {
            while (await klok.WaitForNextTickAsync(stop))
            {
                if (!opslag.Huidig.Demo) { if (_beeld.Count > 0) { _beeld = []; Autos = []; Getikt?.Invoke(); } continue; }
                var auto = RijAutos(0.08);
                if (Tik(0.08) | auto) Getikt?.Invoke();
            }
        }
        catch (OperationCanceledException) { }
        finally { opslag.Gewijzigd -= Zet; }
    }

    private void Zet()
    {
        Melding = null;
        // Loc 1 op de buitenbaan, loc 2 op de binnenbaan; daarachter twee rijtuigen of wagens.
        _treinen = [.. opslag.Huidig.Locs.Take(2).Select((l, i) => new Trein
        {
            Adres = l.Adres, Kleur = l.Kleur,
            Bakken = Samenstelling(l.Model, i == 0 ? "Od" : "Id", i == 0 ? 370 : 790)
        })];
        // Wagens die voor het begin van het stuk staan, horen op het stuk erachter.
        foreach (var b in _treinen.SelectMany(t => t.Bakken)) Verplaats(b, 0);
        _beeld = [];
        string[] kleuren = ["#C8443A", "#4C8BC0", "#E9E6DC", "#5BA06A"];
        _wagens = [.. kleuren.Select((k, i) => new Wagen { S = Weg.Lengte * i / kleuren.Length, Kleur = k })];
        _gevraagd = null;
    }

    /// <summary>De loc met zijn wagens uit de set, op schaal 1:87 (lengte over buffers in mm).</summary>
    private static Bak[] Samenstelling(string? model, string stuk, double kop)
    {
        (string Soort, double Lengte, string? Kleur)[] delen = model switch
        {
            Loc.Br132 => [("br132", 239, null), ("halber", 263, "#1F5A3C"), ("halber", 263, "#1F5A3C")],
            Loc.Ns1983 => [("ns1983", 189, null), ("gesloten", 140, "#7E3A26"), ("gesloten", 140, "#6E777B")],
            _ => [("loc", 210, null), ("rijtuig", 230, null), ("rijtuig", 230, null)]
        };
        var bakken = new Bak[delen.Length];
        for (var n = 0; n < delen.Length; n++)
        {
            if (n > 0) kop -= (delen[n - 1].Lengte + delen[n].Lengte) / 2 + Tussenruimte;
            bakken[n] = new Bak { Stuk = stuk, S = kop, Soort = delen[n].Soort, Kleur = delen[n].Kleur, Lengte = delen[n].Lengte };
        }
        return bakken;
    }

    /// <summary>Een voertuig staat op twee draaistellen, dus het midden zwaait in een bocht naar binnen.</summary>
    private (Punt Midden, double Hoek) Plaats(Bak b)
    {
        Punt Op(double ds) { var k = new Bak { Stuk = b.Stuk, S = b.S }; Verplaats(k, ds); return Baanplan.Stukken[k.Stuk].Op(k.S).Punt; }
        var (v, a) = (Op(b.Lengte * .36), Op(-b.Lengte * .36));
        return (new((v.X + a.X) / 2, (v.Y + a.Y) / 2), Math.Atan2(v.Y - a.Y, v.X - a.X) * 180 / Math.PI);
    }

    /// <summary>Auto's rijden rond en wachten bij de stopplek als de overweg dicht is.</summary>
    private bool RijAutos(double dt)
    {
        var overweg = opslag.Huidig.Overweg;
        var dicht = z21.Aan(overweg) == true;
        foreach (var w in _wagens)
        {
            var ds = Autosnelheid * dt;
            var voor = _wagens.Where(x => x != w).Min(x => (x.S - w.S + Weg.Lengte) % Weg.Lengte);
            var stop = dicht && Weg.Stopplekken.Any(p => (p - Autolengte / 2 - w.S + Weg.Lengte) % Weg.Lengte is var d && d < ds);
            w.Wacht = stop || voor < Volgafstand + ds || !_autosRijden && !MoetDoor(w);
            if (!w.Wacht) w.S = (w.S + ds) % Weg.Lengte;
        }
        var beeld = _wagens.Select(w => { var (p, h) = Weg.Lijn.Op(w.S); return new Auto(p.X, p.Y, h, w.Kleur, w.Wacht); }).ToArray();
        var anders = !beeld.SequenceEqual(Autos);
        Autos = beeld;

        if (OverwegVanzelf && z21.Verbonden)
        {
            var nodig = _treinen.Any(TreinBijOverweg);
            if (nodig != _gevraagd) { _gevraagd = nodig; if (nodig != dicht) _ = z21.ZetSchakelaar(overweg, nodig); }
        }
        else _gevraagd = null;

        var raak = _beeld.Any(v => beeld.Any(a => Math.Abs(v.X - a.X) < 200 && Afstand2(v, a) < 40));
        if (raak && !_opOverweg) Melding = "Een auto staat nog op de overweg. Sluit de overweg eerder.";
        _opOverweg = raak;
        return anders;
    }

    /// <summary>Op een overweg, of in de weg van een auto erachter die daar nog af moet.</summary>
    private bool MoetDoor(Wagen w) =>
        Weg.Stopplekken.Any(p => (w.S - (p - Autolengte / 2) + Weg.Lengte) % Weg.Lengte < Oversteek)
        || _wagens.Any(x => x != w && (w.S - x.S + Weg.Lengte) % Weg.Lengte < Volgafstand + 30 && MoetDoor(x));

    /// <summary>Kortste afstand van het hart van de auto tot de lijn over de lengte van het voertuig.</summary>
    private static double Afstand2(Voertuig v, Auto a)
    {
        var h = v.Hoek * Math.PI / 180;
        double dx = a.X - v.X, dy = a.Y - v.Y;
        var langs = Math.Clamp(dx * Math.Cos(h) + dy * Math.Sin(h), -v.Lengte / 2, v.Lengte / 2);
        return Math.Sqrt(Math.Pow(dx - langs * Math.Cos(h), 2) + Math.Pow(dy - langs * Math.Sin(h), 2));
    }

    private bool TreinBijOverweg(Trein t)
    {
        var stand = z21.Loc(t.Adres);
        var rijdt = stand.Stap > 0 && z21.Spanning && !z21.Gestopt;
        return t.Bakken.Any(b =>
        {
            var p = Baanplan.Stukken[b.Stuk].Op(b.S).Punt;
            return Weg.Overwegen.Any(o =>
            {
                var d = Math.Sqrt(Math.Pow(p.X - o.X, 2) + Math.Pow(p.Y - o.Y, 2));
                return d < 220 || rijdt && d < Sluitafstand && Nadert(t, b, o, stand.Vooruit, d);
            });
        });
    }

    private bool Nadert(Trein t, Bak b, Punt o, bool vooruit, double d)
    {
        var kopie = new Bak { Stuk = b.Stuk, S = b.S };
        Verplaats(kopie, vooruit ? 60 : -60);
        var q = Baanplan.Stukken[kopie.Stuk].Op(kopie.S).Punt;
        return Math.Sqrt(Math.Pow(q.X - o.X, 2) + Math.Pow(q.Y - o.Y, 2)) < d;
    }

    private bool Af(string id) => opslag.Huidig.Wissels.FirstOrDefault(w => w.Id == id) is { } w && z21.Afbuigend(w) == true;

    private bool Tik(double dt)
    {
        var treinen = _treinen;
        var bewoog = _beeld.Count == 0;
        foreach (var t in treinen)
        {
            var stand = z21.Loc(t.Adres);
            if (stand.Stap == 0 || !z21.Spanning || z21.Gestopt) continue;
            bewoog = true;
            var ds = Topsnelheid * stand.Stap / Z21Protocol.MaxStap * dt * (stand.Vooruit ? 1 : -1);
            // De voorste bak bepaalt of er nog spoor is.
            var kop = stand.Vooruit ? t.Bakken[0] : t.Bakken[^1];
            if (EindeSpoor(kop, ds)) { _ = z21.Rijd(t.Adres, 0, stand.Vooruit); Melding = "Einde spoor: de trein staat bij het stootblok."; continue; }
            foreach (var b in t.Bakken) Verplaats(b, ds);
        }
        if (bewoog && Botsing(treinen))
        {
            Melding = "Botsing in de demo! Alles is gestopt. Rijd een van de treinen terug.";
            _ = z21.StopAlles();
        }
        MeldBezet(treinen);
        var beeld = treinen.SelectMany(t =>
        {
            var stand = z21.Loc(t.Adres);
            return t.Bakken.Select((b, n) =>
            {
                var (p, hoek) = Plaats(b);
                return new Voertuig(p.X, p.Y, hoek, b.Kleur ?? t.Kleur, n == 0, n == 0 && stand.Functie(0), stand.Vooruit, b.Soort, b.Lengte);
            });
        }).ToList();
        var anders = !beeld.SequenceEqual(_beeld);
        _beeld = beeld;
        return anders;
    }

    /// <summary>Bootst de bezetmelders na. De app hoort ze daarna via de Z21, net als op de echte baan.</summary>
    private void MeldBezet(List<Trein> treinen)
    {
        if (z21.Nagebootst is not { } sim) return;
        bool In(string[] stukken, bool voor, double van, double tot) => treinen.Any(t => t.Bakken.Any(b =>
        {
            if (!stukken.Contains(b.Stuk)) return false;
            var p = Baanplan.Stukken[b.Stuk].Op(b.S).Punt;
            return p.Y > 600 == voor && p.X + b.Lengte / 2 > van && p.X - b.Lengte / 2 < tot;
        }));
        _ = sim.ZetBezet(1, In(["Od"], true, 300, 715));
        _ = sim.ZetBezet(2, In(["Id", "Station"], true, 300, 715));
        _ = sim.ZetBezet(3, In(["Ic"], false, 880, 1000));
    }

    /// <summary>true = binnenbaan, false = buitenbaan, null = ergens anders of half op een wissel.</summary>
    public bool? StaatBinnen(int adres)
    {
        if (_treinen.FirstOrDefault(t => t.Adres == adres) is not { } t) return null;
        if (t.Bakken.All(b => b.Stuk is "Oa" or "Ob" or "Oc" or "Od")) return false;
        return t.Bakken.All(b => b.Stuk is "Ia" or "Ib" or "Ic" or "In" or "Id" or "Ie" or "Station") ? true : null;
    }

    private bool EindeSpoor(Bak kop, double ds) => ds > 0 && kop.Stuk == "Opstel" && kop.S + ds > Baanplan.Stukken["Opstel"].Lengte - kop.Lengte / 2 - 5;

    private void Verplaats(Bak b, double ds)
    {
        b.S += ds;
        while (true)
        {
            var lengte = Baanplan.Stukken[b.Stuk].Lengte;
            if (b.S > lengte)
            {
                if (Baanplan.Volgende(b.Stuk, true, Af) is not { } v) { b.S = lengte; return; }
                (b.Stuk, b.S) = (v.Id, b.S - lengte);
            }
            else if (b.S < 0)
            {
                if (Baanplan.Volgende(b.Stuk, false, Af) is not { } v) { b.S = 0; return; }
                (b.Stuk, b.S) = (v.Id, b.S + Baanplan.Stukken[v.Id].Lengte);
            }
            else return;
        }
    }

    private bool _raakte;
    /// <summary>Alleen het moment van raken telt, zodat je daarna weg kunt rijden.</summary>
    private bool Botsing(List<Trein> t)
    {
        var raak = t.Count == 2 && t[0].Bakken.Any(a => t[1].Bakken.Any(b =>
        {
            var (p, q) = (Baanplan.Stukken[a.Stuk].Op(a.S).Punt, Baanplan.Stukken[b.Stuk].Op(b.S).Punt);
            var zelfde = a.Stuk == b.Stuk;
            return Math.Sqrt(Math.Pow(p.X - q.X, 2) + Math.Pow(p.Y - q.Y, 2)) < (zelfde ? (a.Lengte + b.Lengte) / 2 - 10 : 45);
        }));
        var nieuw = raak && !_raakte;
        _raakte = raak;
        return nieuw;
    }
}
