# Seinhuis

Bedieningsapp voor een H0-baan met Roco Z21 START newGen.

- .NET 10, C#. Webapp (Blazor Server) en Android-app (MAUI Blazor Hybrid) delen `Treinbaan.Kern`.
- Alleen NuGet-pakketten van Microsoft zelf. Uitzondering: three.js 0.180 (MIT) staat als bestand in `Treinbaan.Kern/wwwroot/three`, voor de weergave in 3D.
- Eén `Z21Client` (BackgroundService) praat via UDP met de Z21; alle browsers delen die.
- `Z21Simulator` spreekt hetzelfde protocol, dus demo en echt gebruiken dezelfde code.
- Verwachte fouten gaan via `Result`, niet via exceptions.
- Geen database: instellingen staan in `data/instellingen.json`.
- Draait in Docker op Linux (amd64) en op een Raspberry Pi (arm64), zonder root en met alleen-lezen bestandssysteem.
