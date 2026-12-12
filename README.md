# redoubt
Taktikspiel im C&amp;C Stil vor der Kulisse des 1. Weltkrieges

## Entwicklung auf macOS

Mit .NET SDK 10 startet `dotnet run --project Checks -- 1916` den
grafiklosen KI-Test. Die Zahl ist der Startwert. Derselbe Wert erzeugt
dieselbe Karte und dasselbe Entscheidungsprotokoll. Der Lauf prüft
Wiederholbarkeit, Sichtgrenzen, ungültige Befehle und das Zeitlimit.
Optional folgen Profil und Seite, etwa `dotnet run --project Checks -- 1916 Schwer Gold`.
Zur Auswahl stehen Leicht, Normal (Standard), Schwer sowie Blue (Standard)
und Gold. Der Vergleich spielt zusätzlich die Startwerte 1916 bis 1925 mit
jedem Profil auf beiden Seiten gegen den Vergleichsgegner.

Für das Spiel `dotnet build Game/Redoubt.csproj` ausführen und
`Game/project.godot` in Godot 4.8 .NET öffnen.
Die macOS-Exportvorlage für Godot 4.8 .NET installieren, den Ordner
`build` im Projektstamm anlegen und das Exportprofil `macOS` verwenden.

Mit Linksklick einen Trupp wählen, mit Umschalt weitere hinzufügen.
Rechtsklick gibt ein Ziel vor, S hält an, die Leertaste pausiert und R
startet neu. Eine allein besetzte Zone zählt jede Sekunde einen Punkt.
Bei geteilter Kontrolle sinkt die Ausdauer. Erschöpfte Trupps kehren
zum Start zurück und erholen sich zwei Sekunden lang.
