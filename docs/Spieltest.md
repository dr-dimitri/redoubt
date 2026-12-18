# Grabenherrschaft am Mac testen

Dieser freiwillige Durchlauf ergänzt die [automatisierte Abnahme](Abnahme.md).
Jede Person spielt einmal auf jeder Startseite beider Orte. Die zweite
Person beginnt unten und arbeitet sich nach oben. Bei weiteren Durchläufen
die Stufen tauschen, damit Übung und Startseite unterscheidbar bleiben.

| Ort | Eigene Seite | Gegner | Vorgabe Person 1 | Vorgabe Person 2 |
| --- | --- | --- | --- | --- |
| Beaumont-Hamel | Alliierte | Leicht | 1 | 4 |
| Pozières | Deutsches Reich | Normal | 2 | 3 |
| Beaumont-Hamel | Deutsches Reich | Schwer | 3 | 2 |
| Pozières | Alliierte | Normal | 4 | 1 |

## Erster Einstieg ohne Einweisung

Vor weiteren Aufgaben das Hauptmenü zeigen und nur das Ziel nennen.
Die Person soll die Steuerung lernen und den ersten Auftrag bestätigen
lassen. Zeit vom sichtbaren Hauptmenü bis zur Bestätigung messen. Jeden
Wechsel in eine unpassende Spielweise oder Aufgabe zählen. Bei einem
Abbruch die letzte sichtbare Rückmeldung und die bis dahin vergangene
Zeit festhalten. Jede Person hat nur einen Erstversuch.

| Versuch | Bildgröße | Eingabegerät | Zeit bis zur Bestätigung | Falsche Menüwechsel | Erste Schwierigkeit |
| --- | --- | --- | --- | --- | --- |
| | | | | | |

Die Ausgabe `EINSTIEG` aus `--bedienung` misst den programmierten Weg
einschließlich Ladezeit. Sie sagt nichts darüber aus, wie lange eine
Person zum Finden und Verstehen der Bedienelemente braucht.

## Protokoll starten

Nach dem [macOS-Export](../README.md#eigene-app-exportieren) im Projektordner ausführen.
Pro Person einen eigenen Ordner ohne Klarnamen wählen.

```sh
ziel="$HOME/Library/Containers/org.redoubt.game/Data/Pruefungen/P01"
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --spieltest="$ziel"
python3 docs/spieltest.py "$ziel" > build/P01.csv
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
Die Schalter `--abnahme` und `--bedienung` markieren automatisierte Läufe.
Nur `python3 docs/spieltest.py --abnahme "$ziel"` wertet diese separat aus.

## Aufgaben und Beobachtungen

Erst die Aufgabe nennen, dann ohne Hinweise beobachten. Benötigte Hilfe
und den ersten Fehlversuch festhalten. F1 bleibt verfügbar.

1. Einen Graben einnehmen und nach Verlust zurückholen. Welche Meldung
   wurde bemerkt? Welcher Buchstabe, welcher Besitzer und welche Restzeit
   wurden genannt? Wahrgenommene Wechsel mit `Captures` abgleichen.
2. Einem Trupp über F2 eine eigene Stufe geben, andere hinzuwählen und
   oben bei **Eigene Stufe** ablesen, wie viele Trupps eine eigene Einstellung
   haben. Mit F2 und 0 die Vorgabe übernehmen.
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

## Vergleich mit und ohne Zugführung für #41

Die Entlastung wird mit Personen geprüft. Für jedes Paar bleiben Karte,
Seite, Startwert, Gegnerprofil, F2-Vorgabe, Ausbildung und Aufgabe gleich.
Abwechselnd zuerst mit oder ohne Zugführung spielen. In beiden Durchläufen
bleiben die vorhandenen Auswahlgruppen und Sammelbefehle erlaubt.

1. Dieselben Trupps einschließlich eines Offiziers und eines Sanitäters
   ausbilden. In einem Durchlauf einen Zug bilden, im anderen die Trupps
   frei lassen. Graben B einnehmen, 30 Sekunden halten und danach eine
   zweite vorab festgelegte Position erreichen.
2. Falls der Offizier fällt, auf die Reaktion, die Verständlichkeit der
   Meldung und eine mögliche Ersatzbestellung achten. Den Fall im Protokoll
   markieren. Die Person selbst entscheiden lassen, wie sie weiterspielt.
3. Je Versuch die erfolgreich abgeschlossenen Teilaufgaben, die Zeit bis
   zum Abschluss und die Verluste erfassen. Unter `Inputs` direkte
   Befehle an einzelne Mitglieder zählen. Aufträge an den führenden
   Offizier als Zugbefehle erfassen. Gruppenbefehle, Ausbildung, Verwaltung,
   Fehlversuche und gesamte Eingriffszahl jeweils getrennt ausweisen.

Für einen ergänzenden Vergleich im Übungsheft **Infanteriemassenangriff**
auf Serre wählen. Beide Aufstellungen sind schon fertig. Im Heft
legt die Schaltfläche beim Auftrag die Reihenfolge fest. Nach der
Auswertung sofort **Ohne Züge** beziehungsweise **Mit Zügen** wählen.
So bleiben Startwert, Gegnerprofil, Seite und F2-Vorgabe gleich. Auch
die Aufstellung der Offiziere bleibt erhalten. Der zweite Zielbereich
ist C. Erst ein neuer Eintritt nach dem Halten von B zählt.

Beide Ergebnisse einschließlich Führungsverlusten, Zeit, Autonomiestufe
und Zahl der Eingriffe ins Versuchsprotokoll übernehmen. Die Anzeige im
Heft vergleicht ein Paar. Die Gesamtauswertung verwendet die Summen
aller vergleichbaren Paare. Der Spieltest auf den beiden Gefechtskarten
mit eigener Ausbildung bleibt gesondert. Die Messung im Heft schreibt
keine regulären Gefechtsprotokolle.

Bei vergleichbarer Aufgabenerfüllung gilt als Prüfziel eine Verringerung
der Einzelbefehle um mindestens 40 Prozent. Dazu die Differenz der Summen
durch die Summe ohne Zugführung teilen. Bei null Einzelbefehlen in der
Vergleichsgruppe ist keine Prozentangabe möglich. Unterschiede bei Erfolg,
Zeit und Gesamtzahl der Eingriffe mit angeben. Automatische Testläufe und
von Menschen gespielte Partien bleiben getrennt.
