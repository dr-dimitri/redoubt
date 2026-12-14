# Redoubt

**Drei Trupps, zwei Kontrollzonen, 90 Sekunden.** In Redoubt spielst du auf
dem Mac gegen den Computer. An der Somme im Jahr 1916 führst du die
Alliierten oder das Deutsche Reich. Wer bei Ablauf der Zeit mehr Punkte
hat, gewinnt. Bei Gleichstand endet die Partie unentschieden.

[Installation](#installation-auf-dem-mac) · [Erste Partie](#deine-erste-partie) · [Punkte und Ausdauer](#punkte-und-ausdauer) · [Steuerung](#steuerung)

![Beaumont-Hamel mit einem ausgewählten Trupp auf dem Weg zu A zwischen zwei Grabenlinien](docs/screenshots/beaumont-hamel.png)

*Beaumont-Hamel. Der weiße Kreis markiert deinen ausgewählten Trupp.
Die gestrichelte Linie führt zu seinem Ziel A. Oben siehst du den
Punktestand und die verbleibende Zeit.*

## Installation auf dem Mac

Redoubt ist ein spielbarer Prototyp für **macOS**. Wenn du bereits
`Redoubt.app` hast, öffne sie per Doppelklick. Auf GitHub steht der
Quellcode bereit. So startest du das Spiel daraus zum ersten Mal.

1. Installiere das [.NET 10 SDK für macOS](https://dotnet.microsoft.com/de-de/download/dotnet/10.0).
   Wähle **Arm64** für einen Mac mit Apple-Chip oder **x64** für einen Intel-Mac.
   Getestet wurde das Spiel auf Apple Silicon.
2. Lade [Godot 4.8 aus dem Archiv](https://godotengine.org/download/archive/) in
   der **.NET-Ausgabe für macOS** herunter. Entpacke die App und verschiebe
   sie in den Ordner **Programme**.
3. [Lade Redoubt als ZIP herunter](https://github.com/dr-dimitri/redoubt/archive/refs/heads/main.zip)
   und entpacke es. Behalte den gesamten Ordner `redoubt-main` zusammen.
4. Öffne **Terminal** und tippe `cd ` mit einem Leerzeichen am Ende.
   Ziehe den entpackten Ordner aus dem Finder ins Terminal und drücke die
   Eingabetaste. Führe dann diesen Befehl aus.

   ```sh
   dotnet build Game/Redoubt.csproj
   ```

5. Öffne Godot und wähle **Importieren**. Wähle im entpackten Ordner
   die Datei `Game/project.godot` und öffne das Projekt. Warte, bis Godot
   den Import abgeschlossen hat. Klicke oben rechts auf **▶** oder drücke
   **F5**, um das Spiel zu starten.

Für spätere Partien öffnest du das Projekt wieder in Godot und drückst
**F5**. Falls der Mac die Funktionstasten für die Bildschirmhelligkeit
oder andere Systemfunktionen nutzt, drücke **fn + F5**.

<details>
<summary>Optional eine eigene Redoubt.app erstellen</summary>

Öffne in Godot **Editor → Exportvorlagen verwalten** und installiere die
passenden Exportvorlagen für Godot 4.8 .NET. Erstelle im Ordner
`redoubt-main` neben `Game` einen Ordner namens `build`. Wähle unter
**Projekt → Exportieren** das Profil **macOS** und dann **Projekt exportieren**.
Speichere die App als `build/Redoubt.app`. Anschließend kannst du sie
direkt im Finder starten.

</details>

## Deine erste Partie

![Startmenü mit den Schauplätzen Beaumont-Hamel und Pozières sowie der Auswahl von Seite und Schwierigkeit](docs/screenshots/menue.png)

1. Wähle links **Beaumont-Hamel** und rechts eine Seite. Für die erste
   Runde empfiehlt sich **Leicht**. Klicke auf **Partie starten**.
   Lies die Einweisung in Ruhe. Erst mit **Losspielen** läuft die Uhr.
2. Klicke auf einen deiner hellblau umrandeten Trupps. Klicke dann mit
   der rechten Maustaste genau in den Kreis **A**. Auf dem Trackpad
   geht das auch mit **Ctrl + Klick**. Unten erscheint „Ziel bestätigt“.
3. Wähle den zweiten Trupp und schicke ihn zu **B**. Halte den dritten
   als Reserve bereit. Ein einziger Trupp pro Zone reicht zum Punkten.
4. Achte auf die Ausdauerbalken. Kehrt ein erschöpfter Trupp zum Start
   zurück, kannst du deine Reserve zur freien Zone schicken. Gib dem
   erholten Trupp anschließend ein neues Ziel.

## Punkte und Ausdauer

Jede Sekunde zählt, wer direkt auf dem markierten Feld steht.

| Besetzung einer Zone | Punkte pro Sekunde |
| --- | --- |
| Nur deine Trupps | 1 für dich |
| Nur gegnerische Trupps | 1 für den Gegner |
| Beide Seiten („geteilt“) oder niemand | 0 für beide |

Hältst du A und B gleichzeitig allein, bekommst du **zwei Punkte pro
Sekunde**. Mehrere Trupps auf demselben Feld bringen keine zusätzlichen
Punkte. Sobald dein letzter Trupp eine Zone verlässt, punktest du dort
nicht mehr.

![Pozières mit den Markierungen A geteilt und B geteilt zwischen den Häusern](docs/screenshots/pozieres.png)

*Pozières. Beide Zonen sind geteilt. Der Spielstand bleibt bei 1 zu 0,
solange beide Seiten auf beiden Feldern stehen.*

In einer geteilten Zone verlieren alle beteiligten Trupps Ausdauer.
Ist der Balken leer, kehrt der Trupp automatisch an seinen Startplatz
zurück. Dort erholt er sich **zwei Sekunden** lang. Sobald „Erholung“
verschwindet, kannst du ihn wieder auswählen und losschicken.

## Steuerung

| Aktion | Maus, Trackpad oder Tastatur |
| --- | --- |
| Trupp auswählen | Linksklick auf den Trupp |
| Trupp zur Auswahl hinzufügen oder daraus entfernen | Umschalt + Linksklick |
| Auswahl zum Ziel schicken | Rechtsklick oder Ctrl + Klick auf das Ziel |
| Ausgewählte Trupps anhalten | S |
| Karte verschieben | Pfeiltasten, mit gedrückter mittlerer Maustaste ziehen oder mit zwei Fingern wischen |
| Zoomen | Mausrad oder zwei Finger auf dem Trackpad zusammenziehen oder spreizen |
| Pausieren und fortsetzen | Leertaste oder Esc |
| Dieselbe Partie neu starten | R |
| Karte, Seite oder Schwierigkeit ändern | In der Pause oder nach Spielende **Zur Auswahl** anklicken |

Im Hauptmenü kannst du auch mit **Tab** zwischen den Schaltflächen wechseln
und mit der **Eingabetaste** bestätigen.

[Historischer Hintergrund und Quellen](docs/Somme-1916.md) ·
[Build und Testergebnisse](docs/Abnahme.md) · [MIT-Lizenz](LICENSE)

<details>
<summary>Technische Hinweise und Grafiktest</summary>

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

</details>
