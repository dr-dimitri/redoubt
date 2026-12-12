# Redoubt

Echtzeit-Taktikspiel an der Somme 1916. Wähle Beaumont-Hamel oder
Pozières, die alliierte oder deutsche Seite und eine von drei
Schwierigkeitsstufen. Eine Partie dauert 90 Sekunden.

## Spielen

Öffne nach dem Export `build/Redoubt.app`. Im Menü navigierst du mit
der Maus oder mit Tab und Eingabe. „Losspielen“ beendet die Einweisung
und startet die Uhr.

Mit Linksklick einen Trupp wählen, mit Umschalt weitere hinzufügen.
Rechtsklick oder Ctrl-Klick gibt ein Ziel vor, S hält an. Verschiebe die
Kamera mit den Pfeiltasten und zoome mit dem Mausrad oder Trackpad.
Die Leertaste pausiert, R startet neu.

Eine allein besetzte Zone zählt jede Sekunde einen Punkt.
Bei geteilter Kontrolle sinkt die Ausdauer. Erschöpfte Trupps kehren
zum Start zurück und erholen sich zwei Sekunden lang. Danach brauchen
sie einen neuen Auftrag.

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
Die Abnahme im exportierten Spiel startet über
`build/Redoubt.app/Contents/MacOS/Redoubt -- --abnahme`.
[Build und Testergebnisse](docs/Abnahme.md)

## Grafiktest

Der Export startet mit `-- --benchmark` eine Messung mit pausierter
Spielzeit. Für Pozières zusätzlich `--pozieres` angeben. Auf dem Apple
M2 Pro mit Metal, Forward+ und 1280 × 800 Pixeln ergaben 60 Bilder je
Kameragröße nach 15 Aufwärmbildern folgende Zeiten in Millisekunden.

| Ort | Kameragröße | Sichtbare Trupps | Median | 95. Perzentil |
| --- | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | 18 | 3 | 8,31 | 9,17 |
| Beaumont-Hamel | 10 | 2 | 8,31 | 9,67 |
| Beaumont-Hamel | 5 | 1 | 8,35 | 15,61 |
| Pozières | 18 | 3 | 8,32 | 8,99 |
| Pozières | 10 | 3 | 8,30 | 9,41 |
| Pozières | 5 | 2 | 8,29 | 9,54 |

Gelände, Vegetation, Gebäude und Figuren sind prozedural erzeugt.
Die beiden Vorschauen stammen aus den eigenen Godot-Szenen.
[Historische Quellen und Vereinfachungen](docs/Somme-1916.md)
