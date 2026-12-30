using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace Treinbaan.Baan;

public sealed class Functie
{
    public int Nr { get; set; }
    public string Naam { get; set; } = "";
}

public sealed class Loc
{
    public string Naam { get; set; } = "";
    public string Omschrijving { get; set; } = "";
    public int Adres { get; set; }
    public string Kleur { get; set; } = "#C8102E";
    public List<Functie> Functies { get; set; } = [];
    public Dienst? Dienst { get; set; }
    /// <summary>Hoe de trein er in de demo uitziet.</summary>
    public string? Model { get; set; }
    public const string Br132 = "br132", Ns1983 = "ns1983", Eigen = "eigen";
}

/// <summary>Hoe een loc vanzelf rijdt.</summary>
public sealed class Dienst
{
    public bool Binnen { get; set; }
    public int Snelheid { get; set; } = 40;
    public int Rondes { get; set; } = 2;
    public int Wachttijd { get; set; } = 15;
    /// <summary>Alleen zonder bezetmelder: zo veel seconden rijden en dan stoppen.</summary>
    public int Rijtijd { get; set; } = 60;
    /// <summary>Seconden van de melder tot stilstand, bij 40% snelheid.</summary>
    public double Remtijd { get; set; } = 3;
    public bool Inhalen { get; set; } = true;

    [JsonIgnore] public string BaanNaam => Binnen ? "binnenbaan" : "buitenbaan";

    public void Begrens()
    {
        Snelheid = Math.Clamp(Snelheid, 15, 100); Rondes = Math.Clamp(Rondes, 1, 50); Wachttijd = Math.Clamp(Wachttijd, 1, 600);
        Rijtijd = Math.Clamp(Rijtijd, 5, 900); Remtijd = double.IsFinite(Remtijd) ? Math.Clamp(Remtijd, 1, 15) : 3;
    }
}

/// <summary>Bezetmelder aan de R-Bus van de Z21.</summary>
public sealed class Melder
{
    public const string StationBuiten = "M1", StationBinnen = "M2", AchterBinnen = "M3";
    public string Id { get; set; } = "";
    public string Naam { get; set; } = "";
    /// <summary>(Module - 1) x 8 + ingang. 0 = niet aangesloten.</summary>
    public int Adres { get; set; }
}

public sealed class Wissel
{
    public string Id { get; set; } = "";
    public string Naam { get; set; } = "";
    /// <summary>Adres zoals in de Z21-app, dus vanaf 1.</summary>
    public int Adres { get; set; }
    /// <summary>Aan als de wissel precies andersom reageert.</summary>
    public bool Omgekeerd { get; set; }
}

/// <summary>Iets dat aan of uit kan via een schakeldecoder: de overweg of een groep lampjes.</summary>
public sealed class Schakelaar
{
    public string Id { get; set; } = "";
    public string Naam { get; set; } = "";
    /// <summary>Zelfde adresreeks als de wissels.</summary>
    public int Adres { get; set; }
    public bool Omgekeerd { get; set; }
}

public sealed class Instellingen
{
    public bool Demo { get; set; } = true;
    public string Z21Adres { get; set; } = "192.168.0.111";
    public int Poort { get; set; } = 21105;
    /// <summary>Alleen op de telefoon: zet de locs stil als de app uit beeld gaat.</summary>
    public bool StopBijAchtergrond { get; set; } = true;
    public List<Loc> Locs { get; set; } = [];
    public List<Wissel> Wissels { get; set; } = [];
    public List<Schakelaar> Schakelaars { get; set; } = [];
    public List<Melder> Melders { get; set; } = [];
    /// <summary>Locs geleidelijk laten optrekken en afremmen.</summary>
    public bool Rustig { get; set; } = true;
    /// <summary>Seconden van stilstand naar 100%. Remmen gaat twee keer zo snel.</summary>
    public double Optrektijd { get; set; } = 8;

    public Wissel Wissel(string id) => Wissels.First(w => w.Id == id);
    /// <summary>In de demo zijn alle melders er; op de echte baan alleen als er een adres is ingevuld.</summary>
    public int MelderAdres(string id) => Demo ? id[1] - '0' : Melders.FirstOrDefault(m => m.Id == id)?.Adres ?? 0;

    private static List<Melder> StandaardMelders() =>
    [
        new() { Id = Melder.StationBuiten, Naam = "Station, buitenbaan" },
        new() { Id = Melder.StationBinnen, Naam = "Station, binnenbaan (hoofdspoor en inhaalspoor)" },
        new() { Id = Melder.AchterBinnen, Naam = "Achterkant, binnenbaan" }
    ];

