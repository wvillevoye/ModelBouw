# Seinhuis: bediening voor je modelspoorbaan

## Proberen (nu al, zonder Z21)

Nodig: .NET 10 SDK, of Visual Studio 2026 met `Treinbaan.slnx`.

    dotnet run --project Treinbaan

Of dubbelklik op `start-windows.cmd` (Windows) of start `./start-linux.sh` (Zorin).

Open http://localhost:8080. De app start in de demo: een nagebootste Z21 laat twee treinen over je spoorplan rijden.
Druk bij een loc op Vooruit of Achteruit, of schuif de snelheid omhoog. Vanuit stilstand rijdt hij in de demo meteen weg;
op de echte baan kiezen die knoppen alleen de richting.

## Plat of 3D

Boven het spoorplan kies je Plat of 3D. In 3D zie je de baan met de tunnelberg, de stad, het station en de huizen.

- De berg is opgebouwd uit de zeven lagen XPS (40 mm) van "tunnelberg-mallen-A4", met portalen van 202 x 120 mm. De lagen staan in
  `Treinbaan.Kern/wwwroot/berg.js`. De mal van 30 december 2026 past op het spoorplan; de berg op het scherm is bovenaan iets smaller dan de mal.
- De treinen zijn op schaal: BR 132 met twee rijtuigen en NS 1983 met twee wagens. Voor een andere loc kies je bij Instellingen "Eenvoudig".

- Slepen draait, scrollen of knijpen zoomt. Met Overzicht, Station, Stad, Overweg, Tunnel en Kopse kant spring je naar een vaste plek.
- Druk op een bordje (W1 - W7) om die wissel om te zetten.
- "Mee met ..." laat je voorop de trein meerijden (alleen in de demo).
- "Avond" maakt het donker; de lampen volgen de knoppen bij Verlichting.
- 3D werkt ook zonder internet. Het adres eindigt dan op `?beeld=3d`; daar kun je een bladwijzer van maken.

## Bouwboek

Het bouwboek staat in de webapp onder Bouwboek, rechtsboven. Nieuwe versie: vervang `Treinbaan/wwwroot/bouwboek.pdf`
(zelfde naam) en bouw opnieuw. In de Android-app zit het bouwboek niet.

De mallen voor de tunnelberg staan onder Tunnel (`Treinbaan/wwwroot/tunnel.pdf`). Print ze op 100% en meet de controlelijn na.

Het Excel-plan staat onder Plan, om te bekijken en te downloaden. Nieuwe versie: vervang `Treinbaan/wwwroot/plan.xlsx`.
Sla het eerst op in Excel zelf, dan kloppen de bedragen.

## Met de echte Z21

Uitgebreide uitleg staat in de app onder Z21. Kort:

1. Zet de Z21 in je thuisnetwerk, of verbind de computer met het wifi-netwerk Z21-start-XXXX.
2. Zoek het IP-adres op in de Z21-app of in je router.
3. Ga in Seinhuis naar Instellingen, zet de demo uit, vul het adres in en kies Bewaren.
4. Test eerst met een loc op lage snelheid. Zet daarna elke wissel een keer om.
   Reageert een wissel andersom, zet dan "Omgekeerd" aan.

## Rustig rijden

Locs trekken geleidelijk op en remmen geleidelijk af, ook op de echte baan. De tijd kies je bij Instellingen, Rijden.

- Stop remt rustig. Druk nog een keer op Stop en de loc staat direct stil.
- Alles stoppen werkt altijd direct.
- Pak je de multiMAUS of een andere regelaar, dan laat Seinhuis die loc meteen los.
- De loc remt zelf ook al wat na (CV3 en CV4 in de decoder). Voelt het te traag, maak dan de tijd in Seinhuis korter.

## Wisselen van baan

- Overloop achter (W3 + W4): vooruit van de binnenbaan naar de buitenbaan.
- Overloop voor, bij het station (W6 + W7): vooruit van de buitenbaan naar de binnenbaan, op het hoofdspoor.
- Achteruit gaat het precies andersom. Zet daarna weer Eigen baan, anders wisselt de trein elke ronde.

Voor W6 en W7 zijn twee wissels rechts (42535) nodig, elk in plaats van een rechte rail G1 (42510), en twee aandrijvingen (42624).
W6 ligt in het hoofdspoor direct links van W2; W7 ligt in de buitenbaan daar schuin tegenover, direct naast de rechterbocht.

## Dienstregeling

Met Dienst starten rijdt een loc zelf: rijden, stoppen, wachten en weer vertrekken. Per loc kies je baan, snelheid en tijden.
Er kan een dienst op de buitenbaan en een op de binnenbaan rijden. Zelf bedienen stopt de dienst van die loc.

| | Zonder bezetmelder | Met bezetmelder |
|---|---|---|
| Wanneer stopt hij | na de rijtijd | na het aantal rondes, bij het station |
| Waar stopt hij | niet op een vaste plek | steeds op ongeveer dezelfde plek |
| Inhaalspoor | je kiest zelf vooraf | om de beurt, vanzelf |

- De Z21 START newGen heeft geen R-Bus-aansluiting. Daar rijden diensten dus op tijd.
- Een Z21 met R-Bus kan wel bezetmelders gebruiken, zoals de Roco 10819: M1 station buitenbaan, M2 station binnenbaan
  (hoofdspoor en inhaalspoor samen) en M3 achterkant binnenbaan. Vul de adressen in bij Instellingen.
