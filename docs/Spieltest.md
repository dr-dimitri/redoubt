# Grabenherrschaft am Mac testen

Ziel ist die [Abstimmung mit mehreren Personen](https://github.com/dr-dimitri/redoubt/issues/12).
Jede Person spielt einmal auf jeder Startseite beider Orte. Die zweite
Person beginnt unten und arbeitet sich nach oben. Bei weiteren Durchläufen
die Stufen tauschen, damit Übung und Startseite unterscheidbar bleiben.

| Ort | Eigene Seite | Gegner | Vorgabe Person 1 | Vorgabe Person 2 |
| --- | --- | --- | --- | --- |
| Beaumont-Hamel | Alliierte | Leicht | 1 | 4 |
| Pozières | Deutsches Reich | Normal | 2 | 3 |
| Beaumont-Hamel | Deutsches Reich | Schwer | 3 | 2 |
| Pozières | Alliierte | Normal | 4 | 1 |

## Protokoll starten

Nach dem [macOS-Export](../README.md#entwicklung) im Projektordner ausführen.
Pro Person einen eigenen Ordner ohne Klarnamen wählen.

```sh
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --spieltest="$PWD/build/P01"
python3 docs/spieltest.py build/P01 > build/P01.csv
```

Die App schreibt nur mit diesem Schalter für die Grabenherrschaft eine
lokale JSON-Datei je Partie. Das geschieht bei Spielende, Neustart oder
regulärem Verlassen. Eine bloß geöffnete Einweisung entfällt. Es werden
keine Namen, Bildschirminhalte, rohen Tastendrücke oder gegnerischen
Befehle erfasst. Es gibt keinen Upload.

Die CSV nennt Zeiten in Spielsekunden ohne Pausen. Blue steht für die
Alliierten, Gold für das Deutsche Reich. Die erste Einnahme kann die des
Gegners sein. Ohne eigene Einnahme bleibt das entsprechende Feld leer.
Ein Besitzwechsel zählt erst ab der Übernahme eines bereits gehaltenen
Grabens. Die drei Punktestände zeigen eigene und gegnerische Punkte.
Das Skript prüft sie anhand der Besitzfolge. Abbrüche und Neustarts bei
der Siegquote auslassen.

Ein Eingriff ist eine an die Simulation gerichtete Aktion einschließlich
abgelehnter Aufträge mit Rückmeldung. Jede Bestellung zählt einmal,
auch eine Sammelbestellung. 0 und J sind darin enthalten. Öffnen des
F2-Menüs zählt separat. Auswahl, Kamera und abgebrochene Vorschauen zählen
nicht. Unter `Inputs` stehen Schritt, Truppnummern, Auftrag, Ziele und
Rückmeldung. Für Sekunden die Schritte durch `TicksPerSecond` teilen.
Der Schalter `--abnahme` am Spiel markiert die automatisierten Läufe.
Nur `python3 docs/spieltest.py --abnahme build/P01` wertet diese separat aus.

## Aufgaben und Beobachtungen

Erst die Aufgabe nennen, dann ohne Hinweise beobachten. Benötigte Hilfe
und den ersten Fehlversuch festhalten. F1 bleibt verfügbar.

1. Einen Graben einnehmen und nach Verlust zurückholen. Welche Meldung
   wurde bemerkt? Welcher Buchstabe, welcher Besitzer und welche Restzeit
   wurden genannt? Wahrgenommene Wechsel mit `Captures` abgleichen.
2. Einem Trupp über F2 eine eigene Stufe geben, andere hinzuwählen und
   den abweichenden Trupp in der Liste zeigen. Die runde Zahl unterscheidet
   ihn von den eckigen Gruppennummern. Mit F2 und 0 die Vorgabe übernehmen.
3. Einen Trupp zu B schicken, einen mit S stoppen und einen mit V binden.
   Alle drei auswählen und mit J freigeben. Der erste Auftrag muss bestehen
   bleiben. Bau und Ausbildung bleiben bei jeder Stufe in der Hand der Person.

| Protokolldatei | Aufgabe | Gesehen oder übersehen | Benötigte Hilfe | Orientierung und Zeitdruck | Gewünschte Änderung |
| --- | --- | --- | --- | --- | --- |
| | | | | | |

Bei Verdacht auf einen übergangenen Befehl Spielversion, Startwert, Schritt,
Trupp, Ziel, Bestätigung und den ersten abweichenden Folgeschritt festhalten.
Die Eingabefolge mit demselben Startwert in einem gezielten Test unter
`Checks` nachstellen. Ein abgelehnter Versuch, ein abgeschlossener Auftrag
und ein gültiger Gegenbefehl sind getrennt zu untersuchen.
