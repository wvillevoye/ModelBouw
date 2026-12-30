using Microsoft.Extensions.Logging.Abstractions;
using Treinbaan.Baan;
using Treinbaan.Z21;

// Kleine zelftest zonder extra pakketten: dotnet run --project Treinbaan.Zelftest
var fouten = 0;
void Test(string naam, bool goed) { Console.WriteLine($"{(goed ? "goed" : "FOUT")}  {naam}"); if (!goed) fouten++; }
void Hex(string naam, byte[] b, string hex) => Test($"{naam} [{Convert.ToHexString(b)}]", Convert.ToHexString(b) == hex.Replace(" ", ""));

// Voorbeelden uit de protocolbeschrijving van Roco
Hex("Spanning uit", Z21Protocol.ZetSpanning(false), "0700 4000 2180A1");
Hex("Spanning aan", Z21Protocol.ZetSpanning(true), "0700 4000 2181A0");
Hex("Alles stoppen", Z21Protocol.StopAlles(), "0600 4000 8080");
Hex("Vraag loc 3", Z21Protocol.VraagLoc(3), "0900 4000 E3F0000310");
Hex("Loc 3 vooruit stap 4 = 0x85", Z21Protocol.ZetRijden(3, 4, true), "0A00 4000 E41300038571");
Test("Stilstand vooruit is 0x80", Z21Protocol.ZetRijden(3, 0, true)[8] == 0x80);
Test("Nooit per ongeluk noodstop (1)", Enumerable.Range(0, 127).All(s => (Z21Protocol.ZetRijden(3, s, true)[8] & 0x7F) != 1));
Test("Hoogste stap is 127", Z21Protocol.ZetRijden(3, 999, true)[8] == 0xFF);
Test("Lang adres krijgt 0xC0", Z21Protocol.VraagLoc(1983) is var l && l[6] == (0xC0 | 1983 >> 8) && l[7] == (1983 & 255));
Test("Wissel 1 is adres 0 op het netwerk", Z21Protocol.ZetWissel(1, false, true) is var w && w[5] == 0 && w[6] == 0 && w[7] == 0xA8);
Test("Uitgang 2 activeren is 0xA9", Z21Protocol.ZetWissel(5, true, true) is var w5 && w5[6] == 4 && w5[7] == 0xA9);
Hex("Vraag bezetmelders 11 - 20", Z21Protocol.VraagMelders(1), "0500 8100 01");
Test("Bezetmelders: voorbeeld van Roco", Z21Protocol.Lees([0x0F, 0, 0x80, 0, 1, 1, 0, 0xC5, 0, 0, 0, 0, 0, 0, 0]) is MelderInfo { Groep: 1 } mi && mi.Modules[0] == 1 && mi.Modules[2] == 0xC5);
Test("Kapot bericht wordt genegeerd", Z21Protocol.Lees([0x07, 0, 0x40, 0, 0x61, 0x01, 0x61]) is null);
Test("Half pakket geeft niets", !Z21Protocol.Splits([0x07, 0, 0x40]).Any());

// Alle stukken spoor sluiten op elkaar aan, in elke wisselstand
double Gat(string id, bool vooruit, Func<string, bool> af)
{
    if (Baanplan.Volgende(id, vooruit, af) is not { } v) return 0;
    var a = Baanplan.Stukken[id]; var b = Baanplan.Stukken[v.Id];
    var p = a.Op(vooruit ? a.Lengte : 0).Punt; var q = b.Op(v.Begin ? 0 : b.Lengte).Punt;
    return Math.Sqrt(Math.Pow(p.X - q.X, 2) + Math.Pow(p.Y - q.Y, 2));
}
Test("Spoorplan sluit overal aan", Baanplan.Stukken.Keys.All(id => new[] { true, false }.All(v => new[] { true, false }.All(af => Gat(id, v, _ => af) < 0.01))));
Test("Alleen het opstelspoor loopt dood", Baanplan.Stukken.Keys.Where(id => Baanplan.Volgende(id, true, _ => false) is null).SequenceEqual(["Opstel"]));

var dubbel = Instellingen.Standaard(); dubbel.Locs[1].Adres = 3;
Test("Dubbel locadres wordt geweigerd", !dubbel.Controleer().Gelukt);

