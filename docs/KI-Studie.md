# Getrennte Zielwahl für Gegner und eigene Trupps

## Plan vor dem ersten Lauf von #84

Die Rollen erhalten je **150.000 abgeschlossene Trainingspartien** und
getrennte Gewichte, Optimierer, Zwischenstände und Ranglisten. Das
[Verfahren aus #83](KI-Training.md#durchsatz-auf-dem-m2-pro) verwendet
acht Arbeiter auf der CPU, 32 Partien pro Block, HQ zuerst, einen
durchgehenden C#-Prozess und binäre Übergabe. Am Abschnittsende kann
der letzte Block kürzer sein. Jede Begegnung läuft auf beiden Seiten.
Eine Zeitüberschreitung verwirft im Training das ganze Paar. Übungen,
Validierung, Regression und Abschlusstest zählen separat.

| Phase | Gegner | Stufe 4 | Auswahl und Vergleich |
| --- | ---: | ---: | --- |
| Vorversuche | 5.000 | 5.000 | Zehn Ansätze zu je 500 Partien mit identischen Paarungen |
| Grundlagen | 25.000 | 25.000 | Fünf Abschnitte zu 5.000, Start beim besten Vorversuch |
| Spezialisierung | 50.000 | 50.000 | Fünf Abschnitte zu 10.000, höheres Gewicht für schwache Teilgruppen |
| Selbstspiel | 50.000 | 50.000 | Fünf Abschnitte zu 10.000 mit klassischer KI, Selbstspiel, Archiv und Validierungssieger |
| Feinabstimmung | 20.000 | 20.000 | Vier Abschnitte zu 5.000 ab dem besten Hauptlauf mit kleinerer Lernrate |

### Abgrenzung

- Die Vorversuche beginnen bei 100000, die Hauptläufe bei 200000.
  Jeweils gelten die Reste 0–15 bei Division durch 20. Pro Runde alle
  zwölf Kombinationen aus Ort, Modus und Profil durchlaufen und die
  Eröffnungen in der Folgerunde umkehren. Die Arbeit an einer Schwäche
  verdoppelt das Lerngewicht der betroffenen Seite in einer Kombination.
  Die Zahl der gespielten Seitenpaare bleibt dabei unverändert.
- Validierung ab 800016 mit Rest 16 oder 17. Vier Werte pro Kombination
  in den Vorversuchen, zehn für die Auswahl im Hauptlauf. Ausgewertet
  wird dieselbe Rolle gegen die klassische Gegenseite. Der Gegner wird
  nach Siegquote unter Abzug von Teilgruppenverlusten bewertet. Stufe 4
  berücksichtigt außerdem vermeidbare Wechsel, Leerlauf, Ankünfte und
  gelöste Aufgaben. Nur Validierungsdaten bestimmen Schwächen,
  Zwischenstand und endgültige Auswahl. Bei Gleichstand zählt der
  frühere Stand.
- Neuer Abschlusstest mit genau 100 Werten von **900018, 900019 bis
  900998, 900999** (Rest 18 oder 19) je Kombination und Rolle. Erst nach
  Fixierung beider Modellkennungen und Prüfsummen starten. Bei Ausfall
  keine Ersetzung zulassen. Je Rolle 2.400 Partien pro Vergleichsreihe.
  Die Gegenseite bleibt für klassische Referenz, Block 3.125 aus #30 und
  Kandidat gleich. Ein weiteres Paar von Reihen vergleicht klassische
  Planung und Kandidat gegen Block 3.125. Die Stufe 4 verwendet immer
  dieselbe Spielereröffnung. Für Differenzen 10.000 gepaarte
  Bootstrap-Stichproben über Startwerte mit Zufallsstart 426, wobei
  Seiten und zugehörige Partien zusammenbleiben.
- Übungsversion 2 ist allein für die Simulation vorgesehen. Bei
  `umweg`, `wettlauf` und dem freien `infanteriemassenangriff` gehören
  11000–11023 zum Lernen, 11024–11027 zur Validierung und 11028–11031
  ausschließlich zum Abschlusstest. Beide Seiten, in Serre Normal und
  in Longueval ohne Gegner. Die alten Varianten, insbesondere 10036,
  und bekannte Partien aus #30 dienen nur zur Regression. Spielerbefehle,
  menschliche Versuche, Lösungshinweise und Schutzfälle bleiben außen vor.

### Vergleich der Lernziele

Das Netz mit 16 Neuronen wird mit dem bisherigen Schema und mit drei
zusätzlichen Merkmalen geprüft. Ein dritter Lauf verwendet die neuen
Merkmale mit 64 und 32 Neuronen in zwei verdeckten Schichten. Weitere
sieben Läufe ergänzen jeweils nur eine Änderung gegenüber dem kleinen
Netz mit neuen Merkmalen. Vier geben einzeln Rückmeldung zu Ankunft,
längerem Leerlauf, vermeidbarem Wechsel und erfolglosem Festhalten.
Drei ergänzen einzeln die Übungen aus #60, #59 und #58. Alle Ansätze
enthalten gleich viele vollständige Partien. Auch bei Zusatzübungen
stammen alle Eingaben aus der eigenen Sicht. Sieg und Spielziel bleiben
die wichtigste Rückmeldung. Für den Gegner steht der Sieg im Vordergrund,
auf Stufe 4 zusätzlich die Verlässlichkeit des Auftrags. Zur Kontrolle
werden Abwarten und alle tatsächlichen Wechsel mit ausgewiesen.

### Zählweise und Freigabe

Ein Wechsel zählt als **vermeidbar**, wenn die Wahl eine andere Zone
beauftragt, obwohl die bisherige noch erreichbar und noch nicht erreicht
ist. Ausgenommen sind drei aufeinanderfolgende Bewertungen ohne
Fortschritt, das Reagieren auf eine gegnerische Übernahme eines eigenen
Abschnitts und der Wechsel von einem verspäteten zu einem rechtzeitig
erreichbaren Ziel. Diese Ausnahmen werden gesondert gezählt. Abwarten
lässt einen Auftrag bestehen. Es zählt als Festhalten, wenn der Trupp
nach drei erfolglosen Bewertungen weiter ohne Fortschritt am Ziel
festhält. Ab dem 21. zusammenhängenden freien Schritt ohne Aufgabe und
Ziel zählt der Leerlauf als länger. Für die Freigabe gilt der gesamte
Leerlauf ab dem ersten Schritt. Ankünfte zählen wie in #30 einmal pro
Trupp und Partie. Die Wechselrate bezieht sich auf 1.000 freie
Truppschritte. Der Wettlauf 10036 auf beiden Seiten prüft gesondert,
ob sinnvolle Wechsel erhalten bleiben.

Für den Gegner gelten mindestens 60 % Siege gegen klassisch mit positiver
unterer 95-%-Grenze für den Zuwachs, höchstens fünf Prozentpunkte Verlust
in jeder der 24 Teilgruppen und weiterhin unterscheidbare Profile.
Für Stufe 4 gelten mindestens 50 % weniger vermeidbare Wechsel, insgesamt
und je Karte und Seite kein zusätzlicher Leerlauf, höchstens 5 % weniger
Ankünfte und höchstens zwei Prozentpunkte weniger Siege. Für die Übungen
gelten pro Seite mindestens ebenso viele Lösungen und höchstens 5 % mehr
Zeit in gemeinsam gelösten Fällen. Schutz der Sicht und der Spielerbefehle,
zulässige Wahl, Ausschalter, Gerätewechsel und Rückkehr zur klassischen
Planung sind verpflichtend. Nur ein für seine Rolle bestandener Stand
darf ausgeliefert werden.

## Reproduktion auf macOS

Die [lokale Einrichtung](KI-Training.md#einrichtung-auf-macos) stellt
Python und die Release-Ausgabe bereit. Für den Vergleich mit #30 muss
dessen lokaler Lauf unter `build/langlauf` vorliegen. Die Prüfung erwartet
für die Gewichte von Block 3.125 die SHA-256
`a06acd6a04fe6bc5019b8e7ea09f1845be330a43b691f36ee35f03fa94917bfd`.
Für eine neue Serie leere Zielverzeichnisse verwenden. Die Freigabe und
der Standardexport bleiben vom Training getrennt.

```sh
offline_redoubt() {
  sandbox-exec -p '(version 1)(allow default)(deny network*)' "$@"
}
offline_redoubt dotnet build -c Release Checks -m:1 -p:UseSharedCompilation=false
offline_redoubt python -m unittest discover -s Training -v
offline_redoubt caffeinate -i python -u Training/study.py build/studie --pilots-only
offline_redoubt caffeinate -i python -u Training/study.py build/studie
offline_redoubt caffeinate -i python -u Training/validation.py build/studie build/vergleich
offline_redoubt python Training/exam.py build/studie build/langlauf build/pruefung --freeze-only
offline_redoubt caffeinate -i python -u Training/exam.py build/studie build/langlauf build/pruefung
```

[study.py](../Training/study.py) führt auch ohne den optionalen ersten
Aufruf sämtliche Vorversuche aus. Die Auswahl der Vorversuche steht in
`pilots.json`, die nach jedem Abschnitt aktualisierte Rangliste in
`selection.json`. Pro Rolle gilt `complete.json` erst nach 150.000 Partien.
Zum Fortsetzen denselben Aufruf mit unverändertem Programmstand
wiederholen. Vollständige Blöcke bleiben erhalten. Nur die Arbeit in
`.partial` wird wiederholt. Jeder Abschnitt hält in `config.json` auch
die Prüfsumme seines Ausgangszustands, die Gegnerkennungen und die
doppelt gewichteten Teilgruppen fest.

[validation.py](../Training/validation.py) benötigt nur den fertig
trainierten Gegner. Der [zusätzliche Vergleich](#ergänzung-vor-dem-abschlusstest--15-dezember-2026)
steht im Schwesterverzeichnis `vergleich` der Serie. Er speichert die
Kennung des Netzes vor der Suche nach Schwächen, dann die Gruppen vor
der Gegenprobe und zuletzt die Auswahl in `selection.json`. Die
kombinierte Variante spielt alle Partien selbst. Jede einzelne muss
denselben Verlauf und dasselbe Ergebnis wie der für sie ausgewählte
Vergleichslauf liefern.

[exam.py](../Training/exam.py) kontrolliert die Seitenpaare, Datenmengen,
Modelle, Blockzahlen und Optimiererstände. Erst `frozen.json` legt die
beiden Kandidaten und die Referenz samt Prüfsummen fest. Die Option
`--freeze-only` hält an dieser Stelle an. Der nächste Aufruf kontrolliert
die Festlegung erneut. Die Entscheidung bleibt bei einem Neustart
unverändert. `models` enthält die zwei Prüfexporte mit `Release: false`.
Das unveränderte Netz erhält im Manifest die Prüfsumme der Gewichte und
die Liste `ClassicalGroups`. Beim Gegner umfasst sie nur die vorab
ausgewählten Gruppen, bei Stufe 4 bleibt sie leer. Die Liste verwendet
die Kartenindizes 0 für Beaumont-Hamel und 1 für Pozières, Modus, Profil
und Seite. Der Spielstand und der Startwert gehen nicht in die Wahl der
Gruppe ein. Die Prüfsumme des gesamten Manifests steht in `frozen.json`.
Zu jeder Rolle entstehen eine CSV mit Teilgruppen und ein JSON-Bericht
mit den Ergebnissen der Übungen. `opponent-pure.csv` weist die Ergebnisse
des reinen Netzes gesondert aus. Die komprimierten
Einzelprotokolle der Abschlussprüfung stehen im jeweiligen Block unter
`part-0`. Die Serien verwenden die bisherige [Paarbildung](KI-Training.md#eine-serie-planen-und-fortsetzen).
Die Reihenfolge der Startwerte kann sich zwischen den Kombinationen
unterscheiden. Der Vergleich ordnet sie vor der Stichprobenziehung neu.

### Eingaben und Lernschritt

Die Eingabe in Version 2 erweitert die unveränderten 24 Spalten von
[Schema 1](KI-Training.md#eingabeschema-1) um drei Werte. Die
Beobachtung gilt je Sichtseite und freiem Trupp in aufeinanderfolgenden
Planungen. Ein Wechsel der Zone, eine Lücke oder ein Wechsel des
Bewerters beginnt eine neue Beobachtung. Eine verworfene Planung
aktualisiert den Verlauf nicht.

| Spalte | Messung aus der eigenen Ansicht |
| --- | --- |
| 24 · `order_age` | Schritte seit der ersten Wahl der aktuellen Zone geteilt durch 120, höchstens 1 |
| 25 · `progress` | Größter bisheriger Rückgang des Manhattan-Abstands zur Zonenmitte relativ zum Anfangsabstand. In der Zone gilt der Abstand null. |
| 26 · `stalled` | Zahl der aufeinanderfolgenden Bewertungen ohne neuen Mindestabstand geteilt durch drei, höchstens 1. In der Zone gilt null. |

Der Abstand ist ein Näherungswert. Bei einem notwendigen Umweg kann
die Strecke zur Zonenmitte zunächst zunehmen. Die tatsächliche
Wegzeit der angebotenen Ziele bleibt als eigenes Merkmal erhalten.
Die archivierte Referenz liest weiterhin die ersten 24 Spalten.
Die Binärdatei verwendet pro Option so viele Werte, wie im Schema des
lernenden Modells stehen. Beide Netzgrößen verwenden Tanh und dieselben
beiden Ausgänge. Die breitere Variante hat 64 und 32 verdeckte Neuronen.

Die Rückmeldung für eine reguläre Partie bleibt +1, 0 oder −1 nach
Ausgang. Die Zusatzwerte werden nach der Partie berechnet. Ankünfte
werden durch 20 geteilt, längerer Leerlauf durch alle freien Schritte,
vermeidbare Wechsel durch die Zahl der Entscheidungen und dann mit 50
multipliziert, erfolgloses Festhalten durch die Zahl der Entscheidungen.
Alle Beträge sind auf eins begrenzt. Ankünfte zählen positiv, die
übrigen drei negativ. Der einzelne Zusatz zählt beim Gegner mit 0,1,
bei Stufe 4 mit 0,2. Nach den Vorversuchen zählt auf Stufe 4 außerdem
die Summe der vier normierten Werte mit Faktor 0,025. Übungsrückmeldungen
verwenden wie bisher Ausgang, Besitz oder Ankunftszeit. Die
Trainingsvarianten mit einer Zusatzübung spielen pro Block ein
zusätzliches Seitenpaar. Der Versuch mit dem Gegnernetz erprobt damit
auch, wie sich Beispiele aus freien Aufträgen übertragen.

Die Gegenseite führt wie in #30 die reguläre Computerplanung aus. Im
Selbstspiel bekommt sie eine für den Block eingefrorene Kopie der
Gewichte. Auch bei Stufe 4 verbleibt die Spielereröffnung auf der
untersuchten Seite. Nur deren Entscheidungen liefern Gradienten.
Neben der klassischen Planung und der Kopie kommen der beste bisher
validierte Stand und ein Archivstand hinzu. Ab dem vierten Abschnitt
liegt der Archivstand drei Abschnitte hinter dem letzten Stand. In der
Selbstspielphase werden die drei Modellgegner jeweils doppelt so oft
eingeplant wie der klassische Gegner. Die Lernraten betragen 0,006 bis
einschließlich Spezialisierung, 0,003 im Selbstspiel und 0,001 in der
Feinabstimmung.

### Rangfolge auf der Validierung

Ausgangspunkt ist die Änderung der Siegquote in Prozentpunkten
gegenüber der klassischen Referenz. Für Stufe 4 kommen zehn Punkte
pro vermiedenem unnötigem Wechsel je 1.000 freie Schritte, drei pro
eingespartem Prozentpunkt Leerlauf und zwei pro zusätzlicher Ankunft
je Partie hinzu. Diese Rechnung gilt insgesamt und in den 24
Teilgruppen. Die größten negativen Abweichungen bestimmen bis zu sechs
Schwerpunkte für den nächsten gewichteten Abschnitt. Vom Gesamtwert
wird der über alle 24 Gruppen gemittelte Verlust jenseits von fünf
Punkten abgezogen. Auf Stufe 4 zählt außerdem die Differenz der Zahl
gelöster Validierungsübungen. Die geringe Zahl der Startwerte erlaubt
nur eine Vorauswahl. Für die Freigabe zählen die unabhängigen
Grenzen je Messgröße.

## Zwei getrennte Sitzungen im Spiel

Bei aktivierter gelernter KI wählt die Sitzung anhand der Rolle des
Auftrags. Das Feld `Configuration.design.Role` im Manifest muss zum
eingebetteten Ressourcennamen passen. Bei Ausfall der GPU übernimmt
die CPU dieser Rolle. Eine fehlende oder ungültige CPU-Antwort führt
für diese Rolle zur klassischen Referenz. Eine zweite funktionierende
Sitzung läuft weiter. Der gemeinsame Ausschalter trennt beide Sitzungen.
Bei ausgeschaltetem Start öffnet das Spiel keine Modellressource.

Die folgende lokale Prüfung verwendet denselben eingefrorenen Stand wie
die Abschlussprüfung. Beide Pfade gehen nur in den gesonderten
Testexport ein. Für einen Test mit nur einer Rolle die jeweils andere
Variable weglassen und ein eigenes Ausgabeverzeichnis wählen.

```sh
gegner="$PWD/build/pruefung/models/opponent"
eigene="$PWD/build/pruefung/models/delegated"
dotnet build -c Release InferenceChecks
for modell in "$gegner" "$eigene"; do
  offline_redoubt dotnet InferenceChecks/bin/Release/net10.0/InferenceChecks.dll "$modell" --metal
done
mkdir -p build/rollen-test
RedoubtOpponent="$gegner" RedoubtDelegated="$eigene" godot --headless --path Game \
  --export-release macOS ../build/rollen-test/Redoubt.app
codesign --verify --deep --strict build/rollen-test/Redoubt.app
offline_redoubt build/rollen-test/Redoubt.app/Contents/MacOS/Redoubt -- --ki-test --modell
```

Der [gemeinsame Exporttest](KI-Training.md#modell-im-spiel-prüfen)
ohne zusätzliche Variablen prüft den Betrieb ohne eingebettetes Modell.
Für den älteren gemeinsamen Prüfkandidaten gibt es weiterhin
`RedoubtModel`. Die Regelprüfungen verwenden jeweils die
`weights.json` des im Manifest angegebenen Blocks. Für die vollständigen
Reihen jeweils mit klassischer Planung und danach mit den beiden
Prüfkandidaten wiederholen. Liga und Spiegel verwenden beim Gegner
die im Manifest festgelegten Ausnahmen. In den Übungen, Eingriffs- und
Autonomiereihen dient auch das Gegnernetz zum Vergleich bei freien
Aufträgen. Im Spiel bleibt es auf die Gegnerrolle beschränkt.

```sh
pruefe_rolle_redoubt() {
  local checks=Checks/bin/Release/net10.0/Checks.dll
  offline_redoubt dotnet "$checks" --spiele "$@"
  offline_redoubt dotnet "$checks" --wechsel 12 "$@"
  offline_redoubt dotnet "$checks" --autonomie 20 "$@"
  offline_redoubt dotnet "$checks" --spiegel 50 "$@"
  offline_redoubt dotnet "$checks" --eingriffe 10 "$@"
  offline_redoubt dotnet "$checks" --liga 25 "$@"
}
pruefe_rolle_redoubt
for rolle in opponent delegated; do
  modell="build/pruefung/models/$rolle"
  gewichte=$(python -c 'from pathlib import Path
import json, sys
root = Path("build/studie") / sys.argv[1]
row = json.loads((root / "complete.json").read_text())
print(root / row["Path"] / row["Checkpoint"] / "weights.json")' "$rolle")
  pruefe_rolle_redoubt --modell "$gewichte" --manifest "$modell/candidate.json"
done
```

## Ergänzung vor dem Abschlusstest · 15. Dezember 2026

Nach der ersten Validierung hat der Auftraggeber für den Gegner den
Vergleich des reinen Netzes mit einem Rückfall auf die klassische Planung
in nachweislich schwachen Gruppen bestätigt. Die Modellgewichte bleiben
dabei unverändert. Die Kriterien für beide Rollen gelten unverändert.
Die Stufe 4 bleibt eine unabhängige Prüfung.

1. Für den gewählten Gegnerstand eine zusätzliche Validierungsreihe mit
   200 bislang ungenutzten Startwerten je Kombination ab 820016 bis
   821997 spielen. Der Plan verwendet die Reste 16 und 17, beide Seiten
   und dieselbe klassische Gegenseite. Nur wenn die obere Grenze des
   gepaarten 95-%-Intervalls für den Siegquotenzuwachs unter null liegt,
   gilt die Gruppe aus Ort, Modus, Profil und Seite als schwach.
2. Die Gruppen vor der Gegenprobe festhalten. Auf 100 weiteren
   Validierungswerten je Kombination von 840016 bis 840997 klassisch,
   reines Netz und Variante mit Rückfall vergleichen. Dieselbe Wertung
   wie bei der Gegnerauswahl verwenden. Bei Gleichstand bleibt das reine
   Netz. Das Verfahren verwendet weder den Startwert noch den Spielverlauf
   zur Entscheidung über den Rückfall.
3. Das Ergebnis mit Gruppenliste, Prüfsummen und Modellkennungen vor dem
   ersten Abschlusstest speichern. Das reine Netz separat ausweisen.
   Die unabhängigen Werte ab 900018 dürfen die Auswahl nicht mehr ändern.

Die zusätzlichen Reihen zählen als Validierung. Die beiden neuen
Validierungsreihen und die Abschlussprüfung verwenden einheitlich eine
Obergrenze von 14.400 Schritten je Partie. Das lässt nach den beobachteten
Zeitüberschreitungen im Training mehr Zeit für lange HQ-Partien.
Im Training bleiben es 7.200 Schritte. Keine Prüfpartie darf ersetzt werden.

### Festgelegte Gegnerwahl nach der Gegenprobe

Für den Abschlusstest gilt **das Netz mit klassischer Planung in drei
Gruppen**. Die Auswahl steht vor dem ersten Zugriff auf die Testpartien
fest. Die erste Reihe umfasste 9.600 Partien. Die folgenden Grenzen
beziehen sich auf die Differenz der Siegquoten von Netz und klassischer
Planung in Prozentpunkten. Die letzten Spalten zeigen die Siege in der
unabhängigen Gegenprobe je 100 Partien.

| Gruppe in Pozières auf Blau | Differenz | 95-%-Intervall | Klassisch | Netz | Kombiniert |
| --- | ---: | ---: | ---: | ---: | ---: |
| HQ, Normal | −15,5 | −23,5 bis −8,0 | 37 | 23 | 37 |
| Graben, Normal | −9,0 | −17,5 bis −0,5 | 77 | 62 | 77 |
| Graben, Schwer | −14,5 | −20,5 bis −8,5 | 92 | 90 | 92 |

Die [24 Teilgruppen](KI-84-Gegenprobe.csv) zeigen auch die beiden
negativen Schätzungen mit Intervallen über null hinaus. Dort bleibt
das Netz zuständig. In der Gegenprobe über 7.200 Partien gewann das Netz
1.388 von 2.400 Partien (57,83 %), die kombinierte Variante 1.419
(59,125 %). Die Wertung betrug 7,042 und 9,125. Die klassische Referenz
gewann 1.200 Partien. Alle 2.400 Verläufe der kombinierten Variante
stimmten mit der jeweils festgelegten Planung überein.

| Festlegung | Kennung oder SHA-256 |
| --- | --- |
| Gegner, `selfplay-3`, Block 313 | `f9580b28ea083b2dbbeb292e543592723df7e934f0c8e6fb1ab0dcfed6206fb7` |
| Gewichte | `5e004c565490b8fea914b3528cbeef96f7fed86bc6e4006af8afcdb23bd5e4cc` |
| ONNX | `8910cd018a4436af3692b93f965d219c009f184f066b3acb3e1929ca854abe63` |
| Gruppen vor der Gegenprobe | `614537246dec4251f253bfd57295f1336b1fc2ced695028c3b3b116cf1b97b35` |
| Auswahl nach der Gegenprobe | `5cc0358b32e5d61911fe28caad1c1522325484efa0462b2569d55fb151929984` |

### Festlegung beider Rollen vor den Testpartien

Nach 300.000 Trainingspartien und vor der Abschlussprüfung stehen beide
Kandidaten in der [Festlegung](KI-84-Pruefstand.json) mit SHA-256
`9b7895db56b53c70302514509549f0427e8cb73c90d3715348973a18ddd6bad7`.
Die [Validierung](KI-84-Validierung.csv) enthält jede Zwischenwertung.
Beide Netze verwenden Schema 2 mit 27 Eingaben und 16 verdeckten Neuronen.
Der Gegner verwendet die drei oben festgelegten Ausnahmen. Für Stufe 4
ist der zweite Abschnitt der Feinabstimmung ausgewählt. Block 3.125
aus #30 bleibt die Referenz mit Schema 1.

| Festlegung | Kennung oder SHA-256 |
| --- | --- |
| Stufe 4, `fine-2`, Block 157 | `993dc782709d39747b2e354264d176f11f0bb35e69a42a107082af72f40ae764` |
| Gewichte | `483a825c090695215b7fe4e03b8e57063d629521194943d30bc20a88e67e103d` |
| ONNX | `8ffc3b5f5c879fcf424e6120c4d9d63c8ee3fcad88b63fc0f11136bc9d57acdd` |
| Prüfmanifest Gegner | `5dd6f6d252579a75cbff12a4ed8463967bfb5d8333b65866b5588620bf34a904` |
| Prüfmanifest Stufe 4 | `ab62521dd248a809e038d9188f6c9b195cef56dabda96c9555337b5556cc77f5` |

Die Simulation und das Training des gemessenen Laufs stammen aus
`8915bbe`. Die Festlegung und der Prüfcode entsprechen `033b095`.
Die Prüfsummen der beiden verwendeten DLLs und aller beteiligten
Python-Dateien stehen in der Festlegung. Ein neuer Build verwendet
ein neues Serienverzeichnis. Die gespeicherten Blöcke können nur mit
dem zugehörigen Programmstand ausgewertet werden.
