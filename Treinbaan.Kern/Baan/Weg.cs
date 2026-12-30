namespace Treinbaan.Baan;

/// <summary>
/// De weg voor de auto's op schaal (mm), gelijk aan de schets: door de stad, bij het station over het spoor,
/// buiten om de bocht heen en bij het stootblok terug. Zelfde assen als <see cref="Baanplan"/>.
/// </summary>
public static class Weg
{
    private const double R = 150, Cx = 1610, M = 358;
    private static readonly double W = Math.Sqrt(0.5);
    private static readonly double Raak = R * Math.Tan(Math.PI / 8);

    public static readonly Stuk Lijn = new("Weg", Punten());
    public static double Lengte => Lijn.Lengte;

    /// <summary>Hart van de twee overwegen: voor bij het station, achter bij het stootblok.</summary>
    public static readonly IReadOnlyList<Punt> Overwegen = [Schuin(358, 1), Schuin(358, -1)];
    /// <summary>Knipperende kruisen, naast de weg voor elke overweg.</summary>
    public static readonly IReadOnlyList<Punt> Kruisen = [Schuin(225, 1, 215), Schuin(480, -1, 215)];
    /// <summary>Plek langs de weg waar de auto stopt: 1 in de stad, 2 buitenom.</summary>
    public static readonly IReadOnlyList<double> Stopplekken = [Plek(Schuin(225, 1)), Plek(Schuin(475, -1))];

    public static IReadOnlyList<Punt> Lampen(string groep) => groep switch
    {
        "A" => [new(500, 592), new(620, 592), new(1000, 592), new(1120, 592)],
        "B" => [new(400, 379), new(560, 379), new(720, 379), new(1040, 379), new(1200, 379), new(1360, 379), new(500, 219), new(1100, 219), new(1874, 358), new(1826, 206), new(1826, 510)],
        "C" => [new(860, 104), new(1300, 104)],
        "D" => [new(-284, 93), new(-284, 623)],
        "E" => [new(380, 417), new(660, 417), new(960, 417), new(1260, 417), new(700, 189), new(1300, 189)],
        _ => []
    };

    /// <summary>Punt op de schuine weg: u = afstand van het midden van de bocht, kant 1 = voor, -1 = achter.</summary>
    private static Punt Schuin(double u, int kant, double opzij = R) => new(Cx + (u - opzij) * W, M + kant * (u + opzij) * W);

    private static double Plek(Punt doel)
    {
        double beste = 0, kortst = double.MaxValue;
        for (double s = 0; s < Lijn.Lengte; s += 2)
        {
            var p = Lijn.Op(s).Punt;
            var d = Math.Pow(p.X - doel.X, 2) + Math.Pow(p.Y - doel.Y, 2);
            if (d < kortst) (kortst, beste) = (d, s);
        }
        return beste;
    }

    private static IEnumerable<Punt> Punten()
    {
        const double voor = 454, achter = 154, links = 330, u = 495;
        // Waar de schuine lijnen de twee straten raken
        var a = Schuin(0, 1);
        var xVoor = a.X + (voor - a.Y);
        var b = Schuin(0, -1);
        var xAchter = b.X + (b.Y - achter);
        yield return new(links, voor);
        foreach (var p in Boog(xVoor - Raak, voor + R, -90, 45)) yield return p;
        foreach (var p in Boog(Cx + u * W, M + u * W, 135, -135)) yield return p;
        foreach (var p in Boog(Cx + u * W, M - u * W, 0, -135)) yield return p;
        foreach (var p in Boog(xAchter - Raak, achter - R, 45, 45)) yield return p;
        foreach (var p in Boog(links, (voor + achter) / 2, -90, -180)) yield return p;
    }

    private static IEnumerable<Punt> Boog(double cx, double cy, double van, double hoek)
    {
        for (var i = 0; i <= 36; i++)
        {
            var t = (van + hoek * i / 36) * Math.PI / 180;
            yield return new(cx + R * Math.Cos(t), cy + R * Math.Sin(t));
        }
    }
}
