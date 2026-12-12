# redoubt
Taktikspiel im C&amp;C Stil vor der Kulisse des 1. Weltkrieges

## Entwicklung auf macOS

Mit .NET SDK 10 startet `dotnet run --project Checks -- 1916` den
grafiklosen KI-Test. Die Zahl ist der Startwert. Derselbe Wert erzeugt
dieselbe Karte und dasselbe Entscheidungsprotokoll. Der Lauf prüft
Wiederholbarkeit, Sichtgrenzen, ungültige Befehle und das Zeitlimit.

Für das Spiel `dotnet build Game/Redoubt.csproj` ausführen und
`Game/project.godot` in Godot 4.8 .NET öffnen.
