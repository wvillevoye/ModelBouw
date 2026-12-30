using System.Globalization;
using System.Text;

namespace Treinbaan.Baan;

public readonly record struct Punt(double X, double Y);

/// <summary>Een stuk spoor als lijn van punten, in millimeters. Loopt van A naar B.</summary>
public sealed class Stuk
{
    private readonly Punt[] _p;
    private readonly double[] _s;
    public string Id { get; }
    public double Lengte => _s[^1];

    public Stuk(string id, IEnumerable<Punt> punten)
    {
        Id = id;
        _p = [.. punten];
        _s = new double[_p.Length];
        for (var i = 1; i < _p.Length; i++) _s[i] = _s[i - 1] + Math.Sqrt(Math.Pow(_p[i].X - _p[i - 1].X, 2) + Math.Pow(_p[i].Y - _p[i - 1].Y, 2));
    }

    public (Punt Punt, double Hoek) Op(double s)
    {
        s = Math.Clamp(s, 0, Lengte);
        var i = Math.Clamp(Array.BinarySearch(_s, s) is var n && n < 0 ? ~n : n, 1, _p.Length - 1);
        var (a, b) = (_p[i - 1], _p[i]);
        var t = _s[i] == _s[i - 1] ? 0 : (s - _s[i - 1]) / (_s[i] - _s[i - 1]);
        return (new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t), Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI);
    }

    public string Pad(double van = 0, double tot = double.MaxValue)
    {
        tot = Math.Min(tot, Lengte);
        var sb = new StringBuilder();
        void Voeg(Punt p) => sb.Append(sb.Length == 0 ? 'M' : 'L').Append(string.Create(CultureInfo.InvariantCulture, $"{p.X:0.#} {p.Y:0.#}"));
        Voeg(Op(van).Punt);
        for (var i = 0; i < _p.Length; i++) if (_s[i] > van && _s[i] < tot) Voeg(_p[i]);
        Voeg(Op(tot).Punt);
        return sb.ToString();
    }
}

/// <summary>
/// Het spoorplan op schaal (mm), gelijk aan de tekening. Achterkant boven, voorkant onder.
/// Alle stukken lopen met de klok mee.
/// </summary>
public static class Baanplan
{
    private const double G1 = 230, L = 7 * G1, H = 61.6, R2 = 358, R3 = 419.6, M = 358, V = 716;

    public static readonly IReadOnlyDictionary<string, Stuk> Stukken = new[]
    {
        new Stuk("Ia", Lijn(0, 0, G1, 0)),
        new Stuk("Ib", Lijn(G1, 0, 2 * G1, 0)),
        new Stuk("Ic", [.. Lijn(2 * G1, 0, L, 0), .. Boog(L, R2, -90)]),
        new Stuk("In", Lijn(L, V, 5 * G1, V)),
        new Stuk("Id", Lijn(5 * G1, V, 0, V)),
        new Stuk("Ie", Boog(0, R2, 90)),
        new Stuk("Station", [.. Schuin(L, V, 5 * G1, V - H), .. Lijn(5 * G1, V - H, 2 * G1, V - H), .. Schuin(2 * G1, V - H, 0, V)]),
        new Stuk("Oa", Lijn(0, -H, 2 * G1, -H)),
        new Stuk("Ob", [.. Lijn(2 * G1, -H, L, -H), .. Boog(L, R3, -90)]),
        new Stuk("Oc", Lijn(L, V + H, 5 * G1, V + H)),
        new Stuk("Od", [.. Lijn(5 * G1, V + H, 0, V + H), .. Boog(0, R3, 90)]),
        new Stuk("Overloop", Schuin(0, 0, 2 * G1, -H)),
        new Stuk("OverloopVoor", Schuin(L, V + H, 5 * G1, V)),
        new Stuk("Opstel", [.. Schuin(G1, 0, 3 * G1, H), .. Lijn(3 * G1, H, 6 * G1, H)])
    }.ToDictionary(s => s.Id);