    public const string OverwegId = "Overweg";
    public Schakelaar Overweg => Schakelaars.First(s => s.Id == OverwegId);
    public IEnumerable<Schakelaar> Lichten => Schakelaars.Where(s => s.Id != OverwegId);

    private static List<Schakelaar> StandaardSchakelaars() =>
    [
        new() { Id = "A", Naam = "Station", Adres = 9 },
        new() { Id = "B", Naam = "Huizen", Adres = 10 },
        new() { Id = "C", Naam = "Opstelspoor", Adres = 11 },
        new() { Id = "D", Naam = "Tunnels", Adres = 12 },
        new() { Id = "E", Naam = "Straatlampen", Adres = 13 },
        new() { Id = OverwegId, Naam = "Beide overwegen", Adres = 14 }
    ];

    private static List<Wissel> StandaardWissels() =>
    [
        new() { Id = "W1", Naam = "Station links", Adres = 1 },
        new() { Id = "W2", Naam = "Station rechts", Adres = 2 },
        new() { Id = "W3", Naam = "Overloop achter, binnenbaan", Adres = 3 },
        new() { Id = "W4", Naam = "Overloop achter, buitenbaan", Adres = 4 },
        new() { Id = "W5", Naam = "Opstelspoor", Adres = 5 },
        new() { Id = "W6", Naam = "Overloop voor, binnenbaan", Adres = 6 },
        new() { Id = "W7", Naam = "Overloop voor, buitenbaan", Adres = 7 }
    ];

    /// <summary>Oudere instellingen krijgen ontbrekende wissels, overwegen en lichten erbij, op een vrij adres.</summary>
    public Instellingen VulAan()
    {
        foreach (var w in StandaardWissels().Where(w => Wissels.All(x => x.Id != w.Id)))
        {
            while (Wissels.Any(x => x.Adres == w.Adres) || Schakelaars.Any(x => x.Adres == w.Adres)) w.Adres++;
            Wissels.Add(w);
        }
        foreach (var s in StandaardSchakelaars().Where(s => Schakelaars.All(x => x.Id != s.Id)))
        {
            while (Wissels.Any(w => w.Adres == s.Adres) || Schakelaars.Any(x => x.Adres == s.Adres)) s.Adres++;
            Schakelaars.Add(s);
        }
        foreach (var m in StandaardMelders()) if (Melders.All(x => x.Id != m.Id)) Melders.Add(m);
        foreach (var l in Locs) l.Model ??= l.Naam.Contains("132") ? Loc.Br132 : l.Naam.Contains("1983") ? Loc.Ns1983 : Loc.Eigen;
        for (var n = 0; n < Locs.Count; n++) (Locs[n].Dienst ??= new Dienst { Binnen = n == 1 }).Begrens();
        return this;
    }

    public static Instellingen Standaard() => new Instellingen
    {
        Locs =
        [
            new() { Naam = "BR 132", Omschrijving = "Halberstädter, set 5110015", Adres = 3, Kleur = "#D3222A", Functies = [new() { Nr = 0, Naam = "Licht" }] },
            new() { Naam = "NS 1983", Omschrijving = "Diesel, set 41224", Adres = 4, Kleur = "#F2B705", Functies = [new() { Nr = 0, Naam = "Licht" }] }
        ],
        Wissels = StandaardWissels(),
        Schakelaars = StandaardSchakelaars()
    }.VulAan();