- Op de echte baan zet je de wissels zelf goed voordat je start; Seinhuis weigert als ze verkeerd staan.
- Laat een dienst nooit rijden zonder toezicht. Zet per baan maar een trein neer. De app ziet andere treinen niet.
- De overwegen bedien je op de echte baan nog steeds zelf.
- Webapp: een dienst rijdt door als je de browser sluit.

## Overwegen en licht

De knoppen Open en Dicht bedienen beide overwegen tegelijk: de kruisen knipperen en de stopplekken houden de auto's tegen.
In de demo zet je alle auto's stil met Stilstaan; een auto op een overweg rijdt eerst door. Op de echte baan stopt Seinhuis
auto's alleen bij de stopplekken, met Dicht.
De verlichting schakel je per groep, zoals in het lichtplan.

Hiervoor is een schakeldecoder nodig, bijvoorbeeld de Roco 10836 (Z21 switch DECODER). Zonder decoder doen deze knoppen
op de echte baan niets; in de demo werken ze wel.

| Adres | Wat |
|---|---|
| 1 - 7 | wissels W1 - W7 |
| 9 - 13 | lichtgroepen A - E |
| 14 | beide overwegen, via een relais met twee contacten |

- Eén 10836 heeft 8 uitgangen en krijgt hier adres 9 tot en met 16. Zet de uitgangen op blijvend aan, niet op een korte puls.
- Het relais houdt de voeding van de kruisen en die van de stopplekken gescheiden.
- Adressen aanpassen, of aan en uit omdraaien: Instellingen.
- In de demo gaat de overweg vanzelf dicht. Op de echte baan weet de app niet waar de trein is; daar druk je zelf op Dicht.

Had je Seinhuis al? Je oude instellingen blijven werken; de overweg en het licht komen er vanzelf bij.

## Met Docker op Linux

Nieuwe versie? Een herstart is niet genoeg: bouw opnieuw met `./start-docker.sh` of `docker compose up -d --build`.
Onderaan elke pagina staat wanneer jouw versie is gebouwd.

Werkt op Zorin, Ubuntu en andere Linux-computers, en op een Raspberry Pi 4 of 5 met een 64-bit systeem.
Je hebt dan geen .NET nodig; alles zit in de container. Bij de eerste keer is internet nodig.

Docker installeren op Zorin of Ubuntu (een keer):

    sudo apt update
    sudo apt install docker.io docker-compose-v2 docker-buildx
    sudo usermod -aG docker $USER

Meld je daarna af en weer aan.

Seinhuis starten, vanuit de map met `docker-compose.yml`:

    ./start-docker.sh

of zonder script:

    docker compose up -d --build

Open http://localhost:8080. Op je telefoon: http://<adres-van-de-computer>:8080

| Wat | Opdracht |
|---|---|
| Kijken of hij draait | `docker compose ps` |
| Meldingen bekijken | `docker compose logs -f` |
| Stoppen | `docker compose down` |
| Nieuwe versie | nieuwe zip uitpakken over de oude map, dan `./start-docker.sh` |
| Andere poort | `SEINHUIS_POORT=8090 ./start-docker.sh` |

- De app start vanzelf mee met de computer.
- De instellingen staan in het volume `seinhuis_instellingen`. Gebruik geen `docker compose down -v`, want dat wist ze.
- De Z21 vindt de app via het IP-adres bij Instellingen. Computer en Z21 moeten in hetzelfde netwerk zitten.
- Lukt openen op je telefoon niet, dan houdt de firewall het misschien tegen: `sudo ufw allow from 192.168.0.0/24 to any port 8080 proto tcp`
  (pas het netwerk aan als jouw adressen anders beginnen).

## Als Android-app

De telefoon praat dan zelf met de Z21; een laptop of Pi is niet nodig.

Nodig: Visual Studio 2026 met het onderdeel ".NET MAUI" (of `dotnet workload install maui-android`).

1. Open `Treinbaan.Android.slnx`.
2. Zet op je telefoon Ontwikkelaarsopties en USB-foutopsporing aan en sluit hem aan met een kabel.
3. Kies je telefoon in Visual Studio en druk op Start.

Een los installatiebestand (apk) maken:

    dotnet publish Treinbaan.Mobiel -f net10.0-android -c Release

Zoek daarna in `Treinbaan.Mobiel/bin/Release/net10.0-android` het bestand dat eindigt op `-Signed.apk`.

De app houdt het scherm aan. Gaat hij uit beeld, dan stopt hij de rijdende locs; dat kun je uitzetten bij Instellingen.
Dat stoppen lukt alleen zolang er verbinding is. Houd dus altijd de multiMAUS bij de hand.

## Opbouw

- `Treinbaan.Kern`: Z21-verbinding, spoorplan, demo en alle schermen. Hier pas je de app aan.
- `Treinbaan`: webapp voor laptop of Raspberry Pi.
- `Treinbaan.Mobiel`: Android-app.
- `Treinbaan.Zelftest`: controles.

## Goed om te weten

- Webapp: sluit je de browser, dan rijden de treinen door. Stop ze eerst.
- Met de echte Z21 staan er geen treinen op de tekening. De Z21 weet niet waar een trein is; daarvoor zijn sensoren nodig.
- De app heeft geen wachtwoord. Gebruik hem alleen in je eigen netwerk en zet hem niet open naar internet.
- De multiMAUS, de Lokmaus en de Z21-app kun je tegelijk blijven gebruiken; Seinhuis neemt hun standen over.

## Controleren

    dotnet run --project Treinbaan.Zelftest

De berichten volgen de "Z21 LAN Protocol Specification" 1.13 van z21.eu.