var dubbelLicht = Instellingen.Standaard(); dubbelLicht.Overweg.Adres = 5;
Test("Overweg op een wisseladres wordt geweigerd", !dubbelLicht.Controleer().Gelukt);
var oud = Instellingen.Standaard(); oud.Schakelaars = []; oud.Wissels[4].Adres = 9; oud.VulAan();
Test("Oude instellingen krijgen overweg en licht op vrije adressen", oud.Schakelaars.Count == 6 && oud.Controleer().Gelukt);

// De weg: gesloten, vloeiend en alleen bij de twee overwegen over het spoor
double Ver(Punt a, Punt b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
foreach (var stand in new[] { false, true })
    foreach (var vooruit in new[] { false, true })
        Test($"Alle rails sluiten aan (wissels {(stand ? "om" : "recht")}, {(vooruit ? "vooruit" : "achteruit")})", Baanplan.Stukken.Values.All(k => Baanplan.Volgende(k.Id, vooruit, _ => stand) is not { } v
            || Ver(k.Op(vooruit ? k.Lengte : 0).Punt, Baanplan.Stukken[v.Id].Op(v.Begin ? 0 : Baanplan.Stukken[v.Id].Lengte).Punt) < 0.01));
var zonder = Instellingen.Standaard(); zonder.Wissels.RemoveAll(w => w.Id is "W6" or "W7"); zonder.Schakelaars[0].Adres = 6; zonder.VulAan();
Test("Oude instellingen krijgen W6 en W7 op een vrij adres", zonder.Wissels.Count == 7 && zonder.Controleer().Gelukt);
Test($"Weg is een gesloten rondje van {Weg.Lengte / 1000:0.0} m", Ver(Weg.Lijn.Op(0).Punt, Weg.Lijn.Op(Weg.Lengte).Punt) < 0.01 && Weg.Lengte is > 5100 and < 5250);
Test("Weg heeft geen knikken", Enumerable.Range(1, 515).All(i => { var d = Math.Abs(Weg.Lijn.Op(i * 10).Hoek - Weg.Lijn.Op(i * 10 - 10).Hoek) % 360; return Math.Min(d, 360 - d) < 9; }));
var spoor = Baanplan.Stukken.Values.SelectMany(s => Enumerable.Range(0, (int)(s.Lengte / 5) + 1).Select(i => s.Op(i * 5).Punt)).ToList();
Test("Weg raakt het spoor alleen bij de overwegen", Enumerable.Range(0, (int)(Weg.Lengte / 10)).Select(i => Weg.Lijn.Op(i * 10).Punt).Where(p => Weg.Overwegen.All(o => Ver(o, p) > 140)).All(p => spoor.Min(q => Ver(p, q)) > 60));
Test("Stopplekken liggen vrij van het spoor", Weg.Stopplekken.All(s => spoor.Min(q => Ver(Weg.Lijn.Op(s).Punt, q)) > 60));

// Echte UDP-verbinding met de nagebootste Z21
var map = Directory.CreateTempSubdirectory("treinbaan").FullName;
var opslag = new InstellingenOpslag(new Treinbaan.AppOmgeving(map, true), NullLogger<InstellingenOpslag>.Instance);
var z = new Z21Client(opslag, NullLogger<Z21Client>.Instance);
var demo = new DemoBaan(opslag, z);
async Task<bool> Wacht(Func<bool> klaar, int ms = 5000) { for (var i = 0; i < ms / 20; i++) { if (klaar()) return true; await Task.Delay(20); } return klaar(); }
var rijder = new Rijder(opslag, z); var dienst = new Dienstregeling(opslag, z, rijder, demo);
await z.StartAsync(default); await demo.StartAsync(default); await rijder.StartAsync(default); await dienst.StartAsync(default);
Test("Verbindt", await Wacht(() => z.Verbonden && z.Spanning));
Test("Demo begint met wissels rechtdoor en overweg open", await Wacht(() => opslag.Huidig.Wissels.All(w => z.Afbuigend(w) == false) && z.Aan(opslag.Huidig.Overweg) == false));
await z.Rijd(3, 60, false);
Test("Rijden komt terug van de Z21", await Wacht(() => z.Loc(3) is { Stap: 60, Vooruit: false }));
await z.ZetFunctie(3, 0, true); await z.ZetFunctie(3, 1, true); await z.ZetFunctie(3, 5, true); await z.ZetFunctie(3, 13, true); await z.ZetFunctie(3, 28, true);
Test("Functies F0, F1, F5, F13, F28", await Wacht(() => z.Loc(3).Functies == (1u | 1u << 1 | 1u << 5 | 1u << 13 | 1u << 28)));
await z.ZetFunctie(3, 1, false);
Test("Functie weer uit, rest blijft", await Wacht(() => !z.Loc(3).Functie(1) && z.Loc(3).Functie(5)));
var w1 = opslag.Huidig.Wissels[0];
await z.ZetWissel(w1, true);
Test("Wissel afbuigend", await Wacht(() => z.Afbuigend(w1) == true));
w1.Omgekeerd = true;
Test("Omgekeerd draait de betekenis om", z.Afbuigend(w1) == false);
await z.ZetWissel(w1, true);
Test("Omgekeerd schakelt goed", await Wacht(() => z.Afbuigend(w1) == true));
w1.Omgekeerd = false;
var overweg = opslag.Huidig.Overweg;
demo.OverwegVanzelf = false;
await z.StopLocs(); await z.ZetSchakelaar(overweg, true);
Test("Overweg dicht", await Wacht(() => z.Aan(overweg) == true));
Test("Auto's stoppen bij beide overwegen", await Wacht(() => demo.Autos.Count == 4 && demo.Autos.All(a => a.Wacht), 60000));
Test("Wachtende auto's staan vrij van het spoor", demo.Autos.All(a => spoor.Min(q => Ver(new Punt(a.X, a.Y), q)) > 60));
await z.ZetSchakelaar(overweg, false);
Test("Overweg open: auto's rijden weer", await Wacht(() => z.Aan(overweg) == false && demo.Autos.All(a => !a.Wacht), 8000));
// Vaak op een ander moment stilzetten: niemand blijft op het spoor staan.
var staatVrij = true; var staatStil = true; var opSpoor = 0;
for (var i = 0; i < 14; i++)
{
    demo.AutosRijden = true; await Task.Delay(1370);
    if (demo.Autos.Any(a => spoor.Min(q => Ver(new Punt(a.X, a.Y), q)) < 60)) opSpoor++;
    demo.AutosRijden = false;
    staatStil &= await Wacht(() => demo.Autos.All(a => a.Wacht), 8000);
    var plek = demo.Autos; await Task.Delay(300);
    staatStil &= plek.SequenceEqual(demo.Autos);
    staatVrij &= demo.Autos.All(a => spoor.Min(q => Ver(new Punt(a.X, a.Y), q)) > 60);
}
Test("Auto's staan stil na Stilstaan", staatStil);
Test($"Niemand blijft op een overweg staan ({opSpoor} keer was er een op)", staatVrij && opSpoor > 0);
demo.AutosRijden = true;
Test("Auto's rijden weer", await Wacht(() => demo.Autos.Any(a => !a.Wacht)));
await z.ZetSchakelaar(opslag.Huidig.Lichten.First(), true);
Test("Licht aan, overweg blijft open", await Wacht(() => z.Aan(opslag.Huidig.Lichten.First()) == true) && z.Aan(overweg) == false);
demo.OverwegVanzelf = true; demo.WisMelding();
var dichtGezien = false; var openGezien = false; var fout = false;
await z.Rijd(3, 50, true);
for (var i = 0; i < 1500; i++)
{
    var dichtNu = z.Aan(overweg) == true; dichtGezien |= dichtNu; openGezien |= dichtGezien && !dichtNu;
    fout |= demo.Melding?.StartsWith("Een auto") == true;
    await Task.Delay(20);
}
Test("Overweg gaat vanzelf dicht en weer open", dichtGezien && openGezien);
Test("Geen auto op de overweg als de trein komt", !fout);
await z.StopAlles();
Test("Alles stoppen zet locs stil", await Wacht(() => z.Gestopt && z.Loc(3).Stap == 0));
await z.ZetSpanning(false);
Test("Spanning uit", await Wacht(() => !z.Spanning));
await z.ZetSpanning(true);
Test("Vrijgeven", await Wacht(() => z.Spanning && !z.Gestopt));
await z.Rijd(3, 40, true); await Wacht(() => z.Loc(3).Stap == 40);
await z.StopLocs();
Test("App uit beeld: locs stil, spanning blijft aan", await Wacht(() => z.Loc(3).Stap == 0) && z.Spanning && !z.Gestopt);
z.Herverbind();
Test("Verbindt opnieuw na netwerkwissel", await Wacht(() => !z.Verbonden, 2000) && await Wacht(() => z.Verbonden));
// Rustig rijden en de dienstregeling
await Wacht(() => z.Spanning && z.Loc(3).Stap == 0);
await rijder.Zet(3, 63, true);
await Task.Delay(1000); var halverwege = z.Loc(3).Stap;
Test($"Trekt geleidelijk op (na 1 s stap {halverwege})", halverwege is > 5 and < 30 && rijder.Doel(3) == 63);
Test("Komt precies op de gekozen snelheid", await Wacht(() => z.Loc(3).Stap == 63, 6000));
await rijder.Stop(3); await Task.Delay(500);
Test("Remt geleidelijk", z.Loc(3).Stap is > 20 and < 63);
await rijder.Stop(3);
Test("Nog eens Stop is direct stil", await Wacht(() => z.Loc(3).Stap == 0, 300));
await rijder.Zet(3, 60, true); await Wacht(() => z.Loc(3).Stap > 25); await rijder.Zet(3, 0, false);
Test("Omkeren: eerst stil, dan pas de andere richting", await Wacht(() => { var l = z.Loc(3); return l.Stap == 0 && !l.Vooruit; }, 6000)); await Task.Delay(1500);
Test("en die richting blijft staan", z.Loc(3) is { Stap: 0, Vooruit: false });
opslag.Huidig.Rustig = false; await rijder.Zet(3, 60, false); Test("Rustig uit: direct op snelheid", await Wacht(() => z.Loc(3) is { Stap: 60, Vooruit: false }, 300));
await rijder.Zet(3, 40, true); Test("Rustig uit: keert om en rijdt weg", await Wacht(() => z.Loc(3) is { Stap: 40, Vooruit: true }, 3000)); opslag.Huidig.Rustig = true;
await rijder.Zet(3, 100, true); await Wacht(() => z.Loc(3).Stap > 60);
await z.StopAlles();
await Task.Delay(600);
Test("Alles stoppen wint van optrekken", z.Loc(3).Stap == 0 && z.Gestopt);
await z.ZetSpanning(true); await Wacht(() => !z.Gestopt);
// Een tweede regelaar, zoals de multiMAUS
using (var muis = new System.Net.Sockets.UdpClient())
{
    muis.Connect("127.0.0.1", z.Nagebootst!.Poort);
    var over = 0; rijder.Overgenomen += a => over = a;
    foreach (var stand in new[] { 0, 90 })
    {
        over = 0; await rijder.Zet(3, 110, true, 5); await Wacht(() => z.Loc(3).Stap > 30);
        muis.Send(Z21Protocol.ZetRijden(3, stand, true));
        Test($"Andere regelaar naar {stand}: app laat los", await Wacht(() => over == 3, 500));
        await Task.Delay(700); Test($"en de loc blijft op {stand}", z.Loc(3).Stap == stand);
        await z.StopLocs(); await Wacht(() => z.Loc(3).Stap == 0);
    }
}
await z.StopLocs(); await Wacht(() => z.Loc(3).Stap == 0);
{
    // Verse demo, zodat beide treinen op hun eigen baan staan
    opslag.Bewaar(opslag.Kopie()); await Wacht(() => !z.Verbonden); await Wacht(() => z.Verbonden && z.Spanning); demo.OverwegVanzelf = true;
    var (buiten, binnen) = (opslag.Huidig.Locs[0], opslag.Huidig.Locs[1]);
    buiten.Dienst!.Snelheid = 80; buiten.Dienst.Wachttijd = 2; binnen.Dienst!.Snelheid = 80; binnen.Dienst.Rondes = 1; binnen.Dienst.Wachttijd = 2;
    var a1 = await dienst.Start(buiten); var a2 = await dienst.Start(binnen);
    Test($"Twee diensten starten {a1.Fout}{a2.Fout}", a1.Gelukt && a2.Gelukt && await Wacht(() => z.Loc(3).Stap == 101 && z.Loc(4).Stap == 101, 9000));
    demo.WisMelding();
    var plekken = new List<int>(); var sporen = new HashSet<string>(); var stil = false;
    var einde = DateTime.UtcNow.AddSeconds(75);
    while (DateTime.UtcNow < einde)
    {
        if (dienst.Tekst(4).StartsWith("Wacht")) { if (!stil) { var v = demo.Beeld[3]; plekken.Add((int)v.X); sporen.Add(v.Y < 700 ? "inhaal" : "hoofd"); } stil = true; } else stil = false;
        await Task.Delay(50);
    }
    Test($"Binnenbaan stopt steeds bij het perron (x = {string.Join(", ", plekken)})", plekken.Count >= 3 && plekken.All(x => x is > 380 and < 650));
    Test("Om de beurt hoofdspoor en inhaalspoor", sporen.Count == 2);
    Test($"Geen botsing of andere melding {demo.Melding}{dienst.Melding}", demo.Melding is null && dienst.Melding is null && dienst.Rijdt(3) && dienst.Rijdt(4));
    binnen.Dienst.Binnen = false;
    await dienst.Stop(4); Test("Tweede dienst op dezelfde baan wordt geweigerd", !(await dienst.Start(binnen)).Gelukt);
    binnen.Dienst.Binnen = true; await Wacht(() => z.Loc(4).Stap == 0);
    await z.ZetWissel(opslag.Huidig.Wissel("W4"), true);
    Test("Verkeerde wissel stopt de dienst", await Wacht(() => !dienst.Rijdt(3) && z.Loc(3).Stap == 0, 8000) && dienst.Melding is not null);
    await z.ZetWissel(opslag.Huidig.Wissel("W4"), false); await z.ZetWissel(opslag.Huidig.Wissel("W3"), false);
    await dienst.Start(buiten); await Wacht(() => z.Loc(3).Stap > 20); await z.StopAlles(); await Task.Delay(500);
    Test("Alles stoppen beëindigt de dienst", !dienst.Rijdt(3) && z.Loc(3).Stap == 0);
    await z.ZetSpanning(true); await Wacht(() => !z.Gestopt);
    // Verse demo voor de volgende controles
    opslag.Bewaar(opslag.Kopie()); await Wacht(() => !z.Verbonden); await Wacht(() => z.Verbonden && z.Spanning); w1 = opslag.Huidig.Wissels[0];
}
// Overloop voor: vooruit van de buitenbaan naar de binnenbaan
{
    demo.WisMelding();
    foreach (var (id, af) in new[] { ("W1", false), ("W2", false), ("W3", false), ("W4", false), ("W5", true) }) await z.ZetWissel(opslag.Huidig.Wissel(id), af);
    await z.Rijd(4, 126, true); await Wacht(() => demo.Melding?.StartsWith("Einde") == true, 20000); await z.ZetWissel(opslag.Huidig.Wissel("W5"), false); demo.WisMelding();
    foreach (var id in new[] { "W6", "W7" }) await z.ZetWissel(opslag.Huidig.Wissel(id), true);
    Test("Buitenbaan bij de start", demo.StaatBinnen(3) == false);
    await z.Rijd(3, 126, true);
    Test($"Overloop voor brengt de trein op de binnenbaan {demo.Melding}", await Wacht(() => demo.StaatBinnen(3) == true, 20000) && demo.Beeld[0].Y is > 700 and < 730 && demo.Melding is null);
    await z.Rijd(3, 0, true);
    opslag.Bewaar(opslag.Kopie()); await Wacht(() => !z.Verbonden); await Wacht(() => z.Verbonden && z.Spanning); w1 = opslag.Huidig.Wissels[0]; demo.WisMelding();
}
// Opstelspoor: trein op de binnenbaan rijdt naar binnen en stopt bij het stootblok
await z.ZetWissel(w1, false);
await z.ZetWissel(opslag.Huidig.Wissels[4], true);
await z.Rijd(4, 126, true);
demo.WisMelding();
Test("Trein stopt bij het stootblok", await Wacht(() => demo.Melding?.StartsWith("Einde") == true && z.Loc(4).Stap == 0, 20000));
Test("Hele trein staat op het opstelspoor", demo.Beeld.Skip(3).All(v => v.Y > 20 && v.Y < 70 && v.X < 1381));
var nieuw = opslag.Kopie(); nieuw.Demo = false; nieuw.Z21Adres = "127.0.0.1"; nieuw.Poort = 1;
Test("Instellingen bewaren", opslag.Bewaar(nieuw).Gelukt);
await Task.Delay(1500);
Test("Zonder Z21: niet verbonden, geen crash", !z.Verbonden && !(await z.Rijd(3, 10, true)).Gelukt);
using (var echt = new Z21Simulator())
{
    nieuw = opslag.Kopie(); nieuw.Poort = echt.Poort; opslag.Bewaar(nieuw);
    Test("Vindt de Z21 zodra die aan staat", await Wacht(() => z.Verbonden, 8000));
    // Buiten de demo, zonder melders: wissels niet zelf omzetten en op tijd rijden
    await Wacht(() => z.Spanning);
    var l3 = opslag.Huidig.Locs[0]; l3.Dienst!.Rijtijd = 5; l3.Dienst.Wachttijd = 2; l3.Dienst.Snelheid = 40;
    Test("Echte baan: weigert zolang de wissels niet goed staan", !(await dienst.Start(l3)).Gelukt && z.Afbuigend(opslag.Huidig.Wissel("W3")) is null);
    foreach (var id in new[] { "W3", "W4", "W6", "W7" }) await z.ZetWissel(opslag.Huidig.Wissel(id), false); await Wacht(() => z.Afbuigend(opslag.Huidig.Wissel("W7")) == false);
    Test("Echte baan zonder melder: rijdt op tijd", (await dienst.Start(l3)).Gelukt && await Wacht(() => z.Loc(3).Stap == 50, 6000) && await Wacht(() => z.Loc(3).Stap == 0, 9000) && await Wacht(() => z.Loc(3).Stap > 10, 6000));
    // Met een melder op module 2, ingang 3
    await dienst.Stop(3); await Wacht(() => z.Loc(3).Stap == 0);
    opslag.Huidig.Melders[0].Adres = 11; l3.Dienst.Rondes = 1; l3.Dienst.Wachttijd = 30;
    await dienst.Start(l3); await Wacht(() => z.Loc(3).Stap == 50, 6000); await Task.Delay(6000);
    var reedDoor = z.Loc(3).Stap == 50; await echt.ZetBezet(11, true);
    Test("Echte baan met melder: stopt pas bij de melder", reedDoor && await Wacht(() => z.Loc(3).Stap == 0, 5000));
    await dienst.Stop(3); await Wacht(() => z.Loc(3).Stap == 0);
    // Verbinding weg tijdens een dienst: de trein moet na het herverbinden stoppen
    await echt.ZetBezet(11, false); await dienst.Start(l3); await Wacht(() => z.Loc(3).Stap == 50, 6000);
    z.Herverbind();
    Test("Storing tijdens een dienst: trein stopt na herverbinden",
        await Wacht(() => !z.Verbonden, 2000) && await Wacht(() => z.Verbonden) && await Wacht(() => z.Loc(3).Stap == 0) && !dienst.Rijdt(3));
}
Test("Merkt dat de Z21 weg is", await Wacht(() => !z.Verbonden, 12000));
await dienst.StopAsync(default); await rijder.StopAsync(default); await z.StopAsync(default); await demo.StopAsync(default);
File.WriteAllText(Path.Combine(map, "instellingen.json"), "kapot");
_ = new InstellingenOpslag(new Treinbaan.AppOmgeving(map, true), NullLogger<InstellingenOpslag>.Instance);
Test("Kapot instellingenbestand blijft als kopie bewaard", File.ReadAllText(Path.Combine(map, "instellingen.json.fout")) == "kapot");
Directory.Delete(map, true);
Console.WriteLine(fouten == 0 ? "\nAlles goed." : $"\n{fouten} fout(en).");
return fouten == 0 ? 0 : 1;