    /// <summary>Volgend stuk en of je dat aan het begin (A) of eind (B) oprijdt. null = einde spoor.</summary>
    public static (string Id, bool Begin)? Volgende(string id, bool vooruit, Func<string, bool> af) => vooruit
        ? id switch
        {
            "Ie" => (af("W3") ? "Overloop" : "Ia", true),
            "Ia" => (af("W5") ? "Opstel" : "Ib", true),
            "Ib" => ("Ic", true),
            "Ic" => (af("W2") ? "Station" : "In", true),
            "In" or "OverloopVoor" => ("Id", true),
            "Id" or "Station" => ("Ie", true),
            "Overloop" or "Oa" => ("Ob", true),
            "Ob" => (af("W7") ? "OverloopVoor" : "Oc", true),
            "Oc" => ("Od", true),
            "Od" => ("Oa", true),
            _ => null
        }
        : id switch
        {
            "Ia" or "Overloop" => ("Ie", false),
            "Ib" or "Opstel" => ("Ia", false),
            "Ic" => ("Ib", false),
            "In" or "Station" => ("Ic", false),
            "Id" => (af("W6") ? "OverloopVoor" : "In", false),
            "Ie" => (af("W1") ? "Station" : "Id", false),
            "Ob" => (af("W4") ? "Overloop" : "Oa", false),
            "Oa" => ("Od", false),
            "Od" => ("Oc", false),
            "Oc" or "OverloopVoor" => ("Ob", false),
            _ => null
        };

    /// <summary>Zet een wissel om. Een overloop bestaat uit twee wissels die altijd samen moeten staan.</summary>
    public static async Task<Result> ZetOm(Z21.Z21Client z21, InstellingenOpslag opslag, Wissel w)
    {
        var af = z21.Afbuigend(w) != true;
        var uitkomst = await z21.ZetWissel(w, af);
        var maat = w.Id switch { "W3" => "W4", "W4" => "W3", "W6" => "W7", "W7" => "W6", _ => null };
        if (uitkomst.Gelukt && maat is not null) uitkomst = await z21.ZetWissel(opslag.Huidig.Wissels.First(x => x.Id == maat), af);
        return uitkomst;
    }

    /// <summary>Voor de tekening: het rechte en het afbuigende been van elke wissel, en de plek van de knop.</summary>
    public static readonly IReadOnlyList<(string Id, string Recht, string Af, Punt Knop)> Wissels =
    [
        ("W1", Stukken["Id"].Pad(4 * G1), Stukken["Station"].Pad(Stukken["Station"].Lengte - G1), new(115, 610)),
        ("W2", Stukken["In"].Pad(0, G1), Stukken["Station"].Pad(0, G1), new(L - 115, 610)),
        ("W3", Stukken["Ia"].Pad(), Stukken["Overloop"].Pad(0, G1), new(90, 100)),
        ("W4", Stukken["Oa"].Pad(G1), Stukken["Overloop"].Pad(G1), new(345, -160)),
        ("W5", Stukken["Ib"].Pad(), Stukken["Opstel"].Pad(0, G1), new(330, 130)),
        ("W6", Stukken["In"].Pad(G1), Stukken["OverloopVoor"].Pad(G1), new(1265, 850)),
        ("W7", Stukken["Oc"].Pad(0, G1), Stukken["OverloopVoor"].Pad(0, G1), new(1495, 850))
    ];

    private static IEnumerable<Punt> Lijn(double x0, double y0, double x1, double y1) => [new(x0, y0), new(x1, y1)];

    private static IEnumerable<Punt> Schuin(double x0, double y0, double x1, double y1)
    {
        for (var i = 0; i <= 24; i++)
        {
            var t = i / 24.0;
            yield return new(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t * t * (3 - 2 * t));
        }
    }

    private static IEnumerable<Punt> Boog(double cx, double r, double van)
    {
        for (var i = 0; i <= 48; i++)
        {
            var a = (van + 180.0 * i / 48) * Math.PI / 180;
            yield return new(cx + r * Math.Cos(a), M + r * Math.Sin(a));
        }
    }
}
