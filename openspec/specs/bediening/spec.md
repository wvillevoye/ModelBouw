# Bediening

## Requirements

### Requirement: Treinen rijden
De app SHALL per loc snelheid, richting en functies kunnen instellen.

#### Scenario: Omkeren tijdens het rijden
- **WHEN** de gebruiker de andere richting kiest terwijl de loc rijdt
- **THEN** stopt de loc eerst en krijgt daarna pas de nieuwe richting

#### Scenario: Wegrijden in de demo
- **WHEN** de gebruiker in de demo Vooruit of Achteruit kiest terwijl de loc stilstaat
- **THEN** rijdt de loc meteen weg in die richting; op de echte baan verandert alleen de richting

### Requirement: Rustig optrekken en afremmen
De app SHALL snelheid geleidelijk veranderen, in de demo en met de echte Z21.

#### Scenario: Andere regelaar
- **WHEN** een loc tijdens het optrekken met de multiMAUS wordt bediend
- **THEN** laat de app die loc los en blijft de stand van de multiMAUS gelden

#### Scenario: Alles stoppen tijdens optrekken
- **WHEN** de gebruiker Alles stoppen kiest
- **THEN** staat alles direct stil en geeft de app daarna geen snelheid meer

### Requirement: Dienstregeling
De app SHALL per loc een dienst kunnen rijden: rijden, stoppen, wachten en weer vertrekken.

#### Scenario: Zonder bezetmelder
- **WHEN** er geen melder is ingesteld
- **THEN** stopt de trein na de ingestelde rijtijd

#### Scenario: Met bezetmelder
- **WHEN** de trein voor de laatste ronde de melder van het station oprijdt
- **THEN** remt hij en staat hij stil bij het station

#### Scenario: Wissels op de echte baan
- **WHEN** een wissel verkeerd staat bij het starten
- **THEN** weigert de app en zegt welke wissel goed moet; de app zet hem niet zelf om

#### Scenario: Zelfde baan
- **WHEN** er al een dienst op die baan rijdt
- **THEN** weigert de app een tweede

### Requirement: Wissels schakelen
De app SHALL de zeven wissels een voor een schakelen en de gemelde stand tonen.

#### Scenario: Overloop
- **WHEN** de gebruiker een wissel van een overloop omzet (W3 of W4 achter, W6 of W7 voor)
- **THEN** gaat de andere wissel mee

### Requirement: Overwegen
De app SHALL beide overwegen met één adres dicht en open zetten en de gemelde stand tonen.

#### Scenario: Overweg dicht
- **WHEN** de gebruiker Dicht kiest
- **THEN** knipperen de kruisen op de tekening en wachten de auto's in de demo bij de stopplek

#### Scenario: Demo
- **WHEN** in de demo een rijdende trein een overweg nadert en Vanzelf aan staat
- **THEN** gaat de overweg op tijd dicht en daarna weer open

### Requirement: Auto's stilzetten
De app SHALL in de demo alle auto's met een knop kunnen stilzetten en weer laten rijden.

#### Scenario: Auto op de overweg
- **WHEN** de gebruiker Stilstaan kiest terwijl een auto op een overweg is
- **THEN** rijdt die auto eerst door tot hij vrij van het spoor staat

### Requirement: Verlichting
De app SHALL vijf lichtgroepen apart en samen kunnen schakelen.

#### Scenario: Oude instellingen
- **WHEN** een instellingenbestand nog geen overweg en lichtgroepen bevat
- **THEN** vult de app die aan op vrije adressen en blijft de rest gelijk

### Requirement: Weergave in 3D
De app SHALL het spoorplan plat en in 3D kunnen tonen, met dezelfde standen en bediening.

#### Scenario: Wissel in 3D
- **WHEN** de gebruiker in 3D op het bordje van een wissel drukt
- **THEN** schakelt de wissel zoals op het platte plan en wordt het gekozen been geel

#### Scenario: Meerijden
- **WHEN** de demo aan staat en de gebruiker "Mee met" een loc kiest
- **THEN** volgt het beeld de voorkant van de trein, ook door de tunnel

#### Scenario: Geen 3D mogelijk
- **WHEN** de browser geen 3D ondersteunt
- **THEN** toont de app dat en blijft het platte plan bruikbaar

### Requirement: Alles stoppen
De app SHALL met één knop alle locs laten stoppen.

#### Scenario: Weer vrijgeven
- **WHEN** alles gestopt is
- **THEN** rijdt er niets totdat de gebruiker vrijgeeft of een loc opnieuw snelheid geeft

### Requirement: Verbinding
De app SHALL tonen of de Z21 bereikbaar is en zelf opnieuw verbinden.

#### Scenario: Z21 valt weg
- **WHEN** de Z21 zes seconden niets meldt
- **THEN** toont de app dat en geeft een opdracht een foutmelding

### Requirement: Android-app
De Android-app SHALL zonder tussenliggende computer met de Z21 praten.

#### Scenario: App uit beeld
- **WHEN** de app naar de achtergrond gaat en de instelling daarvoor aan staat
- **THEN** zet de app alle rijdende locs stil en laat de railspanning aan

### Requirement: Bouwboek
De webapp SHALL het bouwboek als pdf tonen en laten downloaden.

#### Scenario: Op een telefoon
- **WHEN** de gebruiker het bouwboek op een telefoon opent
- **THEN** staan de bladen onder elkaar in de pagina en kan hij het ook als pdf openen of downloaden

### Requirement: Excel-plan
De webapp SHALL het Excel-plan per tabblad tonen, alleen om te lezen, en laten downloaden.

#### Scenario: Tabblad kiezen
- **WHEN** de gebruiker een tabblad kiest
- **THEN** toont de pagina de tabel met de kleuren, bedragen, links en tekeningen uit het bestand

### Requirement: Tunnelmallen en printen
De webapp SHALL de mallen van de tunnelberg tonen en de mallen en het bouwboek kunnen printen.

#### Scenario: Mal op ware grootte
- **WHEN** de gebruiker bij Tunnel Printen kiest
- **THEN** opent het printvenster met de pdf zelf en staat op de pagina dat 100% nodig is

### Requirement: Uitleg over de Z21
De app SHALL een handleiding voor de Z21 tonen, met de adressen die nu zijn ingesteld.

#### Scenario: Ander adres
- **WHEN** de gebruiker een adres verandert bij Instellingen
- **THEN** staat het nieuwe adres ook in de handleiding
