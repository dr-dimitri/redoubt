# Die Zielwahl lokal trainieren

Das [Trainingswerkzeug](../Training/run.py) verwendet die reguläre C#-Simulation
ohne Godot-Fenster. Es lernt die Wahl eines erreichbaren Gebietes für einen
freien Trupp. Gegner und delegierte Trupps auf Stufe 4 nutzen dieselbe
Schnittstelle. Alle anderen Aufgaben bleiben bei den Spielregeln und dem
Spieler. [Messwerte und Grenzen](Abnahme.md) trennen den Spielbetrieb
vom Training. Das Spiel verwendet ausschließlich lokal eingebaute Gewichte.

Für die getrennten Modelle von Computergegner und freien eigenen Trupps
beschreibt die [Studie zu #84](KI-Studie.md) die Aufteilung der 300.000
Partien, Eingabeschema 2, Auswahl, Wiederanlauf und Abschlussprüfung.
Die [Abnahme](Abnahme.md#getrennte-zielwahl-nach-300000-trainingspartien--15-dezember-2026)
enthält die beiden Freigabeentscheidungen und die gemessenen Grenzen.
Die folgenden Aufrufe für einzelne Serien verwenden weiterhin Schema 1.

## Einrichtung auf macOS

Getestet mit .NET SDK 10 und Python 3.12 auf Apple Silicon. Im Projektstamm
einmalig die Release-Ausgabe und eine getrennte Python-Umgebung einrichten.
`collect` mit der klassischen KI benötigt nur Python und die Release-Ausgabe.

```sh
dotnet build -c Release Checks
python3.12 -m venv build/ki-venv
source build/ki-venv/bin/activate
python -m pip install -r Training/requirements.txt
```

Danach laufen Simulation, Optimierung und Auswertung offline. Es gibt keine
API-Schlüssel, Downloads im Trainingslauf oder fremden Modellgewichte.
Ergebnisse gehören unter `build/` und bleiben lokal. Für eine kurze Prüfung
mit zwei Blöcken und ein Selbstspiel über drei Generationen eignen sich
folgende Aufrufe.

```sh
python Training/run.py collect build/probe --games 8 --workers 4 --block 4 --checks
python Training/run.py train build/lernen --games 12 --workers 4 --block 4 --device cpu --keep --exercises umweg wettlauf
python Training/run.py train build/metal --games 12 --workers 4 --block 4 --device mps --keep --exercises umweg wettlauf
python Training/test_series.py -v
```

`--device mps` verwendet die Apple-GPU für die Lernschritte in Gruppen
von bis zu 1.024 Entscheidungen (`--batch`). Die Partien und die vielen
kleinen Modellabfragen darin laufen parallel auf der CPU. Bei fehlender
GPU protokolliert der Trainer den Grund und arbeitet auf der CPU. Bei
einem Laufzeitfehler im Metal-Lernschritt spielt er denselben Block mit
dem vorherigen Optimiererstand auf der CPU nach. Das tatsächliche Gerät,
die vom Metal-Treiber belegten Bytes und ein etwaiger Wechsel stehen
im Abschnitt `Training` der jeweiligen `result.json`.

## Eine Serie planen und fortsetzen

Der folgende Befehl zeigt die Aufteilung der 100.000 abgeschlossenen
Trainingspartien aus #30. Für #84 gilt die [Durchsatzmessung](#durchsatz-auf-dem-m2-pro).
Zuerst mit einer kleineren Zahl in
einem eigenen Verzeichnis Durchsatz und Platzbedarf messen. Die Schätzung
in `summary.json` rechnet den beobachteten Aufwand linear hoch.

```sh
python Training/run.py train build/langlauf --games 100000 --block 32 --workers 4 \
  --seed 20000 --last-seed 99999 --maps Beaumont Pozieres --modes HQ Graben \
  --profiles Leicht Normal Schwer --roles opponent delegated --device cpu
```

- **Fortsetzen** funktioniert durch denselben Aufruf im selben Verzeichnis.
  Strg+C unterbricht, `--stop-after 2` hält nach dem zweiten Block an.
  Zum Fortsetzen die Option weglassen. Parallelität, Speichergrenzen und
  Gerät sowie Startreihenfolge und Prozesslaufzeit dürfen wechseln.
  Programmdateien, Datenaufteilung, Blockgröße, Übergabeformat,
  Spielanzahl und Lernparameter bleiben fest. Ein Gerätewechsel kann
  Rundungsunterschiede verursachen.
- **Paarung** verwendet beide Seiten mit demselben Startwert, Ort, Profil,
  Modus und derselben Eröffnung. Gerade Startwerte bedeuten frühe
  Spezialisten. Beim zweiten Durchgang durch die Kombinationen wechselt
  die Eröffnung. `--side Blue` oder `--side Gold` erlaubt Einzelversuche.
  Sonst müssen Spielzahl und Blockgröße gerade sein. Der Standardgegner
  hat dasselbe Profil, `--rival-profile` kann ihn festlegen.
- **Rollen** wählt man mit `--roles`. Bei `opponent` spielt der reguläre
  Computerplaner. Bei `delegated` gilt die feste Spielereröffnung aus
  [League](../Checks/League.cs) und Stufe 4. Hier bezeichnet das Profil den Gegner.
  Die eigene Autonomie arbeitet wie im Spiel mit der bisherigen Priorisierung.
- **Speicher** begrenzen `--workers` (1–16), `--block` (1–256 Spiele),
  `--batch` und `--memory-mib` (Standard 3.072). Der C#-Prozess erhält
  ein Heap-Limit. Zusätzlich prüft der Lauf den Speicher während der
  Simulation sowie die Summe der beiden Prozesshöchstwerte vor Übernahme
  eines Blocks. Kurzfristige Spitzen und weitere Programme auf dem Mac
  benötigen Reserven. Die Beispiele werden blockweise von der Platte gelesen.
- **Plattenplatz** lässt sich mit `--disk-mib` begrenzen (Standard 4.096). Der Lauf reserviert
  Platz für Metadaten und lässt 128 MiB auf dem Volume frei. Der Rest
  begrenzt die temporären Dateien je Partie. `collect` behält die JSON-Protokolle
  standardmäßig, `--discard` löscht sie nach der Auswertung. `train` entfernt
  sie nach dem Lernschritt, außer bei `--keep`. Versuchsübersichten,
  Prüfsummen, Gewichte und Zwischenstände bleiben erhalten.
- **Abschluss** erfolgt durch Umbenennen von `.partial` in `block-0000001`
  usw. Beim Neustart entfällt nur der unvollständige Block. Pro Verzeichnis
  darf nur ein Prozess schreiben. `events.jsonl` protokolliert Start, Git-Stand,
  Unterbrechungen, Fehler und Zeitüberschreitungen. Die Konfiguration
  enthält zusätzlich SHA-256 der Programme. Bei einem Fehler bleibt der
  letzte gültige Stand erhalten. Bei Zeitüberschreitung (`--max-ticks`,
  Standard 7.200 Schritte für vollständige Partien) entfällt das ganze
  Paar. Der nächste Startplatz rückt nach. Nach fünf erfolglosen Runden
  bricht der Block mit einer Diagnose ab.

Die festen Startwerte der Spielprüfungen liegen außerhalb der Serie.
Ab 20000 entscheidet der Rest bei Division durch 20 vorab über die
Teilmenge. 0–15 gehören zum Training, 16–17 zur Validierung und 18–19
zum Abschlusstest. `--subset Validation` und `--subset Test` sind nur
für `collect` zulässig. Die Abschlusswerte bleiben bis zur Prüfung einer
vorher festgeschriebenen Version zurückgehalten.

## Durchsatz auf dem M2 Pro

**Für #84 empfehlen sich acht parallele Simulationen auf der CPU,
32 Partien pro Block, ein durchgehender C#-Prozess und die binäre
Übergabe.** Auf dem M2 Pro mit 16 GiB erreichte diese Einstellung
31,51 Partien/s und einen Median von 120,6 ms. Mit zwölf Arbeitern
waren es 31,72 Partien/s bei 158,7 ms. Die [Abnahme](Abnahme.md#durchsatz-des-ki-trainings)
enthält die Messreihe aus [#83](https://github.com/dr-dimitri/redoubt/issues/83).
Die folgende Serie prüft die bisherige Zielwahl mit den ersten
3.072 Trainingspartien aus #30.
Sie gehört zu keiner der Trainingsphasen von #84.

```sh
offline_redoubt() {
  sandbox-exec -p '(version 1)(allow default)(deny network*)' "$@"
}
offline_redoubt dotnet build -c Release Checks -m:1 -p:UseSharedCompilation=false
for w in 8 12; do
  offline_redoubt /usr/bin/time -lp python Training/run.py train "build/83/lang-$w" \
    --games 3072 --block 32 --workers "$w" --seed 20000 --last-seed 99999 \
    --profiles Leicht Normal Schwer --device cpu
done
```

Der Prozess liest das Modell mit jedem Auftrag neu ein. Bei
`--schedule long-first` beginnen zuerst die HQ-Partien, innerhalb
beider Modi zuerst die Spiele mit zwei Computergegnern. Freie Arbeiter
übernehmen jeweils die nächste Partie. Dateinummern, Ergebnisliste,
Seitenpaare und Lernbeispiele folgen dem ursprünglichen Plan.
`--schedule ordered` vergibt auch die Arbeit in Planreihenfolge.
`--fresh-process` startet C# vor jedem Teilblock einschließlich
Ersatzpaaren und Zusatzübungen neu.

Beim Training schreibt C# standardmäßig nur die Beispiele des aktuellen
Modells als temporäre Binärdateien. Das Format `RDB1` beginnt mit diesen vier
ASCII-Zeichen. Jeder Satz enthält drei 32-Bit-Ganzzahlen für eigene Seite
(0 oder 1), Anzahl der Optionen und Auswahlindex. Es folgen der Lagewert,
fünf Wahrscheinlichkeiten und fünf Eingabezeilen mit je 24 Werten als
`float32`. Alle Zahlen verwenden Little Endian. Ungenutzte Plätze sind
null. Python liest höchstens eine Lerngruppe auf einmal und entfernt die
zusätzlichen Spalten bis zur größten tatsächlich angebotenen Auswahl
dieser Gruppe. Die abschließende JSON-Zeile mit dem Ergebnis wird gegen
den Blockbericht geprüft. Die Binärdateien benötigen vorübergehend mehr
Platz als komprimiertes JSON.

Für vollständige Diagnosen protokolliert `train --keep` wie `collect`
alle Beteiligten als komprimierte JSON-Zeilen. `train --transport json`
verwendet dasselbe Format und entfernt die Dateien nach dem Lernschritt.
Zum Nachspielen einzelner Fehlerfälle ein eigenes Diagnoseverzeichnis
anlegen und `series.simulate` die Aufträge aus `Games[].Result.Job` oder
`Skipped[].Job` sowie die zugehörigen Eingangsgewichte übergeben.
`Models` enthält die Kennungen zum Abgleich. Bei einem Trainingsblock
steht `current` vor dem Lernschritt unter `prior` in seiner `state.pt`,
`previous` entsprechend im vorangegangenen Block. Für `collect` gelten
die beim Aufruf angegebenen Gewichtedateien.

### Vergleich mit dem ursprünglichen Stand

Die folgenden Aufrufe verwenden die zuvor eingerichtete Python-Umgebung,
`offline_redoubt` und leere Zielverzeichnisse. `git archive` hält die
beiden Release-Ausgaben getrennt. Jeder Lauf startet mit Zufallswert 426
und den ersten 48 Seitenpaaren ab 20000. Beide Karten, Modi, Rollen,
Seiten, Eröffnungen und alle drei Profile kommen gleich häufig vor.

```sh
mkdir -p build/83/base
git archive bc6aeb8 Directory.Build.props Core Checks Training LICENSE | tar -xf - -C build/83/base
offline_redoubt dotnet build -c Release build/83/base/Checks -m:1 -p:UseSharedCompilation=false
train_redoubt_96() {
  local script=$1 folder=$2
  shift 2
  offline_redoubt /usr/bin/time -lp python "$script" train "build/83/$folder" \
    --games 96 --block 32 --profiles Leicht Normal Schwer --device cpu "$@"
}
for w in 1 4 8 12; do
  train_redoubt_96 build/83/base/Training/run.py "alt-$w" --workers "$w" --keep
done
for w in 1 4 8 12; do
  train_redoubt_96 Training/run.py "neu-$w" --workers "$w"
done
train_redoubt_96 Training/run.py diagnose --workers 8 --keep
train_redoubt_96 Training/run.py json --workers 8 --transport json
train_redoubt_96 Training/run.py reihenfolge --workers 8 --schedule ordered
train_redoubt_96 Training/run.py neustart --workers 8 --fresh-process
train_redoubt_96 Training/run.py neustart-plan --workers 8 --fresh-process --schedule ordered
offline_redoubt python Training/throughput.py build/83/diagnose \
  build/83/alt-{1,4,8,12} build/83/neu-{1,4,8,12} build/83/{json,reihenfolge,neustart,neustart-plan}
offline_redoubt python -m unittest discover -s Training -v
```

Die gesonderte Prüfung ohne Lernschritt verwendet den lokal vorhandenen
Stand aus Block 3.125 von #30. Sie dient nur der Laufzeitmessung.

```sh
offline_redoubt /usr/bin/time -lp python Training/run.py collect build/83/ohne-lernen \
  --discard --games 96 --block 32 --workers 8 --seed 20000 --profiles Leicht Normal Schwer \
  --model build/langlauf/block-0003125/weights.json
```

[throughput.py](../Training/throughput.py) verbindet beide Formate über
den neuen Diagnoselauf. Für ältere Läufe vergleicht es die SHA-256 der
komprimierten Protokolle, für binäre Läufe die `DecisionSHA256` aller
Entscheidungen einschließlich der klassischen und früheren Gegner.
Zusätzlich müssen die Aufträge, Ergebnisse mit `Trajectory`, übersprungenen
Paare, Modelle vor und nach jedem Block, Gewichtedateien und der
ONNX-Export übereinstimmen.

### Messwerte lesen

| Feld | Bedeutung |
| --- | --- |
| `Totals.Seconds` | Verstrichene Zeit der Trainingsblöcke einschließlich C#-Start, Datenaustausch, Lesen, Lernen, Sichern und Freigabe der Dateien. Die Fortschrittsanzeige teilt die abgeschlossenen Partien durch diesen Wert. |
| `WallSeconds` | Dauer des jeweiligen Aufrufs ab Initialisierung im Ereignisprotokoll. Bei Abschluss einschließlich Bericht und Export. `real` von `/usr/bin/time` umfasst auch Python-Start und Prozessende. |
| `SimulationWallSeconds` | Summe aus `StartupSeconds` bis zum Empfang des Schemas, `PlaySeconds` für die parallele Ausführung und `ExchangeSeconds` für Planung, Datenaustausch, Prüfsummen und übrige Koordination. Die erstmalige Übersetzung ausgeführter Methoden fällt in die jeweilige Phase. |
| `ReadSeconds`, `LearnSeconds`, `SaveSeconds` | Einlesen einschließlich Tensoraufbau, Lernschritt einschließlich Kontrollvergleich und Schreiben der Gewichte samt Optimiererstand. |
| `TotalMs` | Laufzeit einer Partie, im Bericht über die Partien summiert. `MedianMs` und `P95Ms` verwenden die vollständigen Partien und lineare Interpolation zwischen den sortierten Werten. |
| `SimulationMs`, `InferenceMs`, `WriteMs`, `AuditMs` | Anteile von `TotalMs` für Spielablauf, Modellbewertung, Entscheidungsprotokoll und Verlaufskontrolle. `PathsMs`, `ViewsMs` und `VisibilityMs` messen innerhalb der Simulation die Wegsuche, den Aufbau der Seitenansichten und die Sichtprüfung im gemeinsamen Gefechtsschritt. |
| `AllocatedBytes` | Insgesamt auf den beteiligten C#-Threads angeforderter verwalteter Speicher. `SimulationPeakBytes` und `TrainerPeakBytes` messen dagegen die jeweiligen Höchstwerte des residenten Speichers während der Blöcke. |
| `PeakDiskBytes`, `DiskBytes` | Größter gemessener Dateiumfang im Laufverzeichnis einschließlich temporärer Übergabe und verbleibende Dateigröße bei Abschluss. |

## Übungsheft und Vergleich

`--lesson` startet eine gesonderte Serie über `LessonBook.Open` und
`Session.Step` in der Herausforderung. Aufstellung, Spieltakt und Ende
stammen aus derselben Definition wie im Spiel. `umweg` hat keinen Gegner,
`infanteriemassenangriff` verwendet freie Trupps. Bei `wettlauf` und
`beaumont-abschnitte` sowie beim Massenangriff ist ein klassischer Gegner
voreingestellt. `--no-opponent` lässt ihn weg. Bei `train` fügt
`--exercises` pro Generation je ein Seitenpaar aus jeder angegebenen
Aufgabe hinzu. Die Varianten laufen ab 10008 durch die 24 Trainingswerte.

```sh
python Training/run.py collect build/wege --lesson umweg --version 1 --seed 10008 --side Blue --games 1
python Training/run.py collect build/wettlauf --lesson wettlauf --games 8 --subset Validation
python Training/run.py collect build/referenz --subset Validation --games 32 --block 16
python Training/run.py collect build/kandidat --subset Validation --games 32 --block 16 \
  --model build/lernen/block-0000003/weights.json
python Training/compare.py build/referenz build/kandidat --detail
```

Das Werkzeug verwendet für Übungen nur 10008–10031, 10032–10035 und
10036–10039 aus der [Aufteilung des Hefts](Erweiterungen.md#abgrenzung-zum-ki-training).
Weitere Wiederholungen einer Lage verbleiben in derselben Teilmenge.
`--checks` zählt die drei festen Prüfläufe `--zielwahl`, `--spiele` und
`--uebungsheft` gesondert. Menschliche Versuche und Bestzeiten werden
nirgends eingelesen. Übungsversuche zählen auch bei regulärem Sieg
getrennt von vollständigen Partien.

`compare.py` prüft jede Paarung gegen die klassische Referenz. Es wertet
die beobachtete Seite aus und verlangt einen unveränderten klassischen
Gegenpart. Für einen gesonderten Lauf gegen eine frühere Version kann
`collect` zusätzlich `--rival-model` erhalten. `summary.json` trennt
Ort bzw. Aufgabe, Siegmodus, Profile, Rolle, Seite und Modellgegner.
`Changes` zählt Änderungen der zuletzt beobachteten Zone je Trupp.
`IdleTicks` zählt freie Truppschritte ohne Ziel und ohne Aufgabe.
`Reached` zählt Trupps, die ihren zugewiesenen Abschnitt mindestens einmal
erreichten. `NoChoice` und `NoModel` weisen Läufe ohne zwei Zonenalternativen
bzw. ohne Modellentscheidung der untersuchten Seite aus.

## Eingabeschema 1

[TargetChoice](../Core/TargetChoice.cs) enthält Sichtseite, Rolle, Profil,
Schritt, Trupp-ID, Index der klassischen Wahl und unveränderliche Optionen.
An das Netz geht pro Option genau eine Zeile `float32[24]`. Die Optionen
folgen der Zonenreihenfolge. Falls nötig folgt der bisherige erreichbare
Zielplatz, zum Schluss Abwarten (`Zone = -1`). Abwarten lässt einen
bestehenden Auftrag weiterlaufen. Die Reihenfolge freier Trupps,
HQ-Aufgaben, Reservierungen und Sonderaufträge bleiben regelbasiert.

| Spalten ab 0 | Inhalt und Skalierung |
| --- | --- |
| 0–3 | Grabenherrschaft, delegiert, Profilindex / 2, eigene Gesundheit relativ zum Maximum |
| 4–7 | Eigene und fremde Siegpunkte / 300, dann Anzahl eigener und fremder Gebiete / 3 |
| 8–9 | Verbleibende Wertungssekunden bei konstantem Besitz, aufgerundet und durch 300 geteilt. Ohne laufende Punkteuhr gilt −1. |
| 10–11 | Geschätzte Wegzeit in Schritten / 300 und bereits vergebene Aufgaben der Zone / 10 |
| 12–15 | Eigener und fremder Besitz, aktueller Fortschritt / 40 mit Vorzeichen aus eigener Sicht, umkämpft |
| 16–19 | Sichtbare gegnerische Teilnehmer im Umkreis von fünf Feldern / 10, Trupp im Gebiet, gleiche Zone, genau bisheriger Zielplatz |
| 20–23 | Abwarten, klassische Wahl, klassische Zonenpriorität / 100, Übernahme bis zur gegnerischen Schlusswertung möglich |

Kennzeichen sind 0 oder 1. Die Wegzeit umfasst die erste mögliche Bewegung
und die Folgeschritte nach `Scenario.TravelTicks` auf dem erreichbaren Weg.
Die Schätzung berücksichtigt weder künftigen Verkehr noch Gefechtsereignisse.
Der Kern akzeptiert nur eine endliche Zahl je zulässiger Option. Bei
Gleichstand gewinnt die erste. Nach einer Änderung der Sicht, des Auftrags,
der Stufe oder des Bewerters während der Berechnung verfällt die Zuteilung.

## Lernschritt und Export

Eine vollständig verbundene Schicht mit 16 Tanh-Neuronen speist zwei
Ausgänge je Alternative. `logit` ist der unnormierte Auswahlwert. Softmax
über die zulässigen Optionen liefert die Wahrscheinlichkeiten. `value`
liegt durch Tanh zwischen −1 und 1. Sein Mittel über dieselben Optionen
schätzt die Lage. Für die anfängliche Orientierung erhalten die Merkmale
klassische Wahl, Abwarten und Beibehalten Startgewichte, die mitlernen.

Die aktuelle Version spielt gegen sich selbst, die klassische KI und ab
der zweiten Generation auch gegen den vorherigen Stand. Nur die aktuelle
Version im Training zieht aus der Verteilung. Ein eigener Startwert
`PolicySeed` je Partie trennt das Ziehen vom Spielzufall. Beim Vergleich
und bei älteren Gegnern gewinnt immer der größte Auswahlwert.
Im Diagnoseformat protokolliert das [C#-Werkzeug](../Checks/SelfPlay.cs) je Entscheidung die
projizierte Sicht samt Optionen, Auswahl und bei Modellaufrufen
Wahrscheinlichkeiten und Lagewert als komprimierte JSON-Zeilen. Erst die
letzte Zeile enthält den Ausgang. `Trajectory` ist die SHA-256 der
eigenen Positionen, Ziele, Zustände und Spielstände über die Schritte.

Sieg gibt +1, Niederlage −1 und Unentschieden 0 nach den jeweiligen
Siegregeln. Ohne reguläres Ergebnis zählt bei der Wegaufgabe die frühe
Ankunft (1 minus Anteil der verstrichenen Zeit, bei Ausbleiben −1).
Sonst zählt der Unterschied im Anteil besessener Gebiete. Heftpunkte,
Hinweise, zeitgesteuerte Befehle und Lösungen sind keine Lernsignale.
Übungen ohne tatsächliche Modellentscheidung oder Alternativen bleiben
aus dem Lernschritt heraus. Optional zieht `--switch-cost 0.05` beim
Wechsel von einem noch angebotenen Gebiet 0,05 von der Rückmeldung ab.
Standard ist 0.

[PyTorch](../Training/learn.py) gewichtet die Entscheidungen je lernender
Seite und Partie, multipliziert die negative Log-Wahrscheinlichkeit der
gewählten Aktion mit dem Vorteil gegenüber der Lageschätzung und ergänzt
den halben quadratischen Schätzfehler. Ein Adam-Schritt pro Block
aktualisiert beide Schichten. `state.pt` enthält Gewichte, Optimierer,
Zufallszustand, vorherige Version, Serienposition und den Verweis auf
die gesicherte Konfiguration samt Aufteilung. `weights.json` dient der
C#-Simulation. Das Werkzeug prüft Wahrscheinlichkeiten und Lagewerte
während des Lernens gegen die protokollierten C#-Werte.

`candidate.onnx` verwendet Opset 17 mit `options[N,24]` bei Schema 1
oder `options[N,27]` bei Schema 2 und zwei Ausgaben
der Länge N. `candidate.json` enthält Prüfsumme, Schema, Konfiguration,
Herkunft, Rechte und Vergleichswerte. `LICENSE` liegt daneben. Für 32
feste Eingabezeilen prüft ONNX Runtime auf der CPU beide Ausgaben gegen
PyTorch. Die absolute Fehlerschranke beträgt jeweils 0,00002. Diese Datei
ist ein Prüfkandidat. Die Freigabe erfordert die Vergleichsprüfung aus #30.

## Modell im Spiel prüfen

Die App braucht weder Python noch Internet. Der gewöhnliche Export enthält
kein Modell. Für eine lokale Prüfung die Variable `RedoubtModel` nur beim
Export setzen. Sie bezeichnet einen absoluten Pfad. MSBuild bettet daraus
ausschließlich `candidate.json` und `candidate.onnx` ein. Die zwei Ausgaben
gehören in getrennte Verzeichnisse. Auf macOS werden die Command Line Tools
für das Kompilieren der eigenen [Metal-Anbindung](../Inference/Metal.mm)
benötigt. Nach der ersten Paketinstallation genügen die lokalen Werkzeuge.

```sh
mkdir -p build/mit build/ohne
dotnet run -c Release --project InferenceChecks -- build/lernen --metal
RedoubtModel="$PWD/build/lernen" godot --headless --path Game --export-release macOS ../build/mit/Redoubt.app
godot --headless --path Game --export-release macOS ../build/ohne/Redoubt.app
codesign --verify --deep --strict build/mit/Redoubt.app
codesign --verify --deep --strict build/ohne/Redoubt.app
sandbox-exec -p '(version 1)(allow default)(deny network*)' build/mit/Redoubt.app/Contents/MacOS/Redoubt -- --ki-test --modell
sandbox-exec -p '(version 1)(allow default)(deny network*)' build/ohne/Redoubt.app/Contents/MacOS/Redoubt -- --ki-test
python3 InferenceChecks/measure.py build/mit/Redoubt.app build/bildzeiten
```

Ohne Apple Silicon beim C#-Test `--metal` weglassen. Der Exporttest nutzt
`user://ki-test.cfg` getrennt von den Spieleinstellungen in `user://ki.cfg`.
Für eine neue Messreihe ein leeres Verzeichnis verwenden. Das Skript startet
die App seriell mit `--benchmark --macbook --kompakt --front --vergleich`
und `--ki=aus`, `--ki=cpu` oder `--ki=gpu`. `--pozieres` wählt den zweiten Ort.
`--referenz` berechnet die Modellantwort, übernimmt aber immer die klassische
Wahl. So bleiben Kamera, Spielschritte und Entscheidungen gleich.
`--serre` misst den Massenangriff, `--frei` löst die Zugbindung.

Die [CPU-Sitzung](../Inference/OnnxCpu.cs) überprüft Namen, Datentypen,
Dimensionen und eingebettete Metadaten nach der Prüfung des Manifests
und der Dateiprüfsumme. Die CPU steht auch bei GPU-Wahl bereit.
[MetalNetwork](../Inference/MetalNetwork.cs) liest die vier oder sechs
Gewichtsfelder direkt aus demselben ONNX. Die SHA-256 des Graphen mit genullten Feldern
bindet die Bytepositionen an das mit PyTorch 2.6 exportierte Layout.
Ändert sich die Serialisierung, bleibt die CPU aktiv, bis Layout,
Rechenvorschrift und Vergleich geprüft sind. Der Selbsttest vergleicht
beide Ausgaben für 32 feste Eingaben einschließlich eines Gleichstands
bei höchstens 0,00002 absoluter Abweichung. Das Spiel wertet nacheinander
die aktuell reservierbaren Ziele aus. Bei Gleichstand zählt die erste Option.

Die [C#-Anbindung](https://onnxruntime.ai/docs/get-started/with-csharp.html)
und die nativen macOS-Bibliotheken stammen aus
[Microsoft.ML.OnnxRuntime 1.23.2](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime/1.23.2)
und dem zugehörigen Managed-Paket. Microsoft stellt sie unter MIT bereit.
`Inference.csproj` bettet die übereinstimmenden Lizenztexte und
Dritthinweise des Pakets aus `LICENSE` und `ThirdPartyNotices.txt` ein.
Im Hauptmenü stehen sie unter **Lizenzen**. Dort und in den
[Drittanbieterhinweisen](../THIRD_PARTY_NOTICES.md#quellcode-unter-der-mozilla-public-license-20)
findest du den Quellcode der eingebundenen Eigen-Version.
Die eigenen Quellen und lokalen Modellgewichte unterliegen der
[Projektlizenz](../LICENSE).

## Vorab festgelegte Prüfung für #30

Die 100.000 Spiele laufen mit dem oben dokumentierten CPU-Aufruf,
vier Arbeitern und 3.125 Blöcken. Die Partien im Probelauf und im
Übungsheft zählen separat. Die Blöcke 1.563 und 3.125 dienen als früherer
Stand und fest vorgesehener Kandidat. Vor der Abschlussprüfung die
Modellkennung und den SHA-256 festhalten. Keine Auswahl mit Testwerten.

- Pro Kombination aus Ort, Modus, Profil und Rolle die ersten 100 Testwerte
  ab 20018 mit beiden Seiten spielen. Nur die beobachtete Seite ersetzen.
  Den bisherigen Planer und den früheren Stand jeweils unter gleichen
  Bedingungen vergleichen. Siege, Dauer, Endstände und deren Streuung je
  Seite ausweisen. Als Unsicherheit das 95-%-Intervall der gepaarten
  Differenzen mit 10.000 Bootstrap-Stichproben über Startwerte angeben.
  Seitenpaare zusammenlassen, Startwert für die Stichproben ist 426.
- Beim Computergegner mindestens drei Prozentpunkte mehr Siege als
  klassisch und eine positive untere Intervallgrenze verlangen. Pro Ort,
  Modus, Profil und Seite höchstens fünf Prozentpunkte Verlust zulassen.
- Für freie eigene Trupps mindestens 10 % weniger Wechsel pro 1.000 freien
  Truppschritten bei gesicherter Verbesserung verlangen. Leerlauf darf
  höchstens einen Prozentpunkt steigen, Ankünfte höchstens 5 % sinken
  und die Siegquote höchstens zwei Prozentpunkte verlieren. Dieselben
  Grenzen je Karte und Seite prüfen. Manuelle Eingriffe aus menschlichen
  Versuchen getrennt ausweisen. Ohne Messung keine Aussage zur Entlastung.
- Die drei variablen Übungen `umweg`, `wettlauf` und
  `infanteriemassenangriff` ohne Zugbindung in Version 1 mit 10036–10039
  prüfen. Kein Rückgang gelöster Aufgaben pro Seite, höchstens 5 % mehr
  Zeit bei beidseits gelösten Aufgaben. Die sechs festen Schutz- und
  Sichtprüfungen bleiben verpflichtend. Ein übergangener Befehl, eine
  unzulässige Wahl oder ein Informationsvorteil schließt die Freigabe aus.
  Gleiches gilt bei fehlender Trennung der Schwierigkeitsstufen.
- Für jede Rolle getrennt entscheiden. Solange der Nachweis einschließlich
  der Exporttests mit der festgeschriebenen Datei fehlt, bleibt die
  klassische Planung die Vorgabe. Ein Prüfkandidat ist keine Freigabe.

## Abschlussprüfung wiederholen

Die [Abnahme](Abnahme.md#auswertung-von-100000-trainingspartien--15-dezember-2026)
enthält die Entscheidung für beide Rollen. Die Gewichte und Einzelprotokolle
bleiben lokal. Mit den gespeicherten Trainingsblöcken und der oben
eingerichteten Python-Umgebung lässt sich die komplette Prüfung in einem
eigenen Verzeichnis ausführen. Für den Originalvergleich stammten
`Training/run.py`, `Checks` und `Core` gemeinsam aus dem eingefrorenen
Stand `2c4b3bf`. Die folgenden Befehle verwenden den aktuellen Build
und ein neues Ausgabeverzeichnis.

```sh
dotnet build -c Release Checks
sandbox-exec -p '(version 1)(allow default)(deny network*)' python Training/evaluate.py \
  build/langlauf build/auswertung-neu --collect Training/run.py --decisions
python -m unittest discover -s Training -v
```

Ohne `--collect Training/run.py` liest [evaluate.py](../Training/evaluate.py)
die fertigen Läufe aus dem angegebenen Verzeichnis. Für die ursprüngliche
Messreihe lautet der Aufruf `python Training/evaluate.py build/langlauf build/auswertung-30`.
Der Vergleich prüft die Modellkennungen, die Versionen
der Simulation und die vollständige Reihenfolge aller Paarungen. Ein
ausgefallenes Paar darf in dieser Prüfung nicht nachrücken. Es gibt vier
Reihen zu je 4.800 Partien und sechs Übungsreihen zu je acht Versuchen.
Die zusätzlichen Einzelprotokolle für `--decisions` liefern die Zahl der
Wechsel bei weiterhin angebotener bisheriger Zone nach der Definition von
`--switch-cost`. Das ist ein Hinweis auf vermeidbare Wechsel. Ob die
bisherige Aufgabe noch sinnvoll war, lässt sich daraus allein nicht ablesen.

In [KI-Vergleich.csv](KI-Vergleich.csv) steht jede Zeile aus Sicht der
beobachteten Seite. `klassisch`, `frueher` (Block 1.563) und `kandidat`
(Block 3.125) spielen gegen die klassische KI. `direkt` setzt den
Kandidaten gegen Block 1.563 ein. `S` und `U` zählen Siege und
Unentschieden. `Eigen` und `Gegen` sind die mittleren verbleibenden
HQ-Lebenspunkte bzw. Siegpunkte. Zusammenfassungen über beide Modi lassen
diese Spalten frei. `SD` bezeichnet die Stichprobenstandardabweichung.

Die Differenzen beziehen sich auf die klassische Referenz. In der
Direktbegegnung ist nur die Differenz der Siegquoten beider Kontrahenten
angegeben. Siegquote und Leerlauf stehen in Prozentpunkten, Wechsel
je 1.000 freie Truppschritte, Ankünfte je Partie und Spielzeit in Sekunden.
`P025` und `P975` begrenzen das 95-%-Intervall. Je Stichprobe zieht NumPy 2.5.5
mit `default_rng(426)` 100 Startwerte mit Zurücklegen. Alle zugehörigen
Seiten, Karten, Profile und Vergleichsläufe erhalten dasselbe Gewicht.
Die Raten werden aus den Summen jeder Stichprobe neu berechnet.

Für die zusätzlichen Regeltests akzeptiert `Checks` nach `--liga 25`,
`--spiegel 50`, `--autonomie 20`, `--eingriffe 10`, `--wechsel 12` und
`--spiele` jeweils `--modell build/langlauf/block-0003125/weights.json`.
Ohne Zusatz gelten die bisherigen klassischen Aufrufe. In der Liga
wechselt nur das stärkere Profil, beim Spiegel je Durchgang eine Seite.
Der Modellspiegel spielt deshalb jede Lage zweimal. Bei Autonomie,
Eingriffen und Wechseln erhält nur die Spielerseite das Modell.
Die Bilanz von `--autonomie` zählt wie bisher die Siege des Computers.
