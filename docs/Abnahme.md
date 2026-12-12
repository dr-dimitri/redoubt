# Abnahme des Somme-Prototyps

Der Release-Export aus einem frischen lokalen Checkout von `48151dc` wurde am 12. Dezember 2026 auf einem Apple M2 Pro mit Metal und Forward+ ausgeführt. Verwendet wurden Godot 4.8 .NET, die zugehörige macOS-Exportvorlage, .NET SDK 10.0.405 und die Laufzeit 10.0.16. Der Universal-Build enthält arm64 und x86_64. Die Ausführung wurde auf Apple Silicon geprüft.

## Reproduktion

Im Projektstamm mit der .NET-Ausgabe von Godot als `godot` im Suchpfad ausführen.

```sh
dotnet run --project Checks -- 1916
dotnet build Game/Redoubt.csproj
mkdir -p build
godot --headless --path Game --export-release macOS ../build/Redoubt.app
codesign --verify --deep --strict build/Redoubt.app
build/Redoubt.app/Contents/MacOS/Redoubt -- --abnahme
build/Redoubt.app/Contents/MacOS/Redoubt --resolution 1024x640 -- --abnahme
```

Der Export enthält die Lizenzansicht für Redoubt, Godot, .NET und deren Drittkomponenten. Die .NET-Hinweise in `Game/DotnetNotices.txt` stammen aus LICENSE.TXT und THIRD-PARTY-NOTICES.TXT des verwendeten Microsoft.NETCore.App.Runtime-Pakets. Bei einem Laufzeitwechsel sind die Hinweise abzugleichen.

## Partien im Export

Die automatische Eingabe wählt Ort, Seite und Profil über die Oberfläche. Sie prüft den geladenen Spielzustand und bestätigt die Einweisung. Sie verteilt die drei Trupps abwechselnd auf A und B und schickt erholte Trupps zu der Zone mit weniger Aufträgen. Der Test beschleunigt die Spieluhr durch Aufrufe derselben Zeitschritte wie im interaktiven Betrieb.

Alle zwölf Abläufe bestanden bei 1280 × 800 und 1024 × 640 mit denselben Endständen. Die erste Zahl steht für die gewählte Seite. In jeder Partie wurden Bewegung, Pause, Fortsetzen, Auswertung, Neustart und Rückkehr zur Auswahl geprüft.

| Ort | Spielerseite | Geladenes Profil | Punkte | Ergebnis |
| --- | --- | --- | ---: | --- |
| Beaumont-Hamel | Alliierte | Leicht | 44 zu 31 | Sieg |
| Beaumont-Hamel | Alliierte | Normal | 37 zu 45 | Niederlage |
| Beaumont-Hamel | Alliierte | Schwer | 19 zu 54 | Niederlage |
| Beaumont-Hamel | Deutsches Reich | Leicht | 21 zu 21 | Unentschieden |
| Beaumont-Hamel | Deutsches Reich | Normal | 40 zu 33 | Sieg |
| Beaumont-Hamel | Deutsches Reich | Schwer | 22 zu 54 | Niederlage |
| Pozières | Alliierte | Leicht | 10 zu 23 | Niederlage |
| Pozières | Alliierte | Normal | 23 zu 37 | Niederlage |
| Pozières | Alliierte | Schwer | 19 zu 40 | Niederlage |
| Pozières | Deutsches Reich | Leicht | 10 zu 35 | Niederlage |
| Pozières | Deutsches Reich | Normal | 41 zu 44 | Niederlage |
| Pozières | Deutsches Reich | Schwer | 26 zu 57 | Niederlage |

Die feste Eingabefolge verlor in Pozières auf beiden Seiten auch auf Leicht. Die Spielbalance für menschliche Spieler bleibt offen. Beim Durchlauf auf Schwer setzte die KI nun freie Trupps zur Ablösung ein. Ein Regressionstest prüft den Zeitpunkt der Ablösung.

## KI-Vergleich

Im separaten Testfeld waren die mittleren Punktedifferenzen gegen den Gegner mit der kürzesten Zielentfernung bei 20 Partien pro Profil −5,55 auf Leicht, +6,25 auf Normal und +10,10 auf Schwer. Der Test meldete keine ungültigen Befehle und keine Stillstände. Auf den beiden Somme-Karten prüft ein zusätzlicher Lauf alle Startplätze und Ziele sowie wiederholte Wechsel zwischen Zonen. Alle zwölf Kombinationen durchliefen diesen Test ohne erkannte Schleifen.