    public Result Controleer()
    {
        if (!Demo && !System.Net.IPAddress.TryParse(Z21Adres, out _)) return Result.Mislukt("Vul een geldig IP-adres van de Z21 in, bijvoorbeeld 192.168.0.111.");
        if (Poort is < 1 or > 65535) return Result.Mislukt("De poort moet tussen 1 en 65535 liggen.");
        if (Locs.Any(l => l.Adres is < 1 or > 9999)) return Result.Mislukt("Een locadres moet tussen 1 en 9999 liggen.");
        if (Locs.GroupBy(l => l.Adres).Any(g => g.Count() > 1)) return Result.Mislukt("Twee locs hebben hetzelfde adres. Ze zouden dan tegelijk rijden.");
        var adressen = Wissels.Select(w => w.Adres).Concat(Schakelaars.Select(s => s.Adres)).ToList();
        if (adressen.Any(a => a is < 1 or > 2048)) return Result.Mislukt("Een adres van een wissel, overweg of licht moet tussen 1 en 2048 liggen.");
        if (adressen.Distinct().Count() < adressen.Count) return Result.Mislukt("Twee wissels, overwegen of lichtgroepen hebben hetzelfde adres. Ze zouden dan samen schakelen.");
        if (Optrektijd is not (>= 1 and <= 60)) return Result.Mislukt("De optrektijd moet tussen 1 en 60 seconden liggen.");
        if (Melders.Any(m => m.Adres is < 0 or > 160)) return Result.Mislukt("Een adres van een bezetmelder moet tussen 1 en 160 liggen, of 0 als hij er niet is.");
        if (Melders.Where(m => m.Adres > 0).GroupBy(m => m.Adres).Any(g => g.Count() > 1)) return Result.Mislukt("Twee bezetmelders hebben hetzelfde adres.");
        if (Locs.Any(l => l.Functies.Any(f => f.Nr is < 0 or > 28))) return Result.Mislukt("Een functienummer moet tussen 0 en 28 liggen.");
        return Result.Ok();
    }
}

/// <summary>Bewaart de instellingen in een json-bestand, zodat ze een herstart overleven.</summary>
public sealed class InstellingenOpslag
{
    private readonly string _bestand;
    private readonly Lock _schrijven = new();
    private readonly ILogger<InstellingenOpslag> _log;

    public Instellingen Huidig { get; private set; }
    public event Action? Gewijzigd;

    public InstellingenOpslag(AppOmgeving omgeving, ILogger<InstellingenOpslag> log)
    {
        _log = log;
        _bestand = Path.Combine(omgeving.OpslagMap, "instellingen.json");
        Huidig = Lees();
    }

    public Instellingen Kopie() => JsonSerializer.Deserialize(JsonSerializer.Serialize(Huidig, InstellingenJson.Default.Instellingen), InstellingenJson.Default.Instellingen)!;

    public Result Bewaar(Instellingen nieuw)
    {
        var controle = nieuw.VulAan().Controleer();
        if (!controle.Gelukt) return controle;
        var geschreven = Schrijf(nieuw);
        if (!geschreven.Gelukt) return geschreven;
        Huidig = nieuw;
        Gewijzigd?.Invoke();
        return geschreven;
    }

    /// <summary>Bewaart een kleine wijziging in de huidige instellingen, zonder opnieuw te verbinden.</summary>
    public Result SchrijfWeg() => Schrijf(Huidig);

    private Result Schrijf(Instellingen nieuw)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_bestand)!);
            var json = JsonSerializer.SerializeToUtf8Bytes(nieuw, InstellingenJson.Default.Instellingen);
            // Eerst een los bestand en dan hernoemen: valt de stroom weg, dan blijft het oude bestand heel.
            lock (_schrijven)
            {
                using (var f = File.Create(_bestand + ".nieuw")) { f.Write(json); f.Flush(true); }
                File.Move(_bestand + ".nieuw", _bestand, true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log.LogError(e, "Instellingen niet bewaard in {Bestand}", _bestand);
            return Result.Mislukt("Bewaren lukte niet. Controleer de schrijfrechten op de map 'data'.");
        }
        return Result.Ok();
    }

    private Instellingen Lees()
    {
        try
        {
            if (!File.Exists(_bestand)) return Instellingen.Standaard();
            var fout = "leeg bestand";
            try
            {
                if (JsonSerializer.Deserialize(File.ReadAllText(_bestand), InstellingenJson.Default.Instellingen) is { } i)
                {
                    var controle = i.VulAan().Controleer();
                    if (controle.Gelukt) return i;
                    fout = controle.Fout!;
                }
            }
            catch (JsonException e) { fout = e.Message; }
            // Bewaren zou het bestand overschrijven, dus eerst een kopie.
            File.Copy(_bestand, _bestand + ".fout", true);
            _log.LogWarning("Instellingen niet gebruikt ({Fout}), standaard gebruikt. Kopie: {Bestand}.fout", fout, _bestand);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log.LogWarning(e, "Instellingen niet leesbaar, standaard gebruikt");
        }
        return Instellingen.Standaard();
    }
}

/// <summary>Vooraf gemaakte json-code; nodig omdat Android ongebruikte code weghaalt.</summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Instellingen))]
internal sealed partial class InstellingenJson : JsonSerializerContext;
