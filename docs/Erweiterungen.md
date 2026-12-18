# Redoubt erweitern

Dieser Leitfaden richtet sich an Entwickler und LLMs. Lies zuerst
[AGENTS.md](../AGENTS.md), die [Spielregeln](Spielhandbuch.md) und die zum
Auftrag gehörenden Issues. Das [Schlachtdossier](Somme-1916.md) enthält
die historischen Belege und die Entscheidungen des Auftraggebers.
Für die Bewegung gelten die Regeln zum [gemeinsamen Marsch](Somme-1916.md#gemeinsamer-marsch--17-dezember-2026)
und zum [Feindkontakt auf dem Marsch](Somme-1916.md#feindkontakt-und-zugstärke--17-dezember-2026).

## Wo Änderungen hingehören

| Aufgabe | Einstieg | Gegenprobe |
| --- | --- | --- |
| Simulationsschritt, Bewegung und Gefechte | [Battle.cs](../Core/Battle.cs), [Session.cs](../Core/Session.cs) | [Scenarios.cs](../Checks/Scenarios.cs) |
| Marsch, Warteplätze und Grabenangriff | [Traffic.cs](../Core/Traffic.cs), [WaitingPlaces.cs](../Core/WaitingPlaces.cs), [Assault.cs](../Core/Assault.cs), [TrenchSweep.cs](../Core/TrenchSweep.cs) | [Traffic.cs](../Checks/Traffic.cs), [MarchCombat.cs](../Checks/MarchCombat.cs), [Assaults.cs](../Checks/Assaults.cs), [TrenchSweep.cs](../Checks/TrenchSweep.cs) |
| Übungsaufstellung und Seitenwechsel | [Practice.cs](../Core/Practice.cs), [Session.cs](../Core/Session.cs), [Main.cs](../Game/Main.cs) | [Practice.cs](../Checks/Practice.cs), [ExerciseCheck.cs](../Game/ExerciseCheck.cs) |
| Übungsheft und Auswertung | [Lessons.cs](../Core/Lessons.cs), [Attempt.cs](../Core/Attempt.cs), [LessonMenu.cs](../Game/LessonMenu.cs), [LessonPanel.cs](../Game/LessonPanel.cs) | [Kernprüfung](../Checks/Lessons.cs), [Exportprüfung](../Game/LessonCheck.cs) |
| Bajonett und Nahkampf | [Bayonets.cs](../Core/Bayonets.cs), [Battle.cs](../Core/Battle.cs), [FigureMesh.cs](../Game/FigureMesh.cs) | [Initiative.cs](../Checks/Initiative.cs), [BlastCheck.cs](../Game/BlastCheck.cs) |
| Hinterhalt und Tarnung | [Ambush.cs](../Core/Ambush.cs), [Battle.cs](../Core/Battle.cs), [Waypoints.cs](../Game/Waypoints.cs) | [Ambush.cs](../Checks/Ambush.cs), [ExerciseCheck.cs](../Game/ExerciseCheck.cs) |
| Explosionsvarianten | [effects.py](../art/effects.py), [Explosions.cs](../Game/Explosions.cs), [Burst.gdshader](../Game/Burst.gdshader) | [Kernprüfung](../Checks/Explosions.cs), [Import](../Game/DetailCheck.cs), [Spielansichten](../Game/BlastCheck.cs) |
| Feueraufträge, Munition und Flugbahn | [FireOrders.cs](../Core/FireOrders.cs), [Ammunition.cs](../Core/Ammunition.cs), [Artillery.cs](../Core/Artillery.cs), [Waypoints.cs](../Game/Waypoints.cs), [Explosions.cs](../Game/Explosions.cs) | [FireOrders.cs](../Checks/FireOrders.cs), [ExportCheck.cs](../Game/ExportCheck.cs), [ExerciseCheck.cs](../Game/ExerciseCheck.cs), [BlastCheck.cs](../Game/BlastCheck.cs) |
| Befehle und Priorität | [Orders.cs](../Core/Orders.cs), [PositionOrders.cs](../Core/PositionOrders.cs), [March.cs](../Core/March.cs) | [Autonomy.cs](../Checks/Autonomy.cs), [PositionOrders.cs](../Checks/PositionOrders.cs), [CommandChanges.cs](../Checks/CommandChanges.cs) |
| Zugführung, Ersatz und Versorgung | [Platoons.cs](../Core/Platoons.cs), [Formation.cs](../Core/Formation.cs), [Defence.cs](../Core/Defence.cs), [Medics.cs](../Core/Medics.cs), [PlatoonPanel.cs](../Game/PlatoonPanel.cs) | [Platoons.cs](../Checks/Platoons.cs), [Defence.cs](../Checks/Defence.cs), [TrainingCheck.cs](../Game/TrainingCheck.cs) |
| Umgehen, Binden und Wiederanschluss | [MarchDecision.cs](../Core/MarchDecision.cs), [MarchTactics.cs](../Core/MarchTactics.cs), [Formation.cs](../Core/Formation.cs) | [Abwägung](../Checks/MarchDecision.cs), [Marschtests](../Checks/MarchTactics.cs), [Vergleich](../Checks/Exercises.cs), [Übungsheft](../Game/ExerciseBookCheck.cs) |
| Überschlagendes Vorgehen | [Bounding.cs](../Core/Bounding.cs), [MarchDecision.cs](../Core/MarchDecision.cs), [Formation.cs](../Core/Formation.cs), [Initiative.cs](../Core/Initiative.cs) | [Gruppenwechsel](../Checks/Bounding.cs), [Lagebeurteilung](../Checks/MarchReview.cs), [Abwägung](../Checks/MarchDecision.cs), [Marschaufträge](../Checks/MarchExercise.cs), [Sprungwechsel](../Checks/BoundingExercise.cs), [Übungsheft](../Game/ExerciseBookCheck.cs) |
| Verhalten freier Trupps | [Autonomy.cs](../Core/Autonomy.cs), [Initiative.cs](../Core/Initiative.cs), [Posting.cs](../Core/Posting.cs) | [Reaction.cs](../Checks/Reaction.cs), [Posting.cs](../Checks/Posting.cs) |
| Waffenfabrik, Flugplatz und Baulinien | [Training.cs](../Core/Training.cs), [GunMovement.cs](../Core/GunMovement.cs), [Flight.cs](../Core/Flight.cs), [Construction.cs](../Core/Construction.cs) | [Produktion](../Checks/Production.cs), [Flugplätze](../Checks/Airfields.cs), [Ausfahrten](../Game/AirCheck.cs) |
| Ausrücken aus der Kaserne | [Training.cs](../Core/Training.cs), [TrainingPanel.cs](../Game/TrainingPanel.cs) | [Posting.cs](../Checks/Posting.cs), [TrainingCheck.cs](../Game/TrainingCheck.cs) |
| Computergegner | [BattlePlanner.cs](../Core/BattlePlanner.cs), [Strategy.cs](../Core/Strategy.cs), [Hinterhalt](../Core/AmbushPlanner.cs) | [League.cs](../Checks/League.cs), [Control.cs](../Checks/Control.cs), [Hinterhalt](../Checks/AmbushPlanner.cs) |
| Zielwahl und [lokales KI-Training](KI-Training.md) | [TargetChoice.cs](../Core/TargetChoice.cs), [SelfPlay.cs](../Checks/SelfPlay.cs), [Trainer](../Training/run.py) | [Zielwahl](../Checks/TargetChecks.cs), [Serien und Wiederaufnahme](../Training/test_series.py) |
| Karten, Wertung und Wege | [Scenario.cs](../Core/Scenario.cs), [Control.cs](../Core/Control.cs), [Board.cs](../Core/Board.cs) | [Control.cs](../Checks/Control.cs) |
| Direktes 1 gegen 1 | [Netzwerkprotokoll](Netzwerk.md), [Duel.cs](../Core/Network/Duel.cs), [NetworkMenu.cs](../Game/NetworkMenu.cs) | [Protokoll](../Checks/DuelChecks.cs), [Verbindung](../Checks/DuelNetwork.cs), [Bedienung](../Game/NetworkCheck.cs) |
| Menü, Tastatur und Maus | [Lobby.cs](../Game/Lobby.cs), [Main.cs](../Game/Main.cs), [OrderBar.cs](../Game/OrderBar.cs) | [ExportCheck.cs](../Game/ExportCheck.cs) |
| F2, Zielanzeigen, Punktestand | [AutonomyPanel.cs](../Game/AutonomyPanel.cs), [Objectives.cs](../Game/Objectives.cs), [Hud.cs](../Game/Hud.cs) | [AutonomyCheck.cs](../Game/AutonomyCheck.cs) |
| Gelände, Licht und Vegetation | [Landscape.cs](../Game/Landscape.cs), [TerrainModels.cs](../Game/TerrainModels.cs), [Trenchwork.cs](../Game/Trenchwork.cs), [Main.cs](../Game/Main.cs) | [Benchmark.cs](../Game/Benchmark.cs), [Herkunft der Texturen](Gelaende.md) |
| Blender-Modelle und Oberflächen | [workshop.py](../art/workshop.py), [scenery.py](../art/scenery.py), [works.py](../art/works.py), [landscape.py](../art/landscape.py), [bake.py](../art/bake.py), [Workshop.cs](../Game/Workshop.cs) | [DetailCheck.cs](../Game/DetailCheck.cs), [WorksCheck.cs](../Game/WorksCheck.cs), [Bildvergleich](Abnahme.md) |
| MG- und Artilleriemodelle | [ordnance.py](../art/ordnance.py), [Ordnance.cs](../Game/Ordnance.cs), [Animation](../Game/Ordnance.gdshaderinc), [Schussgeräusche](../art/reports.py) | [Modellprüfung](../Game/ModelCheck.cs), [Tonprüfung](../Game/AudioCheck.cs) |

Der Ordner `Core` bleibt ohne Godot-Abhängigkeit lauffähig. Kosten,
Zeiten und Einheitenwerte stehen in [Roster.cs](../Core/Roster.cs).
Im lokalen Spiel ruft `Main._Process` für jedes volle Zeitintervall `Session.Step`
auf. Die Methode plant den Computerzug und ruft `Battle.Advance` auf.
Vier Schritte ergeben eine Spielsekunde. Verwende
`Battle.TicksPerSecond` und `Session.StepSeconds`.
Im [Netzwerkspiel](Netzwerk.md) führt `Duel` erst beide Befehlslisten
und danach `Session.AdvanceTurn` aus. Neue Spieleraktionen benötigen eine
begrenzte, geprüfte Darstellung in `PlayerCommand`. Direkte Änderungen an
`session.Match` aus der Bedienoberfläche umgehen diesen Abgleich.

Kamerabewegung, Bildrate, Partikel und Shaderzeit dürfen die Wertung nicht
verändern. Auch die beschleunigte Abnahme durchläuft diese Schritte.

## Eine Aufgabe ins Übungsheft aufnehmen

Trage in `LessonBook.Entries` eine dauerhafte Kennung, die Version und
eine Funktion ein, die aus `LessonStart` eine `Lesson` erzeugt. Erhöhe die
Version, wenn sich Aufstellung, Regeln, Zeit oder Auswertung ändern.
Menü und Prüfläufe laden die Definition über `LessonBook.Open`. Die
Beispielaufgabe „Zwei Abschnitte“ verwendet die bestehende Grabenkarte
von Beaumont-Hamel und eine für die Bedienübung gewählte Aufstellung.

| Teil der Definition | Bedeutung |
| --- | --- |
| `LessonStart` | Kennung, Version, Startseite, ganzzahliger Startwert, Übungsart, optionales Gegnerprofil, eigene Autonomie, erstes Teilziel ab null und Herkunft des Laufs |
| `Map` und `Rules` | Die Karte bestimmt Zonen und Siegmodus. `BattleRules` steuert Computergegner, Seitenwechsel, unbegrenzten Nachschub und Siegwertung einzeln. Ein aktiver Gegner schließt den Seitenwechsel aus. |
| `Units` und `Sections` | Die Reihenfolge der fertigen Einheiten und Gebäude legt ihre IDs ab null fest. Die Grabenkarte kann je Abschnitt Besitz und Punkte beider Seiten vorgeben. Eine leere Liste behält die Ausgangswerte der Karte. |
| `Events` | Ein `TimedOrder` erteilt vor dem angegebenen Schritt einen regulären Einnahmeauftrag für Seite, Einheiten-ID und Zonenindex. Ein ausgefallener Trupp entfällt. |
| `Goals` und `Limit` | Jedes `LessonGoal` hat Titel, Hinweis und eine Bedingung für die Sicht der Startseite. `SectionGoal` prüft Besitz, `VictoryGoal` den regulären Sieg. Erreichte Ziele bleiben vermerkt. Nach dem letzten erlaubten Schritt zählt zuerst die Zielerfüllung, dann der Ablauf der Zeit. |
| `Plan` | Optionales Lernziel mit Bezugspunkten. Die elf Aufgaben aus [Exercises.cs](../Core/Exercises.cs) verbinden die Ansicht der Startseite mit tatsächlich bestätigten Eingaben. `Milestone` kann wieder offen werden, etwa bei Verlust von B. |
| `Partition` | Standard ist `Regression`. Nur ausdrücklich zugewiesene Varianten kommen für automatische Serien infrage. |

`new Session(lesson)` prüft unter anderem die Grundflächen, die Wege zu
den Zielen, Zeitpunkte und Teilnehmer, die Regeln und die Punktestände.
Die Sitzung führt die normale `Battle`. Nach jedem Schritt bewertet
`Attempt` die Sicht der Startseite. Ein F3-Wechsel ändert nur die
Bedienperspektive. `Restart()` erzeugt die Lage erneut, `Abort()` beendet
einen offenen Versuch. Für eine Teilaufgabe erzeugt die Funktion den
zugehörigen Startzustand neu. In Version 1 beginnt `Part=1` mit B in
eigenem Besitz. Die Uhr läuft dann 180 Schritte.

Diese beiden Befehle dienen als Referenz für die Spielansicht.

```csharp
var start = new LessonStart("beaumont-abschnitte", 1, Side.Blue, 1916,
    LessonMode.Guided, Source: RunSource.Check);
var session = new Session(LessonBook.Open(start));
session.Order([2], OrderKind.Capture, 1);
for (int i = 0; i < 120; i++) session.Step();
session.Order([3], OrderKind.Capture, 0);
while (!session.Ended) session.Step();
var result = session.Result!;
```

### Übungen mit mehreren Schritten

[ExerciseSetup.cs](../Core/ExerciseSetup.cs) baut die Startzustände
über die üblichen Zug- und Auftragsregeln auf. Die Aufstellung beginnt
mit den beiden Hauptquartieren und der ersten beteiligten Einheit.
Die festen IDs beziehen sich nur auf diese Version der Aufstellung.
Die gemeinsame Karte bleibt unverändert. `Unbound` schaltet beim
Infanteriemassenangriff die anfängliche Zugbildung aus und erhält einen
eigenen Bestzeitschlüssel. Im selbstständigen Sanitätsdienst dienen
die Startstufen 1 und 3 als Vergleich.

Für [Feindkontakt auf dem Marsch](Spielhandbuch.md#zugvergleich-in-serre)
verwendet das Heft Version 2. Version 1 bleibt mit ihren zehn bisherigen
Aufstellungen und eigenem Bestzeitschlüssel abrufbar. Die 40 Startwerte
der Herausforderung verteilen sich ab 10000 reihum auf Flankenposten,
Pionier am Weg, MG-Stellung und verteidigtes Ziel. Je Gruppe gibt es
fünf Marschbahnen mit je zwei Stellungen für den zweiten Kontakt.

Die Übung [Überschlagendes Vorgehen](Spielhandbuch.md#sprungwechsel-in-serre)
hat die Kennung `sprungwechsel` und Version 1. Je fünf aufeinanderfolgende
Startwerte ab 10000 bilden eine Reihe aus früher Sicht, Doppelposten,
freiem Weg, MG am Wegrand und spätem Kontakt. Vier Bahnen mit je zwei
Flanken ergeben acht Reihen. `OtherBalloonSetup` verbindet die erste
mit der letzten Lage jeder Reihe. Die geführte Übung verwendet die
Aufstellung von 10000. Der Ballon steht am Ende der Einheitenliste,
damit die IDs der Trupps und der beiden Posten gleich bleiben.
Der Offizier erhält ausschließlich die regulären Beobachtungen.

[`MarchReport.Reference`](../Core/MarchExercise.cs) startet für jede
Taktik eine eigene Sitzung mit der Aufstellung, Startseite, Startstufe
und dem Startwert des Spielers. Die Auswertung beim Feindkontakt
vergleicht Geschlossen und Flexibel, beim Sprungwechsel alle vier
Taktiken. Jede Referenz erhält vor dem ersten Schritt genau einen
Positionsauftrag. Das Ergebnisfenster behält die Ergebnisse bis
zum Neustart oder Lagewechsel. Die Referenzen laufen als `Check`.
Sie setzen keine Bestzeiten und liefern keine Trainingsdaten.

`Battle.RecordMarch` vergleicht die Sicherung vor und nach dem Aufstellen
der Formation innerhalb desselben Schritts. Verlässt ein Trupp dabei
die Sicherung, ist er zum Offizier zurückgekehrt.
Einzelbefehle zwischen den Schritten und Verluste im anschließenden
Gefecht zählen dabei nicht als Rückkehr. `OrderTicks` läuft ab dem
ersten Positionsauftrag für Punkt 1 und bleibt ohne Auftrag leer.
`Health` summiert die Lebenspunkte der ursprünglichen acht Trupps,
`Strength` teilt sie durch ihre gemeinsame Anfangsstärke. Der Offizier
ist zum Erfüllen des Auftrags erforderlich und zählt bei den Verlusten.

Die [Vergleichsserie](../Checks/Exercises.cs) mit `--zugtaktik` nutzt
dieselben Referenzen sowie auftragsorientiertes und überschlagendes
Vorgehen. Die 40 Aufstellungen ergeben mit zwei Seiten, vier F2-Stufen
und vier Taktiken 1.280 Läufe.
Jede Zeile enthält auch Startwert, Auftragssekunden, Lebenspunkte,
Kampfkraft in Prozent, Szenario, Sprünge und Wechsel. `RecordMarch`
zählt einen Sprung einmal beim Start. Ein Wechsel setzt voraus, dass
eine Gruppe die andere ablöst. Der erste Sprung nach einer Unterbrechung
zählt deshalb nur als Sprung. Bei Fehlschlägen endet die Messung
mit dem Versuch. Für einen [Zeitvergleich](Abnahme.md#zugvergleich-in-serre--17-dezember-2026)
je Startwert, Seite und F2-Stufe nur beidseitig erfüllte Aufträge paaren.

Mit `--zugtaktik --sprungwechsel` entstehen weitere 1.280 Läufe. Die
CSV enthält zusätzlich die Zahl automatischer und abgeschlossener
Sprünge, die Spielschritte in der Sprungformation und den Grund für
den ersten automatischen Sprung. `MarchBound.AtPosts` prüft nach der
Bewegung die Plätze der vorrückenden Gruppe und des Offiziers.
`MarchPast` zählt jede Ankunft nur einmal, auch beim Warten auf die
Lageprüfung. Die abschließende Ankunft kann ohne Ablösung bleiben.

[ExerciseProgress.cs](../Core/ExerciseProgress.cs) prüft den Zustand
unmittelbar vor und nach einem Befehl sowie nach jedem Spielschritt.
Abbruch der Vorschau, angenommener Modus und tatsächlich übernommene
Felder bleiben getrennt. Für Führungswechsel erfasst `ObserveQueue`
Bestellung und Storno auch zwischen zwei Schritten. Der Vergleich in
`InputCounts` folgt dem [Spieltest](Spieltest.md#vergleich-mit-und-ohne-zugführung-für-41).
Ein automatischer Durchlauf misst keine menschliche Entlastung.

[Predictions.cs](../Core/Predictions.cs) hält die Uhr bis zur einmaligen
Antwort an. Die Prognose der Punkte folgt dem ursprünglichen Besitz
einschließlich der gleichzeitigen letzten Wertung. Die tatsächliche
Wertung verbleibt in `Battle.UpdateControl`. Beim Wegevergleich gibt
der Spieler das Mittelfeld vor. Zwei frische Partien prüfen es mit
demselben Trupp ab demselben Start. Die reguläre Zielwahl der KI darf
jedes Feld der Zone belegen. Beim Seitenwechsel bleibt das Heft an
die Startseite gebunden.

### Abgrenzung zum KI-Training

- `BattlePlanner.Play` und `DelegateOrders` rufen `Battle.PlanTargets` auf.
  `Strategy` bestimmt die Reihenfolge der Trupps und die klassische
  Referenz. `SetTargetEvaluator` setzt einen Bewerter je Seite. Im Spiel
  unterscheidet `Policy` anhand von `TargetChoice.Delegated` die beiden
  Rollen. Fehlt eine davon, gilt für sie die klassische Wahl. Bei neuen
  Merkmalen oder geänderter Bedeutung
  `TargetChoice.Version` erhöhen und [Eingabe, Tests und Export](KI-Training.md)
  gemeinsam anpassen.
- `Strategy.ReviewZone` prüft für den ausgewählten freien Trupp den
  bisherigen Auftrag und die Wegzeit zu noch verfügbaren Plätzen.
  `Reference` und das Merkmal `reference` bezeichnen die so geprüfte
  klassische Wahl. Die interne `RankedZone` hält nur für den Vergleich
  die ursprüngliche Zuteilung fest. Sie fehlt in den Modelldaten.
  Bei der Grabenherrschaft nutzen die Regel und das Merkmal
  `before_deadline` dieselbe Berechnung der verbleibenden Zeit.
- [`--regelvergleich`](../Checks/RuleComparison.cs) spielt jeden Fall
  zweimal gegen die ursprüngliche Zuteilung. Nur die untersuchte Seite
  wechselt zur neuen Regel. Der erste Startwert muss mindestens 20000
  betragen und bei Division durch 20 den Rest 16 für die Validierung
  oder 18 für den Abschlusstest haben. Die Anzahl der Startwerte muss
  gerade sein. Auf 960018 und 960019 folgen 960038 und 960039.
  Der [Vergleich](Abnahme.md#klassische-zielwahl--15-dezember-2026)
  verwendet 100 Startwerte und schreibt 9.600 JSON-Zeilen. Die
  [Auswertung](../Training/rules.py) erwartet alle 100 Startwerte
  in derselben Reihenfolge und nutzt die [Python-Umgebung](KI-Training.md#einrichtung-auf-macos).

  ```sh
  mkdir -p build/regelvergleich
  dotnet build -c Release Checks
  dotnet Checks/bin/Release/net10.0/Checks.dll --regelvergleich 960018 100 > build/regelvergleich/partien.jsonl
  build/ki-venv/bin/python Training/rules.py build/regelvergleich/partien.jsonl 960018 build/regelvergleich/vergleich.csv
  ```

- Für #23 und #24 liefert `lesson.Choices(view, busy)` erreichbare
  Zonen je freiem Trupp in fester Reihenfolge. Übergib nur die
  `BattleView` der handelnden Seite und bereits gebundene IDs. Auf der
  Spielerseite gilt Stufe 4. Direkte Aufträge, Zugmitglieder, Offiziere
  und Sanitäter bleiben ausgenommen. Hinweise, nächste Ereignisse und
  `LessonResult` gehören weder in die Eingabe noch in die Zielbewertung.
- `Player` gehört immer zu `Human`. `Check` setzt `Regression` voraus.
  Diese Läufe bleiben außerhalb von Training und Modellauswahl.
  `Simulation` setzt eine freigegebene vollständige Herausforderung
  mit mindestens einem freien Trupp und zwei erreichbaren Zielen voraus.
  Der Beispielaufruf für #25 und #26 nutzt die klassische Planung auf
  beiden Seiten. Er trainiert kein Modell.
- Bei „Zwei Abschnitte“ in Version 1 sind 1916 und 10000 bis 10007 für feste Prüfungen
  reserviert. Ab 10008 wiederholt sich die Aufteilung nach 32 Werten.
  Die ersten 24 gehören zum Training, die nächsten vier zur Validierung
  und die letzten vier zum Abschlusstest. Dieselbe Aufstellung bleibt
  über Seiten, Eröffnungen und Gegnerprofile in derselben Teilmenge.
  Der Abschlusstest bleibt bis zur Endauswertung zurückgehalten.
- [`--spielserie 10008`](../Checks/ExerciseDecisions.cs) liefert sechs
  JSON-Zeilen für die freien Varianten des Infanteriemassenangriffs,
  den Wettlauf und den Wegevergleich, jeweils mit beiden Seiten.
  Startwerte 10000–10007 und 1916 bleiben feste Gegenproben, 10008–10031
  dienen dem Training, 10032–10035 der Validierung und 10036–10039 dem
  Abschlusstest. Die Prüfung kontrolliert, dass sich Ausgangslagen
  nicht über die Grenzen hinweg wiederholen. Die Ausgabe enthält
  zulässige Zielpaare beim Start, Wechsel, Schritte ohne Zuweisung,
  beibehaltene Ziele und die erste Ankunft je Trupp. Der klassische
  Planer liefert die Referenz. `ModelDecisions` bleibt in diesem
  Prüflauf null. Für Modellvergleiche `Training/run.py collect --lesson`
  mit Laufverzeichnis, Kennung und `--model` verwenden.
- Die zweite [Übungsserie für #84](KI-Studie.md) verwendet nur für
  `Simulation` die Version 2 und neue Aufstellungen. 11000–11023,
  11024–11027 und 11028–11031 gehören zum Training, zur Validierung
  und zum Abschlusstest. Diese drei Simulationsvarianten bleiben vom
  Übungsheft getrennt.
- Die weiteren Aufgaben dienen Regeltests und dem Zugvergleich. Für den Sichtvergleich
  erhält der Planer dieselbe Beobachtung mit und ohne verborgenen
  Trupp. Für die beiden Linienaufgaben ergänzt nur die Gegenprobe
  freie Trupps und ein terminiertes Ereignis. Ein alter Vorschlag
  braucht beim Einlösen erneut die aktuelle Sitzung und die zulässigen
  Alternativen. [InferenceChecks](../InferenceChecks/Program.cs) prüft
  zusätzlich Abschalten, Gerätewechsel und ungültige Antworten.
- `--uebungslauf` gibt je Seite eine JSON-Zeile mit Startdaten, Karte,
  Regelwerk, Eröffnung, Teilmenge, Zielergebnis und Spielstand aus.
  `State` beschreibt die Übung. `Outcome` bleibt bis zum regulären
  Partieende leer. Die Zählung dieser Läufe bleibt von den 100.000
  vollständigen Partien in #30 getrennt. Im Spiel bleiben
  Modellwahl, klassischer Gegner und F2 unabhängig.

## Einen Befehl hinzufügen

1. Beschreibe Start, erlaubte Teilnehmer, Ziel, Fehlschlag, Abschluss und
   Abbruch. Prüfe vor dem Ersetzen eines bestehenden Auftrags die Gültigkeit
   des neuen. Eine abgebrochene Vorschau darf keinen Auftrag löschen.
   Für Wege per Rechtsklick und den Einzug in ein Haus berücksichtigt
   `FixedSites` alle Felder eigener fester Bauten und das geschützte HQ
   in der Grabenherrschaft. Mobile Trupps können den Weg wieder freigeben.
   Beim Einzug zählt der kürzeste erreichbare Weg der ausgewählten Trupps.
2. Ergänze `OrderKind` und `Battle.Order`. Für mehrstufige Aufträge lässt
   sich `Assignment` erweitern. Eine einfache Zielvorgabe kann allein durch
   `Piece.Target` gebunden sein. Prüfe `Piece.Directed`, wenn du neue
   Zustände einführst. Auch Einzug und gezielte Reparatur zählen.
3. Ein erfolgreicher direkter Befehl beendet die bisherige Reaktion
   (`Response`), Verteilung (`Automatic`) und selbst gewählte Aufgabe
   (`Duty`). Ein Warnsignal darf bestehen bleiben. Der öffentliche Aufruf
   `Battle.Command(..., null)` setzt Halt. Interne Übergänge verwenden
   `ApplyCommand`, wenn sie ein Ziel löschen, ohne Halt zu befehlen.
4. **S und V gelten bis J oder bis zu einem gültigen Folgebefehl.**
   `Release` darf bei gemischten Gruppen keine Märsche oder Patrouillen
   abbrechen. Ein erreichtes Deckungs- oder Einnahmeziel ist von einem
   expliziten V zu unterscheiden. Dafür gibt es `SecuredPosition`.
   `Posting.AfterRetreat` erhält die Sonderregel für T, auch wenn später
   eine Kaserne als Warteort gewählt wird.
5. Verbinde Tastenkürzel, Schaltfläche, Vorschau, Zeigertext und Status
   der Auswahl. Die Liste `Orders` in [OrderBar.cs](../Game/OrderBar.cs)
   verknüpft Beschriftung, Kürzel und Hinweis. [ContextOrders.cs](../Game/ContextOrders.cs)
   ordnet die direkten Befehle und Menüeinträge je Auswahl den Bereichen
   **Allgemein**, **Spezialfähigkeiten** und **Offizier** zu. Ordne M, U,
   Z und T nach `Battle.SelectedGroundPlatoon` ein. Die Zielbuchstaben
   gehören in das Menü des jeweiligen Einnahmebefehls.
   [OrderLayout.cs](../Game/OrderLayout.cs) berechnet die Flächen für
   Zeichnung, Mausklick und Hinweis aus demselben Auswahlstand und der
   Fenstergröße. Halte den unteren Rand bei 130 und die Seitenleiste bei
   176 logischen Pixeln. Prüfe Beschriftungen, Menüs und Mischgruppen
   mit [ControlsCheck.cs](../Game/ControlsCheck.cs) und
   [ExerciseCheck.cs](../Game/ExerciseCheck.cs) bei 1024 × 640 und im Vollbild.
   [CommandCursor.cs](../Game/CommandCursor.cs) und der Rechtsklick verwenden
   dieselbe Zielzelle und [PlanCommand](../Core/CommandTarget.cs). Die Vorschau
   sieht nur die eigene `BattleView` und verändert keine Aufträge.
   Prüfe Mischgruppen, den Abbruch und die erneute Zielprüfung beim Klick.
   Gruppenzuordnungen und Auswahl bleiben in
   [Groups.cs](../Core/Groups.cs) und [Session.cs](../Core/Session.cs).
   Aktualisiere [Tasten.txt](../Game/Tasten.txt) für die F1-Hilfe und
   erzeuge die Druckfassung mit `python3 docs/tasten.py` und ReportLab.
   Prüfe Mindestgröße, F1, F2, Neustart und einen ungültigen Gegenbefehl.

## Gemeinsame Wege

`ReservePlaces` erfasst Ziele eigener Trupps, auch die beiden Enden
einer Patrouille. `HoldsPlace` kennzeichnet die Plätze, vor denen ein
ausdrücklicher Marsch auf einem Nachbarfeld warten soll. `Piece.WaitFor`
behält dabei das ursprüngliche Ziel. `Target` zeigt während des Anmarschs
auf den Warteplatz. Ein neuer Auftrag löst die Bindung in `ApplyCommand`.

`Battle.Move` führt begonnene Durchgänge fort und sammelt die nächsten
Schritte der übrigen Einheiten.
`MoveColumn` entscheidet bei Konkurrenz nach Befehlsvorrang, Wartebeginn
und ID. Die Wegsuche darf einen vorübergehend belegten Durchgang einplanen.
Vor jedem Schritt gelten die tatsächliche Belegung, die Eckregel und die
reguläre Schrittzeit. Tauschen und Platzmachen sind nur zwischen eigenen
Trupps möglich. Verborgen gebliebene Gegner und deren Pläne bleiben aus
der Vorschau und der Auftragsvergabe ausgeschlossen.

`StartPassage` prüft für eigene Fußtrupps den Weg über besetzte Felder
bis zum ersten freien Feld. `TroopPassage` reserviert diesen Ausgang, die
Zwischenfelder und die benötigten diagonalen Ecken auch gegenüber Bau
und Ausbildung. Mehrere Trupps dürfen dasselbe Feld passieren, wenn jeder
einen eigenen Ausgang hat. `ContinuePassages` geht pro fälligem Schritt
ein Feld weiter, auch nach Halt oder Befehlswechsel. Der Verteidiger
bleibt stehen. Prüfe mit `--marsch` auch Gegenverkehr und geschützte Ziele.

`FightOnMarch` prüft Sicht und Waffenreichweite vor dem Schritt zu
`Target` oder `Station`. Vor der Wegsuche steht für alle Trupps in
`FightingOnMarch` fest, wer zum Kampf anhält. Nachfolgende Trupps können
um sie herumgehen. Beim Grabenangriff warten sie am zugeteilten Zugang.
Das Gefecht läuft über `ResolveCombat`. Auftrag und Schusstakt bleiben
erhalten. Prüfe Rückzug, Artillerie und den Übergang zum Nahkampf mit
`--marsch` und dem Standardlauf.

## Grabenangriff

`AssaultSelection` trennt je Zug die Offiziersauswahl oder den ganzen
Zug von Einzelaufträgen. Der Linksklick übergibt das Grabenfeld. Ohne
Ziel wählt `G` die nächste erreichbare Linie. `Umschalt + G` übergibt
alle Zugführer. Die Feueraufträge der Artillerie bleiben getrennt.

Einzelne Sturmtrupps erhalten einen `TrenchOrder`. Bei `Mission.Assault`
weist der Offizier den freien Mitgliedern über `Station` die Einstiege,
Suchziele und Feuerstellungen zu. Beide Wege nutzen `AssaultPlace`,
`MatchTrenchPositions` und `AssaultPath`. Gegen ein sichtbares MG
setzt der Offizier eine Sicherung über `MarchContact` ein. Damit greifen
die Zielpriorität aus `ResolveCombat` und die Ausnahme für den Hauptteil
aus `PassContact`.

`TrenchSweep` speichert am Zugauftrag die verbundene Linie und die noch
zu prüfenden Felder. Für die Suche zählen eigene Beobachter im Graben
und die sichtbaren Kontakte der Seite. Ein neuer Verteidiger öffnet
sein Feld wieder. Ein Ersatzoffizier übernimmt die Suche. Der Rückzug
ersetzt sie und beendet auch den Einsatz am MG. Der Gesamtrückzug
löscht den Suchauftrag auch ohne Offizier.

## Hinterhalt

`Battle.AmbushSites` ermittelt aus der eigenen `BattleView` für Vorschau
und Befehl denselben Trupp je Ziel. `Board.CostsTo` sammelt die Wegkosten
in einer Suche je Trupp. Ein Haus ist nur als Ziel oder Ausgangspunkt
begehbar. Bei gleichen Kosten gewinnt die kleinere Trupp-ID.

Während des Anmarschs bleibt `Target` gesetzt. Am Ziel beginnt der
Spielkern nach der Bewegung mit der Sichtprüfung. Zwölf unbeobachtete
Schritte schalten `Piece.Concealed` ein. Die Tarnung filtert Kontakte
und direkte Zielwahl. Die tatsächliche Belegung zählt weiterhin für
Kollisionen und Flächenschaden. Für die Auslösung verwenden Anzeige und
Simulation `AmbushFields`. Der einmalige Angriff hat einen eigenen
Zufallsstrom und geht in die gemeinsame Schadensliste ein.
`AfterAmbush` ist ein Haltebefehl mit Zeitstempel für die kurze Meldung.

Nur `BattlePlanner.Play` ruft `PlanAmbush` auf. Die Auswahl liest die
eigene `BattleView` und berücksichtigt die im selben Durchlauf bereits
vergebenen Aufgaben. Ein Trupp auf einem Zielfeld oder auf dem Weg zu
einer noch zu erobernden Zone bleibt bei seiner Aufgabe. Dasselbe gilt
für Zugmitglieder und Aufträge an beiden Hauptquartieren.

Für jede gesicherte Zone schätzt `AmbushPlan.Choose` den Zugang aus den
letzten sechs Wegfeldern eines nahen sichtbaren Kontakts zur Zonenmitte.
Fehlt ein solcher Kontakt, dient das bekannte gegnerische HQ als Start.
Jedes benachbarte Zonenfeld zählt sechs, jedes Wegfeld vier gerade
Schritte. Davon gehen die tatsächlichen Wegkosten des Trupps ab.
`Battle.AmbushCosts` teilt die Regeln für Belegung und Reservierungen
mit der Spielervorschau. Das Wegbudget entspricht auf Leicht, Normal
und Schwer vier, sechs und acht geraden Schritten.

Die KI erteilt den normalen Befehl `OrderKind.Ambush`. Sie merkt sich pro
Partie und Seite höchstens einen Plan. Ab Auftragserteilung hat der Trupp
zwölf Spielsekunden für Weg und Tarnung, insgesamt höchstens 32 Sekunden.
Ein neuer Versuch ist frühestens 48 Sekunden nach dem letzten Befehl
möglich. Die Grenzen gelten nur für die KI. Die [Planungsprüfung](../Checks/AmbushPlanner.cs)
deckt auch blockierte Ziele, Beobachtung, den Vorrang anderer Aufgaben
und Eröffnungen mit den regulären Starttrupps ab.

## Produktion und Bewegung

Die [Seitenleiste](../Game/CommandPanel.cs) zeigt Gruppen, je eine Zeile
pro Zug, das eigene HQ sowie Kasernen und Waffenfabriken. Fehlt eine
Kaserne oder Waffenfabrik, öffnet ein Klick die Bauvorschau. Die Anzeige
für die laufende Einheit verwendet in beiden Leisten `Progress` aus
[TrainingPanel.cs](../Game/TrainingPanel.cs). Sie folgt `view.Tick` und
`ReadyAt` und braucht keinen eigenen Timer. `--abnahme` prüft den Wechsel
zwischen Gebäuden und zählt die Neuzeichnungen bei laufender Produktion.
Mit `--benchmark --front --vergleich --hudtest` lässt sich die Zeichenlast
im Gefecht messen.

Für die kleinen Truppsymbole zeichnet [Emblems.cs](../Game/Emblems.cs)
jede mobile Einheit und den Ballon einmal pro Partie in beiden Farben
in eine gemeinsame Textur. Bei Bewegung ändern sich die Position und der
Lebensbalken. Neue Symbole brauchen eine freie Pixelreihe an jedem Rand
für die Filterung. Der Benchmark liest die Textur vor der Zeitmessung aus
und prüft die Ränder und beide Farben mit `CheckBadges`.

Das [Baumenü](../Game/BuildMenu.cs) öffnet sich neben der Gebäudezeile.
`BuildMenuLayout` liefert die Flächen für Darstellung und Eingabe.
`OnMap` spart auch den schmalen Übergang zwischen Zeile und Menü aus.
Für die Platzierung verschwindet das Menü. Ein Doppelklick auf die
Baukarte darf keinen Bau unter der verschwundenen Karte auslösen.
Der Schließknopf lässt die Auswahl und die Warteschlange bestehen.
Die Baukarten kommen aus `Roster.Construction`. Die Gebäudeauswahl
begrenzt Karten und Kurztasten. Der Spielkern prüft
Gebäudetyp, Besitz und Fertigstellung zusätzlich. Die direkte Bestellung
beim Offizier nutzt weiterhin die Kasernen. Für jedes Geschütz prüft
`DeployGun` die freien Felder vor dem Tor. Die Fahrwege schließen
`Scenario.RoughGround` auch an diagonalen Ecken aus. Ein Rechtsklick in
`Session.Command` verlegt die Geschütze. Nur ein `FireOrder` kann im Stand
einen Schuss auslösen. `InTransit` sperrt auch den Bauradius bis zum Ende
des letzten Schritts. Das gilt bereits während der animierten Ausfahrt.

`Flight.Field` bleibt vom Bau bis zum Verlust derselbe Platz. Kontakte
enthalten diese Zuordnung nicht. `BattleView.Aircraft` erfasst bei der
eigenen Seite auch Maschinen im Bau und im Flug. `ConstructionPath`
liefert für die Vorschau und den Auftrag dieselben kantenzusammenhängenden
Felder. Vor jedem Baubeginn prüft `StartSection` die Belegung, das Gebiet
und den Nachschub erneut. Jede Seite sieht nur ihre eigene Warteschlange.

## Feueraufträge

`Battle.AssignFire` übernimmt nur die Stellungen, für die nach der Prüfung
mit `CanBombard` mindestens ein Zielfeld bleibt. Bei der Zielwahl
entfallen Häuser mit eigener Besatzung. Die Zielvorschau und der
Spielkern verwenden dieselbe Rasterlinie einschließlich der Endpunkte.
`FireOrder.Mode` unterscheidet Dauerfeuer, Trommelfeuer und Sperrfeuer.
Alle drei teilen sich den Stoppbefehl. Die zufällige Feldwahl beim
Sperrfeuer hat einen eigenen, aus dem Startwert abgeleiteten Zufallsstrom.

`Scheduled` setzt den Beginn des Auftrags. Erst ein tatsächlicher Schuss
ändert `FireAt`. Bei einem Zielwechsel mit denselben Teilnehmern bleiben
die Termine erhalten. Bei Verlust oder Teilstopp berechnet der Kern die
Abstände vor dem nächsten Kampfschritt neu. Die kürzeren Perioden von
5 und 10 Schritten teilen die längeren ohne Rest. Prüfe diese Annahme,
wenn sich die Werte ändern. Die kleinste Zeitstufe ist eine Viertelsekunde.
Bei mehr Schüssen als Zeitschritten sind Gleichstände unvermeidbar.

`FireReadyGuns` berücksichtigt zuerst den frühesten fälligen Schuss,
dann den am längsten zurückliegenden Abschuss und die ID. Erst wenn
`SpendAmmunition` den Klassenpreis aus `Stats.AmmunitionCost` abbuchen
kann, wählt `Barrage` das Feld und löst den Schuss aus. So bleiben bei
Mangel auch der Zielindex und die Zufallsfolge erhalten.

Nach Kampf und Besitzwechsel liefert `DeliverAmmunition` alle 120 Schritte
an beide Seiten. Überfällige Gruppen werden ab dem nächsten Schritt
wieder gestaffelt. `BattleView` zeigt nur den eigenen Vorrat.
`ReserveSeconds` schätzt die Reichdauer aus der Auswahl und den laufenden
Aufträgen bei voller Feuergeschwindigkeit ohne weitere Lieferungen.
`UnlimitedSupply` gilt in der freien Übung auch für Artilleriemunition.
Die [Spielwerte](Spielhandbuch.md#artilleriemunition) gelten ebenso für die KI.

`BattleView.Shots` liefert die sichtbaren Positionen zwischen zwei
Spielschritten. Die Zeit bis zum Einschlag und dessen Ort stammen aus
dem laufenden Spiel. Das Fluglicht aus `Effects.glb` bewegt sich auf
einem für die Draufsicht gezeichneten Bogen. Prüfe den vollständigen
Flug mit `--benchmark --explosion --aufnahme="$ausgabe/bilder"`.
Setze `ausgabe` für den macOS-Export auf einen Ordner im App-Container,
etwa `$HOME/Library/Containers/org.redoubt.game/Data/Pruefungen`.

## Züge und Sanitätsdienst

- [Zugvorlagen](../Core/PlatoonPlans.cs) speichern das Soll für bis zu
  zwölf Trupps. Die Kaserne hält pro geplantem Offizier einen eigenen
  Auftrag. Erst nach dem Entfernen dieses Auftrags aus der Warteschlange
  darf derselbe Standort weitere Trupps für den neuen Zug ausbilden.
  `PreviewPlatoon` rechnet Mitglieder und laufende Bestellungen an.
  `FillPlatoon` prüft die tatsächliche Belegung, Sicht und Erreichbarkeit
  bei der Übernahme erneut. `NewSlots` zählt nur die bestellten Trupps,
  die das bisherige Soll erweitern. Ein kleineres Soll nach Verlusten
  lässt bei reinen Ersatzbestellungen den Wert null.
- [Führungswechsel](../Core/Succession.cs) prüft einmal pro Spielsekunde
  führungslose Züge ohne Ersatz. `RefreshOffers` aktualisiert die
  Vorschläge beim Öffnen des Dialogs auch ohne Spielschritt.
  `AcceptOffer` prüft die Wahl erneut und aktualisiert konkurrierende
  Vorschläge. Automatische Wechsel erfolgen nur im Spielschritt.
  Ein freier Offizier im Übergaberadius braucht auch unter Beschuss
  einen örtlichen Weg zu den Überlebenden. Für einen Anmarsch gilt
  weiterhin die Prüfung auf bekannte Gefahren.
  Beim Zusammenlegen zählt die gleiche Platzprüfung wie beim manuellen
  Unterstellen. Nach jeder automatischen Übernahme muss der folgende
  Zug die aktualisierte Lage sehen.
- Der [Planer](../Game/PlatoonPlanner.cs) hält die Spielzeit während der
  Eingabe an. Eigene Vorlagen und die Vorgabe für den Führungswechsel
  liegen in `user://zugvorlagen.cfg`. Prüfläufe verwenden eigene Daten.
  `--zuege` prüft den Spielkern, `--abnahme` den Planer und `--spiele`
  die Übergabe im Übungsheft.
- `Battle.Enlist` prüft die komplette Auswahl. Ein Zug besteht aus einem
  Offizier und bis zu zwölf weiteren Einheiten. `GroupFor` vergibt für
  alle Wege der Zugbildung die kleinste freie Nummer von 1 bis 10 je Seite.
  Auch führungslose Züge behalten ihre Nummer. Vor der Wiedervergabe
  löst `RemovePlatoon` die Bestellungen aus dem alten Zug. Dauer und
  Kosten bleiben erhalten. Die Ziffer 0 wählt mit Z den zehnten Zug.
  Erst das Loslassen eines einzeln gedrückten Z löst die Einnahme aus.
- `TrainForOfficer` verwendet dieselbe Warteschlange wie `Reinforce`.
  `Batch.NewSlots` zählt den Teil am Ende der Bestellung, der das Soll
  erhöht. Zuerst wird Ersatz ausgeliefert. Ein Storno beginnt am Ende.
  Beim Verlust der Kaserne entfallen nur die noch offenen neuen Plätze.
- `ArrangeDefence` plant innerhalb des festen Kreises um `Order.Goal`.
  Es gelten die bekannten Hindernisse aus der eigenen `BattleView`.
  `DefenceHouse` kennzeichnet bei Zugmitgliedern einen vorübergehenden
  Aufenthalt zur Gebietsverteidigung, nach D oder einer Schutzreaktion.
  Gezieltes Besetzen und Hinterhalt binden das Mitglied weiter.
  Die Routenvorschau nutzt dieselbe Türregel wie der Bewegungsschritt.
  Reserviere erreichbare Deckung vor der Vergabe freier Plätze. Für
  Standortwahl, Bewegung und Vorschau gilt derselbe Kreis. Ein Umweg
  außerhalb würde den Wiederanschluss auslösen und den Platz freigeben.
  Bei kreuzenden Wegen berücksichtigt jeder Trupp die bereits ausgeführten
  Schritte der eigenen Seite. Ohne freie Deckung bleiben ausreichend
  getrennte Trupps an Ort und Stelle, sofern die Zone gesichert ist.
- `ProtectedFrom` prüft die Deckung pro direktem Angriff vor `Hit`. Der
  eigene Zufallsstrom lässt Flächeneffekte und Sanitätskontakte unabhängig.
  Auf der Karte zählt der Abstand zwischen den Zellmitten. Zwei Felder
  im Graben reichen für den zusätzlichen Schutz noch nicht aus.
- Nur die manuelle Bajonettwahl wird am Trupp gespeichert. Die Automatik
  ergibt sich aus Grabenfeld, Sturmauftrag oder aktivierter Tarnung. Verwende
  im HUD `BattleView.BayonetActive`. Für Schüsse gibt es einen getrennten
  Zufallsstrom. Nahkampfverluste gehen vor der Granatenprüfung in dieselbe
  Schadensliste wie alle anderen Verluste des Schritts.
- `SelectedPlatoon` erkennt den Offizier allein oder genau den ganzen Zug.
  Für M, U, Z und T verwenden Befehlsleiste, Spielkern und Übungsauswertung
  `PlatoonOrder.MissionFor` und `SelectedGroundPlatoon`. Bei T erhalten auch
  ausgewählte Flugzeuge ihren Rückflug. Der Rechtsklick bleibt kontextabhängig
  und wird in `PlanCommand` aufgelöst.
- [Einzelauftrag vor Zugauftrag vor örtlicher Unterstützung vor freier
  Zielwahl](Taktik.md#wenn-zwei-aufträge-zusammentreffen). `CanFollowPlatoon`
  prüft persönliche Bindungen. Beim Verteilen der Posten wartet `Available`
  zusätzlich eine örtliche Reaktion ab. Der einmalige Rückzug muss diese
  Mitglieder sofort erreichen. Eine automatische Reparatur weicht dem
  Abmarsch und der Verteidigung des Postens. Prüfe beides mit
  [OrderPriority.cs](../Checks/OrderPriority.cs) und `--zuege`.
  [Umschalt + T](../Core/Retreat.cs) erteilt allen einsatzbereiten
  Fußtrupps der Spielseite einen direkten Befehl. Die Auswahl bleibt
  unverändert. `WithdrawPlatoon` koordiniert jeden Zug einzeln.
  `Platoon.Guard` hält die Sicherung und die Ausgangsfelder der
  absetzenden Trupps fest. `FightOnMarch` unterbricht nur die Bewegung,
  damit die Rückzugsziele reserviert bleiben. `ChoosePost` legt beim
  Rückzugsbefehl und beim späteren Nachrücken die Plätze nach denselben
  Regeln fest. `RetreatToPost` reserviert das Ziel während des Marsches.
  `RetreatPath` gilt für Bewegung und Vorschau. `ReturnToLine` vergibt
  Grabenplätze zuerst an Infanterie, Scharfschützen und Flammenwerfer,
  danach an Offiziere, Sanitäter und Pioniere. Alle nutzen auch die
  hinteren Gräben. Erst danach sucht [ReservePosition](../Core/RetreatCover.cs)
  freie Bunker, Trichter und stehende Häuser nach Abstand zum eigenen
  Graben. Fehlt jede Deckung, hält der Trupp die Stellung im Liegen.
  `ReservedBunker` zählt Anmarsch, Rückzugsreserve und vorübergehenden
  Schutz bei Beschuss zusammen. Nur der Schutz bei Beschuss läuft nach
  zehn Sekunden ab. Prüfe auch während des Marsches, ob eine Reservierung
  durch einen Verlust frei wird. [RetreatCover.cs](../Checks/RetreatCover.cs)
  prüft das Nachrücken, den Durchgang zur Haustür und den Einsturz von
  Gebäuden und Bunkern. `MedicPost` sichert den Platz während der
  automatischen Versorgung. Prüfe Platzwahl, Wechsel der
  Sicherung, Einschläge und Zugsicht mit [Retreat.cs](../Checks/Retreat.cs).
  Der Zug besitzt einen Auftrag, jedes Mitglied ein
  eigenes Feld in `Station`. Das lässt `Target` und `Assignment` für
  Einzelbefehle frei. Bei Führungsverlust entfallen die Zugziele der
  Mitglieder. Der Zug selbst behält seinen letzten Auftrag für die Übergabe.
- Beim Infanteriemassenangriff in Serre zählen ab Version 3 je zwölf
  Trupps und ein Offizier zum Zug. Die früheren Aufstellungen für
  Version 1 und die Trainingsvarianten der Version 2 behalten ihre Größe.
- Wiederanschluss und Vorschau verwenden `FormationRoute`. Die Suche
  beschränkt jeden Schritt anhand der eigenen `BattleView`. Bei einem
  gesperrten Weg darf kein zweiter Versuch diese Beschränkung aufheben.
  Ein Ersatzoffizier schließt zu einem überlebenden Mitglied auf.
- `PlanContact` bewertet die eigene Sicht vor dem Verteilen der Zugplätze.
  `Platoon.Contact` enthält den Gegner eines Umwegs oder einer Sicherung.
  Eine leere Mitgliederliste steht für den Umweg. `Returning` bleibt bis
  zum Wiederanschluss getrennt, damit ein weiterer Umweg möglich bleibt.
  `PassContact` hebt den Marschhalt nur für den zugewiesenen Gegner auf.
  Die Sicherung setzt keinen persönlichen Angriffsbefehl. Entferne
  Mitglieder nach einem gültigen Einzelbefehl, Verlust oder Herauslösen
  mit `LeaveDetail`. Persönliche Befehle und Zugzugehörigkeit bleiben
  voneinander unabhängig.
- [ArrangeBound](../Core/Bounding.cs) führt den ausdrücklichen Befehl
  `MarchTactic.Bounding` und die Entscheidung `MarchAction.Bounding`
  mit derselben Formation aus. Nach der Rückkehr einer etwaigen
  Sicherung bilden mindestens vier freie Kampftrupps zwei Gruppen.
  `Platoon.Bound` hält die beiden ID-Listen,
  den Beginn, die Nummer und die beiden Bezugspunkte des Sprungs fest.
  Der vordere Bezugspunkt liegt zwei Schritte auf der Route zum Ziel.
  Die erste Aufteilung folgt der seitlichen Lage der Trupps. Die Seite
  mit mehr schussbereiten Trupps sichert zuerst.
- Die vorgehende Gruppe erhält erst dann neue `Station`-Felder, wenn
  für alle verschiedene erreichbare Plätze gefunden sind. Die Mitte
  bleibt für den Offizier frei. `BoundStep` begrenzt Wegsuche und
  Vorschau auf sechs Felder um den hinteren Bezugspunkt und schließt
  Gräben und angekündigte Einschläge aus. Die stehende Gruppe behält
  ihre Plätze und die normale Zielwahl. `PassContact` gilt hier nicht.
- Erst nach Ankunft der vorgehenden Gruppe und des Offiziers tauscht
  `ArrangeBound` die Rollen. Bleibt ein Sprung acht Sekunden lang
  unvollständig, fällt der Zug auf die normale Formation zurück und
  prüft frühestens drei Sekunden später einen neuen Sprung. Einzelbefehle,
  Führungsverlust und Herauslösen beenden einen betroffenen Sprung sofort.
  Bei Annäherung an eine Kontrollzone übernimmt wieder die Zielwache.
- `PrepareAid` reserviert Patienten vor der Bewegung. `Heal` kontrolliert
  die tatsächliche Entfernung danach. Die Entscheidung je Sichtkontakt
  und der kosmetische Rang verbrauchen keine Zufallswerte der bestehenden
  Gefechtsregeln. Der Schutz bei der Zielwahl hat keine Wirkung auf
  bereits ausgelösten Flächenschaden.
- **Schnittstelle zum Training.** Für #24 bis #26 bleiben zulässige
  Entscheidungen, Simulation und Beobachtung in C# reproduzierbar.
  `Strategy.CanDirect` schließt gebundene Trupps und freie Unterstützer
  aus der allgemeinen Zielvergabe aus. [Policy](../Inference/Policy.cs)
  hängt an der aktuellen Partie. Bei Neustart, Kartenwechsel oder neuer
  Variante die Bindung wechseln. `PlanTargets` verwirft veraltete Antworten
  anhand von Schritt, Revision, Auftrag und Sicht. Die Auswertung läuft
  synchron im Planungstakt. Das Bildtempo entscheidet nie über das Ziel.
  Die [Prüfung im Export](KI-Training.md#modell-im-spiel-prüfen) muss
  auch ohne Modell funktionieren. Für #30 beide Teilnehmer mit derselben
  Spielregel und demselben Startwert messen.

### Entscheidung bei Feindkontakt

`AssessContact` ermittelt aus der eigenen Sicht, welche Handlungen
zulässig sind. Ein freier Weg erlaubt den Weitermarsch. Bei Gefahr
für die Route kommt ein Umweg infrage. Liegen bereits Zugmitglieder
in gegnerischer Reichweite, prüft der Offizier stattdessen eine
Sicherung. Die Obergrenzen von drei bzw. sieben zusätzlichen Schritten,
die Mindeststärke, die freie Rückroute und die Sperre einer zweiten
Sicherung gelten vor der Bewertung. Bei mehreren Gegnern, unmittelbar
am Ziel oder bei einem gefährdeten Offizier entfällt die Sicherung.

[`MarchDecision.Compare`](../Core/MarchDecision.cs) vergleicht den
gemeinsamen Kampf mit der zulässigen Alternative. Die kleinere Punktzahl
gewinnt. Bei Gleichstand darf der gesamte Zug ausweichen, eine Aufteilung
unterbleibt. Die Werte dienen dem Spielabgleich.

Für `Flexible` und `Objective` prüft der Offizier bei einem vorgesehenen
Kampfhalt mit oder ohne Deckung zusätzlich einen ersten Sprung. Solange
ein Umweg, eine Sicherung oder deren Rückkehr läuft, entfällt der Sprung.
Die direkte Route muss noch mindestens fünf Schritte lang sein. Bei
Einnahmen bleibt der Bereich von sechs Feldern um die Zone der Zielwache
vorbehalten. Mindestens ein sichtbarer Gegner muss einen der nächsten
zwölf Wegschritte bedrohen. Dafür zählt die Sicht der ganzen Seite.
Der Führungsradius für die eigenen Trupps bleibt bei sechs Feldern.
Eine reine Flankengefahr löst keinen Sprung aus.

`ArrangeBound` sucht die tatsächlichen Plätze und Wege zunächst ohne
Reservierungen zu verändern. Muss auch nur ein Trupp voraussichtlich
länger als acht Sekunden gehen, entfällt der Vorschlag. `BoundEstimate`
enthält die Zahl der Gegner am Weg, die Gefährdung des Ziels, gedeckte
Plätze und die Wartezeit. Letztere ist die zusätzliche Zeit bis zur
Ankunft des langsamsten Trupps gegenüber zwei direkten Schritten des
Offiziers. `CompareBound` verlangt einen kleineren Aufwand als beim
Kampfhalt. Das Zugmenü zeigt die Wahl und die günstigste Alternative.

| Möglichkeit | Aufwand |
| --- | --- |
| Gemeinsam kämpfen oder Deckung bevorzugen | 10 Grundpunkte plus gegnerische Feuerkraft, 3 für gegnerische Deckung, bis zu 4 Punkte Abzug für eigene Überlegenheit. Auftragsorientiert erhöht die Kosten des Kampfhalts um 6, eine dringende Einnahme um weitere 8. |
| Umgehen | Ein Punkt je zusätzlichem Zeitschritt gegenüber dem direkten Weg. Beide Wege verwenden `ArrivalTicks` einschließlich Gelände und Diagonalen. |
| Binden | Umwegkosten plus 3 je Trupp, 2 je fehlendem kampffähigen Trupp bis acht, 4 je unersetztem Ausfall, 1 je vier fehlenden Prozentpunkten mittlerer Gesundheit, 6 bei höchstens acht Wegschritten zum Ziel, 10 für gegnerische Deckung und die halbe längste Rückwegzeit in Schritten. Hinzu kommt das Risiko der gewählten Trupps, abzüglich 2 je gedecktem Standort. |
| Überschlagend | 12 Grundpunkte plus halbe Wartezeit in Schritten, 4 je Ausfall, 1 je vier fehlenden Prozentpunkten Gesundheit, 2 je fehlendem Kampftrupp bis sechs. 10 zusätzlich, wenn der Zug bereits alle Gegner am Weg bekämpfen kann. Auftragsorientiert kommen 10 hinzu, bei einer eiligen Einnahme weitere 18. Abzüge von 2 je gedecktem Platz (höchstens 4), 6 für ein verteidigtes Ziel und 4 je weiterem Gegner auf der Route (höchstens 8). Mindestens 1 Punkt. |

`BoundEstimate.Engaged` setzt für jeden sichtbaren Gegner, der die
betrachtete Strecke bedroht, mindestens einen freien, einsatzbereiten
Kampftrupp im Führungsradius mit Reichweite und freier Sicht voraus.
Ein einzelner erreichbarer Posten genügt bei mehreren Gegnern nicht.
Die Vorgaben **Geschlossen** und **Überschlagend** umgehen diese Wertung.

Bei **Flexibel** und **Auftragsorientiert** prüft `PlanContact` auch
laufende Umwege und Sicherungen. Für einen zweiten Gegner zählt der
tatsächliche Weg des Offiziers aus `FormationRoute`. Bei blockierter
Bewegung dient die geplante Route um den ersten Kontakt als Ersatz.
Bedroht der zweite Gegner den Weg, endet der Umweg oder die Sicherung
kehrt zurück. `AssessContact` berücksichtigt dabei beide Wege. Bei
mehreren Kontakten hat der Gegner am Ziel für die Eskorte Vorrang,
außer bei unmittelbarer Gefahr von vorn. Beim gemeinsamen Kampf vor
einem verteidigten Ziel wartet der Offizier auch bei schrägem Anmarsch.
Nach der Zielwache darf ein weiterer freier, kampffähiger Trupp zuerst
einen Platz in der Formation wählen. Plätze außerhalb der Reichweite
zum Posten kosten ihn 24 zusätzliche Punkte. Diese Hilfe bei der
Platzwahl entfällt bei einer eiligen Einnahme und während einer Sicherung.

Bei zurückkehrender Sicherung kann `Regroup` den Offizier vor einer
bedrohten Strecke warten lassen. Voraussetzung sind mehr als vier
Wegschritte, ein sicherer Standort und mehrere Gegner oder ein
verteidigtes Ziel. Eine dringende Einnahme hat Vorrang. `WaitUntil`
gehört zur zurückkehrenden Sicherung. Die Frist beginnt pro Sicherung
nur einmal. Sie beträgt fünf Sekunden bei **Flexibel** und drei bei
**Auftragsorientiert**. Während der Rückkehr darf der Offizier keine
zweite Sicherung abstellen.

Während des Sprungs hält `ReviewBound` die Rollen fest. Eine unmittelbare
Gefahr für den Offizier oder seinen Platz sowie ein angekündigter
Einschlag auf die Gruppe oder ihre Plätze brechen den automatischen
Sprung ab. Bei Ankunft prüft der Offizier erneut alle Möglichkeiten.
Für die Ablösung berechnet `ArrangeBound` Plätze, Wege, Verzögerung
und Aufwand neu. Hier zählt der Weg des Offiziers bis zur bisherigen
vorderen Linie. Erst nach der Entscheidung tauschen die Gruppen ihre
Rollen. Bei freiem Weg sichert der Zug noch eine Sekunde ab
(`MarchBound.ClearSince`). Ein neuer Kontakt beendet diese Wartezeit.
Auftrag und `Platoon.Tactic` überdauern die Wechsel.

Feuerkraft ist die mit der Restgesundheit gewichtete Waffenleistung je
Spielsekunde. Ab der Leistung von sieben gesunden Infanterietrupps
sinkt der Aufwand für den Kampf pro weiterem vollen Infanterietrupp um
einen Punkt. Die Reserve umfasst einsatzfähige Kampftrupps im
Führungsradius. Neue Ausbildungsplätze zählen nicht als Ausfälle.
`ScreenCandidates` prüft den Weg zum ersten sicheren Wegpunkt des
Offiziers. Je zehn fehlende Prozentpunkte Gesundheit erhöhen das Risiko
um einen Punkt. Pioniere erhalten sieben Zusatzpunkte, Scharfschützen
ohne Deckung oder in gegnerischer Reichweite fünf. Die Auswahl bewertet
je Trupp das Risiko, die halbe Rückwegzeit und den Deckungsabzug.
Bei gleichem Wert hat Infanterie Vorrang, danach die kleinere ID.
Eine begonnene Sicherung behält ihre Besetzung. Neue Gefahr kann sie
beenden. Der tatsächliche Rückweg richtet sich immer nach dem Offizier.

`Platoon.Decision` speichert die Bewertung zum Entscheidungszeitpunkt.
Sie ist nur der eigenen Seite zugänglich. Die unveränderliche
`MarchSituation` enthält keine Trupp-IDs, Gegenspielerbefehle oder
Verweise auf die Simulation. `--zugtaktik --entscheidungen` gibt bei
geänderter Bewertung und bei jeder automatischen Ablösung eine JSON-Zeile
mit Übung, Sprungnummer, Lage, Wahl, ggf. Alternative und Grund aus.
Für spätere Lernversuche die Eingabedaten von Ergebnis,
Grund, Seitenkennung und Übungsaufstellung getrennt halten. Die
Modellübergabe der freien Trupps bleibt unverändert.

## Autonomie und Gegner trennen

- Die Stufen sind aufsteigend geordnet. Die Seitenvorgabe gilt auch für
  Neuzugänge. `SetAutonomy` ohne Auswahl ändert die Vorgabe. Bei einer
  Auswahl entfernt die Stufe `null` nur deren Ausnahmen. `Session.Restart`
  übernimmt die Vorgabe und löst die Bindung an alte Trupp-IDs.
- Bauvorschau und Bau verwenden `Scenario.DefaultRally`. Erst beim
  Ausrücken liest `Deploy` die aktuelle Wahl der Kaserne (`Piece.Rally`).
  Bei örtlicher Verteidigung speichert `Posting.DefendAt` den Ort unabhängig
  vom Fortbestand der Kaserne. Halte Platzsuche, Bewegung, Ausweichweg und
  Wegvorschau mit `Posting.RouteLimit` im selben Bereich. Prüfe bei engen
  Ausgängen auch die Zwischenschritte einer Zehnerbestellung. Pioniere
  und die Anschlussverteilung nach T behalten ihre bisherigen Regeln.
- Nur freie eigene Bodentrupps der höchsten Stufe dürfen delegierte Ziele
  erhalten. Prüfe `Strategy.CanDirect`. Hausbesatzungen, Rückzugsposten,
  Reparaturen und direkte Aufträge bleiben geschützt. Eine Herabstufung
  beendet entfallene automatische Aufgaben. Die Haltungswahl ist unabhängig.
- `Strategy` erhält ausschließlich eine `BattleView`. Mit `delegated=true`
  sind Zonen und Schutz des eigenen HQ erlaubt. **Bauen und Ausbilden
  bleiben beim Menschen.** Nur die Gegenseite nutzt `BattlePlanner.Play`
  für Wirtschaft, weitere Einheitenarten und den Angriff auf das HQ.
- Neue private Felder in `Piece` in `Battle.Observe` bei Kontakten entfernen.
  Bereits ausgegebene Ansichten dürfen sich nach einem Schritt nicht
  verändern. Kontrollstatus, Punkte und HQs sind öffentlich. Ein versteckter
  Trupp darf allein durch seine Anwesenheit keine Kaufentscheidung ändern.
  Vergleiche dafür zwei äußerlich gleiche Situationen mit unterschiedlichem
  verborgenem Zustand. Sichere Gleichstände durch eine feste Reihenfolge.
- Für reproduzierbare Vergleiche wählt das niedrigste Bit des Startwerts
  die Eröffnung für beide Seiten (`EarlySpecialists`). Diese Wahl verbraucht
  keine Zufallszahlen aus der Simulation. Prüfe beide Varianten, bevor du
  aus einem Einzelergebnis Rückschlüsse auf die Schwierigkeit ziehst.

## Ein Ziel oder eine Karte ergänzen

Für eine reine Übungskarte wie [La Boisselle](../Core/LaBoisselle.cs)
ergänze `Somme.PracticeMaps`, die Ortswahl und die Vorschau in
[Lobby.cs](../Game/Lobby.cs). `Somme.Maps` und `Somme.TrenchMaps`
bestimmen die regulären Gefechte und die Vergleichsreihen aus #30.
Das Heft verwendet für Übungsvarianten desselben Orts die Vorschau
der Grundkarte. [Longueval und Serre](../Core/PracticeMaps.cs)
verwenden `p` für einen Weg mit den normalen Straßenzeiten. Die
Mittellinien entstehen aus den benachbarten Wegfeldern. Bei Longueval
beschreibt `ClosePassage` für den Zeitvergleich eine neue Instanz,
bei Serre ergänzt `WithObjectives` die drei Grabenabschnitte.
Aufstellung, Schäden durch Übungsereignisse, Hinweise und Auswertung
gehören zur jeweiligen Aufgabe. Die freie Übung verwendet weiterhin
die gemeinsame Aufstellung aus [Practice.cs](../Core/Practice.cs).

In La Boisselle steht `C` für die Mitte des Großkraters. Halte den
gesamten Umriss in der Karte frei. Der Konstruktor weist Überschneidungen
mit anderen Geländezeichen, Zonenmitten oder Startplätzen zurück.
`r` legt eine begehbare neutrale Hausruine an, `#` ein stehendes Haus.
Die [Kernprüfung](../Checks/LaBoisselle.cs) zeigt, wie #55 einen
Grabenabschnitt, #56 eine Rasterlinie mit teilweise ausgelassenen
Feldern und #62 drei freie Trupps über das Szenariosystem aus #51
prüfen können. Die Testaufstellung ist kein Eintrag in `LessonBook`.

Das normale Szenario bleibt erhalten. `Scenario.WithObjectives` ersetzt
für die Grabenherrschaft nur die alten Zonen und legt auf freien Feldern
drei zusammenhängende Abschnitte an. Die Spaltenfolge folgt jeweils
aufeinanderfolgenden Zeilen. Auch `Contest` in `PositionOrders.cs`
verwendet diese Reihenfolge. Prüfe bei anderen Formen alle Wege, die
Zugänge der beiden Seiten und die Konturen aus jeder Kamerarichtung.

- `Zone.Contains` und `Sites` definieren die Wertungsfläche. Ein Warteplatz
  daneben zählt nicht. Kontrollgräben bleiben von Heimatlinien, deren
  Reichweitenberechnung, Bunkern und automatischer Verteilung getrennt.
- `UpdateControl` wertet nach der Bewegung und den Verlusten aus.
  Zehn Sekunden exklusive Präsenz entsprechen 40 Schritten. Leerstand
  oder Gegnerkontakt löschen den Fortschritt. Der Eigentümer bleibt bis
  zur Übernahme bestehen. Erst beide Seiten werten, dann über den Sieg
  entscheiden. Beim HQ-Schutz sowohl Zielprüfung als auch Schaden testen.
- Ermittle die Anzahl der Anzeigen über `Zones.Count`. Bei einem neuen
  Modus gehören Lobby, Einweisung, Zielknöpfe, Minikarte, Ergebnis,
  Rückkehr und Neustart zusammen. In der freien Übung führt ein Spieler
  beide Seiten ohne Gegner-KI und Siegwertung. Die Startseite gehört zur
  Sitzung. Die Simulation stellt auf jeder Seite drei Züge auf. Beim
  Wechsel bleiben Sicht, Auswahlgruppen und Vorgaben seitengebunden.
- Die Spielkarten sind verdichtet. Ergänze neue Orts- und Zeitangaben
  samt Fundstelle und Unsicherheiten im Schlachtdossier. Dokumentiere
  Herkunft und Weitergaberechte neuer Assets. Vorschauen lassen sich
  direkt mit dem Spiel erzeugen.

## Kampagne, Front und Ton

[Campaign.cs](../Core/Campaign.cs) legt die Missionen fest. Die Wertung
läuft in `Battle.Advance`. [MovingFront.cs](../Core/MovingFront.cs) zählt
Besitzzeiten in Spielschritten. Die öffentliche Momentaufnahme in
`BattleView.Front` versorgt Anzeige und Computergegner. Die Wegzeit der
[Vorschau](../Core/TravelPreview.cs) verwendet dieselben Wartezeiten wie
die Zielwahl. Beim Testen führt `--sommetest` im Spiel alle fünf Missionen
mit Eingaben im Fenster durch. Die Ton- und Kampagnentests schreiben nur
in eigene Testdateien.

### Räumliche Wiedergabe

[SpatialAudio.cs](../Game/SpatialAudio.cs) führt den `AudioListener3D`
über der Mitte des sichtbaren Spielfelds. Seine Achsen folgen der
Kamera, die Höhe folgt der orthografischen Zoomstufe. Für die Wiedergabe
nutzt jede örtliche Quelle einen `AudioStreamPlayer3D` mit einer
Monoaufnahme. Mehrere Ereignisse können gleichzeitig aus verschiedenen
Richtungen erklingen. [Soundscape.cs](../Game/Soundscape.cs) wertet nur
die Sicht der Spielseite aus. Eigene Artillerie ist beim Abschuss an
ihrer Position zu hören. Für Einschläge außerhalb der Sicht verwendet
`BattleView.BlastSounds` die eigenen Geschosse aus dem vorherigen
Spielschritt. Gegner, Treffer und Rauch bleiben dort verborgen.
Das Spiel gibt eine Explosion nur im Entstehungsschritt wieder.
Für einen gleichzeitig gemeldeten Treffer am
selben Ort spielt es keinen zweiten Klang ab. Bei vielen gleichzeitigen
Ereignissen haben nahe Quellen Vorrang. Bis zu acht Explosionen können
gleichzeitig ausklingen.

[SoundBank.cs](../Game/SoundBank.cs) mischt die Reihenfolge der Varianten einer Gruppe
und vermeidet direkte Wiederholungen auch am Ende eines Durchlaufs.
Jede der zehn Spuren hat einen eigenen Audiobus. Die Lautstärke wird nach
der Entfernungsdämpfung angewendet. Der Spitzenbegrenzer liegt am Ausgang.
Zwei Stereospieler blenden die Klavierstücke über zwei Sekunden ineinander.
Die drei Schrittgruppen teilen sich einen Regler.

MG und Artillerie verwenden pro Modell ein eigenes synthetisches Geräusch
auf dem Bus für Gefechtsgeräusche. `python3 art/reports.py` erzeugt die
acht Monodateien ohne externe Aufnahmen. [Soundscape.cs](../Game/Soundscape.cs)
nimmt die Schussposition nur aus den eigenen und den aufgeklärten Einheiten.
Bei verdecktem MG bleibt der unbestimmte Trefferklang am sichtbaren Ziel.

Die nächste betroffene Einheit bestätigt einen geänderten Befehl. Bei
einem Zugauftrag spricht der Offizier. Bewegungsziele, Vorrücken,
Patrouille, Rückzug und der Weg zur Deckung oder zur Zone nutzen die
sechs Bewegungsrufe. Die übrigen Befehle nutzen fünf Bestätigungen.
Beide Spuren teilen sich die Sprechpause, damit sie sich nicht überlagern.
Beim ersten Laden eines älteren Profils übernimmt `Move` den Pegel
und den Schalter von `Order`.

Die fertigen [Aufnahmen](../Game/Workshop/Ton) liegen im Projekt.
Für die optionale Neuerstellung verwendet [art/ton.py](../art/ton.py)
Python mit NumPy, SciPy und SoundFile. Der [Sprachschnitt](../art/stimmen.py)
benötigt zusätzlich FFmpeg. Er beschleunigt die fünf Bestätigungen der
Hörprobe mit WSOLA um 30 Prozent bei gleicher Tonhöhe. Die Bewegungsrufe
behalten ihr ursprüngliches Tempo. `python3 art/ton.py --fetch`
lädt fehlende Quelldateien nach `build/klang` und vergleicht die
SHA-256-Werte mit der [Liste](../art/tonquellen.csv) vor dem Schnitt.
Danach Godot importieren und die neuen Dateien einschließlich der
Importeinstellungen prüfen. Die [Quellen und Rechte](../Game/Tonquellen.txt)
werden im Lizenzfenster mitgeliefert.

Mit `--sommetest` misst [AudioCheck.cs](../Game/AudioCheck.cs) beide Kanäle
im Spiel, prüft Kameradrehung, Draufsicht, Zoom, Pegel, Pause und die
Überblendung. Bei zusätzlichem `--hoerprobe` und `--aufnahme=<Ordner>`
schreibt das Spiel `Raumklang.wav` aus seinem eigenen Ausgang in den
vorhandenen Ordner. Dafür braucht es ein Stereogerät und ein Spielfenster.

## Release auf GitHub

Der [Workflow](../.github/workflows/release.yml) baut macOS Universal und
Windows x64 auf getrennten GitHub-Runnern. macOS ist die regulär unterstützte
Plattform. Für Windows gibt es zusätzlich einen Vorschau-Export.

Die CI ermittelt das aktuelle stabile .NET-10-SDK und hält diese Version
für den Lauf fest. [Die Paketprüfung](../.github/release.py) vergleicht
die tatsächlich eingebettete Laufzeit mit [Microsofts Versionsliste](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json).
Sie läuft auch am 16. jedes Monats. Ein solcher Lauf erzeugt Testpakete.
Bereits installierte Apps erhalten Korrekturen erst mit einem neuen Export.
Prüfe vor der Freigabe zusätzlich den Patchstand von Godot und den nativen
Bibliotheken.

Ein gewöhnlicher Merge nach `main` lässt die Versionsnummer unverändert.
Starte dafür keinen zusätzlichen Paketbuild. Führe die passenden Tests
aus und prüfe bei Änderungen am Rendering oder Export den macOS-Build.
Vergib eine neue Version und setze den Tag erst für ein ausdrücklich
angefordertes Release.

1. Für einen Probelauf in **Actions → Redoubt für Windows und macOS** den
   Workflow manuell starten. Auch Pull Requests mit Änderungen an der
   Pipeline, den Exportprofilen oder den beiden beteiligten Projektdateien
   lösen einen Probelauf aus.
2. Für eine Veröffentlichung die vier Versionsfelder in den
   [Exportprofilen](../Game/export_presets.cfg) gemeinsam aktualisieren.
   Für den Tag `vX.Y.Z` verwendet macOS `X.Y.Z` und Windows `X.Y.Z.0`.
   Nach dem Merge den Tag auf dem geprüften Stand von `main` anlegen und pushen.
3. Beide Läufe prüfen den Spielkern und die Übungsspiele. Das
   [Build-Skript](../.github/release.py) prüft die SHA-256-Werte der
   Godot-Downloads, exportiert das Spiel und entpackt das fertige ZIP.
   Der Aufruf `--headless -- --pakettest` startet darin drei Gefechtsmodi
   auf je zwei Karten, alle fünf Missionen und die freie Übung auf allen fünf Karten.
   Auf dem Mac werden außerdem Signatur und Architekturen geprüft.
4. Nur der Tag-Lauf erzeugt nach beiden erfolgreichen Tests einen
   Release-Entwurf mit den ZIPs und `SHA256SUMS.txt`. Vor der Veröffentlichung
   die Grafik auf dem Mac prüfen und die Release-Hinweise um Testumfang
   und bekannte Einschränkungen ergänzen. Die Windows-Grafik und die
   Bildzeiten lassen sich aus dem Test ohne Bildausgabe nicht beurteilen.

## Prüfen auf macOS

Für die tägliche Arbeit startet `./pruefen.sh` im Projektstamm den
Debug-Build des Spiels und die Release-Prüfungen des Spielkerns.
Vor jedem Build entfernt das Skript die Ausgaben der jeweiligen Konfiguration
aus `bin` und `obj`, einschließlich der nativen Metal-Bibliothek beim Spiel.
Das Skript baut zuerst `Checks`. Dadurch schreiben die beiden Builds
ihre Paketinformationen für `Core` nacheinander. Während das Spiel
kompiliert, laufen die fertigen Tests. Nur für diesen kurzen Testprozess
setzt das Skript `DOTNET_TieredCompilation=0`. Bei einem Fehler in einem
der beiden Builds oder in den Tests endet das Skript mit einem Fehlercode.

`--mit-spielen` kombiniert den Standardlauf mit Startwert 1916 und
`--spiele`. Der Standardlauf enthält bereits `--uebungsheft` und
`--zuege`. Die Gruppen verwenden jeweils eigene Partien und geben ihre
Berichte in fester Reihenfolge aus. Die vier Einzelaufrufe funktionieren
weiterhin, etwa `dotnet run -c Release --project Checks -- --uebungsheft`.

Die [Abnahme](Abnahme.md) hält Messwerte, Auflösungen und Grenzen fest.
Aus dem Projektstamm mit Godot 4.8 .NET, passenden Exportvorlagen und SDK 10
lassen sich die folgenden Prüfungen reproduzieren. `godot` steht dabei für
die ausführbare Datei der .NET-Ausgabe.

```sh
./pruefen.sh
checks=Checks/bin/Release/net10.0/Checks.dll
dotnet "$checks" --marsch
dotnet "$checks" --zugtaktik > build/zugtaktik.csv
dotnet "$checks" --zugtaktik --entscheidungen > build/zugentscheidungen.jsonl
dotnet "$checks" --zugtaktik --sprungwechsel > build/sprungwechsel.csv
dotnet "$checks" --zugtaktik --sprungwechsel --entscheidungen > build/sprungwechsel.jsonl
dotnet "$checks" --grabenangriff
dotnet "$checks" --sommetest
dotnet "$checks" --zielwahl
dotnet "$checks" --spielserie 10008
dotnet "$checks" --uebungslauf 10008 Normal
dotnet "$checks" --kasernen
dotnet "$checks" --wechsel 12
dotnet "$checks" --liga 10
dotnet "$checks" --spiegel 40
dotnet "$checks" --autonomie 20
dotnet "$checks" --eingriffe 10
godot --headless --path Game --import
python3 build.py macos
app="$PWD/build/Redoubt.app/Contents/MacOS/Redoubt"
"$app" --headless -- --pakettest
"$app" --fullscreen -- --beendentest --menue
"$app" --fullscreen -- --beendentest
"$app" --fullscreen -- --beendentest --uebung
"$app" --fullscreen -- --beendentest --uebung --pozieres
"$app" --windowed -- --beendentest --fensterstart --uebung
ausgabe="$HOME/Library/Containers/org.redoubt.game/Data/Pruefungen"
mkdir -p "$ausgabe/abnahme" "$ausgabe/bilder" "$ausgabe/ausfahrten" "$ausgabe/effekte"
"$app" --windowed -- --sommetest --fensterstart --klein --aufnahme="$ausgabe/abnahme"
"$app" --fullscreen -- --bedienung --klein --aufnahme="$ausgabe/abnahme"
"$app" --fullscreen -- --bedienung --aufnahme="$ausgabe/bilder"
"$app" --fullscreen -- --spiele --klein --aufnahme="$ausgabe/abnahme"
"$app" --fullscreen -- --abnahme --klein --aufnahme="$ausgabe/abnahme"
"$app" --fullscreen -- --abnahme --macbook --kompakt
"$app" --fullscreen -- --abnahme --bestzeit-pruefen
"$app" --fullscreen -- --benchmark --macbook --kompakt --graeben --aufnahme="$ausgabe/bilder"
"$app" --fullscreen -- --benchmark --macbook --kompakt --front
"$app" --fullscreen -- --benchmark --macbook --kompakt --produktion --aufnahme="$ausgabe/ausfahrten"
"$app" --disable-vsync --fullscreen -- --benchmark --macbook --kompakt --front --vergleich --zuege
"$app" --disable-vsync --fullscreen -- --benchmark --macbook --kompakt --front --vergleich --zuege --pozieres
"$app" --fullscreen -- --benchmark --graeben --zoomfahrt --aufnahme="$ausgabe/bilder"
"$app" --fullscreen -- --anzeigetest --aufnahme="$ausgabe/abnahme"
python3 -B -m unittest Checks/test_front.py
python3 -B docs/front.py build/Redoubt.app --nativ 3456x2168 > build/front.csv
python3 -B docs/front.py build/Redoubt.app --profil --laeufe 1 > build/profil.csv
```

Der Standardlauf enthält auch die Marsch- und Grabenprüfungen. Der
Einzelaufruf `--grabenangriff` prüft elf statt zwei Abbruchzeitpunkte
im freien Üben. Er nennt je Aufstellung die Ankunft, die Verluste und
die Zahl der Trupps im Graben. Bei geführten Angriffen nennt er den
Zeitpunkt des Rückzugs und die Zahl der Heimkehrer.

Der Standardlauf prüft beide Gefechtskarten. Das frühere zeitbegrenzte
Punktespiel dient noch als Vergleichstest. Mit
`dotnet run --project Checks -- 1916 Schwer Gold` wählst du dafür
Startwert, Gegnerprofil und Seite. `--uebungsheft` prüft die vorbereiteten
Aufgaben, `--uebungslauf` liefert eine JSON-Zeile je Startseite
derselben Variante. Siehe auch [Szenarien und Datenaufteilung](#eine-aufgabe-ins-übungsheft-aufnehmen).

`--bedienung` führt vom Hauptmenü durch die Einstiegsübung und beide
Gefechtsarten. Der Test sendet Eingaben an den Viewport, liest nach dem
Zeichnen die Hinweise und prüft parallel Auswahl, Aufträge und Uhr.
`--spiele` vergleicht in Serre die Übersicht mit Zoom 10. Für die
Aufnahmen in Graustufen verwendet die App denselben Bildpuffer wie für
die Farbaufnahme und setzt die Sättigung auf null. Mit `--spieltest=…`
schreibt die Grabenherrschaft zusätzlich [lokale Protokolle](Spieltest.md).

Der reguläre Vollbildtest erwartet die native sichere Fläche. Zeigt
macOS eine abweichende Bildfläche an, prüft `--vollbild=BreitexHöhe`
die ausdrücklich angegebene Größe im Vollbildmodus. Für einen reinen
Größenvergleich startet etwa `--fensterstart --randlos=3456x2168` ein
randloses Fenster. Die Ausgabe `ANZEIGE` nennt Modus und tatsächliche
Pixelmaße. Die Fensteraufnahme getrennt vom Vollbild ausweisen.

`--beendentest` klickt in der Pause auf „Beenden“, mit `--menue` im
Hauptmenü. Mit `--uebung` lässt der Test in der freien Übung fünf
zusätzliche Züge ausbilden. Acht eigene Züge mit 104 Trupps greifen an.
Erst nach Feindkontakt öffnet der Test die Pause.
Prüfe im macOS-Vollbild die Meldung
`VOLLBILD VERLASSEN`, den Exitcode 0 und die Rückkehr zum Schreibtisch.
Der Prozess kann bereits beendet sein, während macOS das letzte Bild
noch in einem eigenen Vollbildbereich anzeigt.

`--kasernen` setzt im isolierten Aufbau `Drill` mit drei freien Starttrupps
und unbegrenztem Nachschub fertige Kasernen jeweils ein oder zwei Felder
vor die eigene Linie sowie in die Baubereiche der Kartenziele. Der Test
spielt für jeden Standort eine Fünfer- und eine Zehnerbestellung durch.
Er prüft die Wege in jedem Schritt sowie freie Ausgänge und getrennte
Plätze nach dem Ausrücken.

`--wechsel 12` löst in 96 Durchläufen gemischte Befehle und Stufenwechsel
aus. Die Startwerte beginnen bei 810. Jeder Lauf endet nach höchstens
300 Spielsekunden. Prüfe bei einem Fehler die protokollierte Seite, den
Startwert, Schritt und die letzte Eingabe. Übernimm gefundene Grenzfälle
als kleine, gezielte Tests in die Standardprüfung.

`--liga` stellt verschiedene Gegnerprofile auf beiden Seiten gegenüber.
`--spiegel` vergleicht identische Profile auf den Grabenvarianten aus Sicht
der Alliierten. `--autonomie` spielt jedes Gegnerprofil gegen eine
fest vorgegebene Spielereröffnung auf beiden Seiten. Die Bilanz bezieht
sich dabei auf den Computergegner. Der Spielertest bestellt in einer
Kaserne 16 Trupps und überlässt die Bewegung Stufe 4. Die Zahl gibt
jeweils die Anzahl der Startwerte ab 1916 an. Die gezeigten Aufrufe
`--liga 10`, `--spiegel 40` und `--autonomie 20` spielen je 240 Partien.
Die Grenze von 15 Minuten gehört ausschließlich zur Diagnose. Der
ältere kleine Test in `Checks/Planner.cs` bildet die neuen Spielmodi
nicht ab. Vergleiche geänderte KI daher mit der echten `Battle`.

`--eingriffe` prüft alle vier Vorgaben mit zwei festen Befehlsfolgen je
Startwert, Ort, Seite und Gegner. Erfasst werden die erste Einnahme und
die erste eigene in Schritten, Besitzwechsel, bestätigte und versuchte
Aufträge sowie Punkte je Abschnitt. Für [interaktive Protokolle](Spieltest.md)
ist die Quelle getrennt auszuwerten.

Bei Grafikänderungen beide Orte mit und ohne `--graeben` messen.
`--pozieres` wählt den zweiten Ort. Nutze getrennte Bildverzeichnisse.
Kontrolliere die Nahaufnahme, die übliche Spielhöhe 10, die Übersicht und
eine bewegte Szene. Die Kamera zoomt orthografisch. Detailstufen folgen
der Kameragröße. Behalte beim Ändern der Bodenkacheln die Diagonale von
`FloorAt` bei und prüfe an den Rändern die Beleuchtung beider Nachbarn.
Erzeuge Bodenspuren immer aus zwei aufeinanderfolgenden Ansichten derselben
Seite. Prüfe in `CheckTrails` in [Benchmark.cs](../Game/Benchmark.cs)
auch den Verlust des Sichtkontakts.

[FieldViewport.cs](../Game/FieldViewport.cs) beschränkt die 3D-Ausgabe
im laufenden Spiel auf das sichtbare Rechteck mit einem Rand für
Umgebungsverdeckung und Kantenglättung. Die Kamera im `SubViewport`
teilt sich die Welt mit der Fensterkamera. Bei orthografischer Projektion
bleibt die Höhe pro physischem Pixel gleich. Der Versatz der Bildmitten
verschiebt die Kamera entlang ihrer lokalen Achsen. Das Fenster zeichnet
die Textur im Maßstab 1:1 und darüber die Bedienelemente. Eingaben,
Truppmarkierungen, Sichtmaske und Detailstufen verwenden weiterhin
die Projektion des ganzen Fensters.

Die Randbreite für die Umgebungsverdeckung richtet sich nach dem
Radius im [WorldEnvironment](../Game/Main.cs) und der kleinsten
orthografischen Größe im jeweiligen Zoombereich ab 5, 10 und 20.
Für die Kantenglättung kommen 21 physische Pixel hinzu. Dadurch bleiben
die Puffer beim Schwenken und innerhalb eines Zoombereichs gleich groß.
Unter Zoom 5, bei Pause, auf der taktischen Karte, bei ausgeblendeter
Oberfläche oder während eines Fensterwechsels übernimmt die Fensterkamera.
Es gibt pro Bild nur eine aktive 3D-Ausgabe. Bei Änderungen an deckenden
Leisten `FieldArea` und die Bedingungen für den Ausschnitt mitprüfen.

Bei ruhender Kamera berechnet [GroundRelief.cs](../Game/GroundRelief.cs)
nach zwölf Bildern die Helligkeiten beider Bodentexturen, die feine
Erdstruktur und die Geländehöhe einmal für den aktuellen Bildausschnitt.
Die Kacheln teilen sich das vorhandene Geländenetz und eine RGBA16F-Textur
in voller Auflösung der aktiven Kamera. Bei 3456 × 2168 braucht die
Textur rund 57 MiB, bei 3236 × 2028 rund 50 MiB.
Die Farbtexturen, Wolken, Pfützen und Spuren bleiben dynamisch. Prüfe
beim Vergleich besonders steile Kraterränder und Grabenseiten. Bei
abweichender Höhe, während der Fahrt, mit MSAA oder über 80 MiB
Texturgröße berechnet [Ground.gdshader](../Game/Ground.gdshader)
das Relief direkt.

Bei Änderungen am Relief die Achsen, Ausgangshöhen, Datierung, Rechte
und die Überhöhung wie in den [Somme-Profilen](Hoehenprofile.md)
belegen. Der Kernlauf prüft die Stützpunkte, die Zwischenwerte und
beide Spielmodi. [ReliefCheck.cs](../Game/ReliefCheck.cs) prüft in
`--benchmark` die Projektion aller Feldmitten, Bauecken und Ufer.
Mit `--aufnahme` entstehen zusätzlich drei Ansichten der Schlucht bzw.
der Dorfstraße aus einer zweiten Kamerarichtung.

`--benchmark --landschaft` prüft die importierten Modelle, die
Höhen aller platzierten Gräser bei Windstille und in beiden Auslenkungen sowie die Projektion der Karte.
Mit `--aufnahme` speichert der Test zusätzlich Nahansichten von Baum,
Trichter, Böschung und Infanterie auf der Wiese sowie die Umgebung
bei Zoom 5. Für die zweite Karte `--pozieres` ergänzen.

Für eine Messung mit laufenden Entscheidungen und Wegfindung trainiert
[`--front`](../Game/FrontCheck.cs) in der Grabenherrschaft beidseits
Verstärkung bis zu insgesamt 46 Bodentrupps. Der Test folgt dem ersten
umkämpften Abschnitt und protokolliert die Bildzeiten für 480 Bilder.
Erfasst werden auch die Anzahl der gleichzeitig sichtbaren Trupps und
die Bildzeiten beim Fortschalten der Simulation. Mit `--aufnahme` entstehen
eine Spielansicht und eine Nahaufnahme ohne Bedienleiste.

## Hauptquartier und Kartenraster

`H` bzw. `Q` ist der Anker des Gebäudes. Drei benachbarte `h` bzw. `q`
vervollständigen ein Quadrat. Für kleine Testkarten bleibt ein einzelner
Anker gültig. [Footprint](../Core/Footprint.cs) beschreibt die gesamte
Fläche eines Gebäudes. Verwende `Occupies` für Zellabfragen, `Nearest`
für Abstände und `OccupiedCells` für gesperrte Wege und freie Bauplätze.
Entferne ein zerstörtes Gebäude nur einmal. Die Renderer setzen Gebäude
und Trümmer in die Mitte der Fläche. [HQ-Prüfungen](../Checks/Headquarters.cs)
und [Grabenabstände](../Checks/Trenches.cs) laufen im Standardtest.

## Modelle und Texturen aus Blender erneuern

Modelliere und rendere jedes neue Spielobjekt in Blender. Die
Blender-Quellen und die fertigen [Grafikdateien](../Game/Workshop) gehören zum Projekt.
[workshop.py](../art/workshop.py) zeigt, wie die Skripte Urheberschaft und
[Lizenzwahl](../THIRD_PARTY_NOTICES.md#blender-skripte) im SPDX-Kopf angeben.
Die eigenen Grafikdateien bleiben unter MIT.

Der normale Export braucht kein Blender. Für Änderungen an den
[Modellen oder Oberflächen](Gelaende.md#modelle-und-oberflächen-aus-blender)
im Projektstamm das jeweilige Skript starten (getestet mit Blender 5.3.1).

```sh
blender --background --factory-startup --python-exit-code 1 --python art/workshop.py
blender --background --factory-startup --python-exit-code 1 --python art/service.py
blender --background --factory-startup --python-exit-code 1 --python art/effects.py
blender --background --factory-startup --python-exit-code 1 --python art/scenery.py
blender --background --factory-startup --python-exit-code 1 --python art/ordnance.py
blender --background --factory-startup --python-exit-code 1 --python art/works.py
blender --background --factory-startup --python-exit-code 1 --python art/landscape.py
blender --background --factory-startup --python-exit-code 1 --python art/lochnagar.py
blender --background --factory-startup --python-exit-code 1 --python art/copse.py
blender --background --factory-startup --python-exit-code 1 --python art/bake.py
blender --background --factory-startup --python-exit-code 1 --python art/render.py -- Works Models Scenery Ordnance Landscape Lochnagar Copse Service Effects
```

[render.py](../art/render.py) lädt die angegebenen GLB-Dateien und rendert
alle Varianten mit Cycles unter `build/blender/`. Die Übersicht zeigt Formen
und Grundfarben. Jede Form füllt ihr eigenes Bildfeld. Prüfe Maßstab,
Flaggenfarben, Schatten und Bewegung anschließend in Godot.

[service.py](../art/service.py) erzeugt für `Service.glb` in drei
Detailstufen die sechs Uniformvarianten, Tasche, Armbinde und die
Requisite des Offiziers. `--benchmark --ausstattung` zeigt die Varianten
beider Seiten. `--front --vergleich --zuege` ersetzt bei unverändert
46 Bodeneinheiten je zwei Rekruten beider Seiten durch einen Offizier
und einen Sanitäter und erteilt zwei vollen Zügen einen Auftrag.

In `Effects.glb` folgen die drei Bajonettmodelle der Animation der
getragenen Requisite. Der Schlüssel für den Oberkörper enthält den
sichtbaren Zustand. Ein sichtbarer Kontakt zeigt dieselbe Geometrie,
sein Auftrag und seine manuelle Einstellung bleiben verborgen.

Für jede Explosion wählt der Spielkern beim Einschlag einmalig
`Explosion.Variant` über einen getrennten Zufallsgenerator. Beide
Ansichten verwenden denselben Wert. Die UV-Koordinaten der 40
Explosionsmodelle kodieren die Bewegungsschicht und die Phasenverschiebung.
Der horizontale Radius ist auf eins normiert. `Troops.BurstSize` gibt
ihn in Feldern vor. Die Uhr der Simulation bestimmt auch die Animation.
Prüfe mit `--benchmark --effekte` beide Seiten, die drei Detailstufen
der Infanterie und die beiden der Explosionen. Mit
`--aufnahme="$ausgabe/effekte"` speichert die App Vergleichsbilder.
Mit `--effektfilm` kommen 330 Bilder bei 24 Bildern pro Sekunde hinzu.

Für die Figuren auf beiden Karten prüft `--benchmark --effekte` auch
Haltung, Blick, Atmung, Rückstoß und die Rückkehr aus Haus und Unterstand.
Wiederhole den Test mit `--pozieres`. `Troops.SoldierPose` merkt sich die
zuletzt an Körper und Gelenke übertragenen Werte. Feld und Fenster
verwenden dieselben Knoten. Führe Änderungen an ihnen über diesen
gemeinsamen Pfad aus. Nach einem Meshwechsel oder beim Wiedererscheinen
schreibt er die Pose vollständig neu. Bei angelegter Waffe hält die
Figur den Atem an. Beim Absetzen setzt die Atmung weich wieder ein.
Nur der Test liest zum Vergleich die Shaderwerte aus Godot zurück.

In `Models.glb` hat jede Variante genau ein Mesh mit identischer
Transformation. Der ganzzahlige Teil der ersten UV-Koordinate wählt
das Material. Kleidungsstücke sind in Zentimetern modelliert, die
Kaserne in Spielfeldern und der Sandsack für die Skalierung je Instanz.
In `Scenery.glb` und `Works.glb` kodieren die UV-Koordinaten die Oberfläche
und die Bewegungsgruppe als ganze Zahlen. Die Grabenhölzer verwenden
die Materialnummern aus [Banks.gdshader](../Game/Banks.gdshader).
Die Verbindungsformen folgen den vier Bits von `BattleView.Links`,
beginnend bei +X im Uhrzeigersinn.

In `Ordnance.glb` folgt auf den Einheitentyp die Seite, bei Trümmern
das Wort `Ruin` und zuletzt die Detailstufe 0 bis 2. `UV.y` trennt den
festen Wall, die drehbare Stellung, die Räder und die Bewegungsgruppen
10 bis 26. Der Alphakanal der Scheitelpunktfarbe gewichtet die Bewegung
des Ladeschützen. Material 25 kennzeichnet die australischen Ärmelabzeichen.
Halte die Maße in `GUNS` mit [Ordnance.cs](../Game/Ordnance.cs) synchron.
Nach Änderungen auch die [Einheitenbilder](#bilder-für-die-bedienleisten)
erneuern.

`--benchmark --waffen` prüft die nationalen Modelle, Uniformen und
Bewegungsphasen und misst bei Zoom 5 und 10 mit acht Waffen und
32 Infanterietrupps. Mit `--pozieres` wechselt die Vergleichskarte.
`--aufnahme=…` speichert die Ansichten in einem bestehenden Verzeichnis.

Jedes neue Gebäude einer Seite bekommt die Flagge seines HQs. Verwende
`Model.banner` für das Tuch in allen Detailstufen bis zum Ruinenzustand.
Rot und Grün speichern den Abstand vom Mast und von der Oberkante.
Übergebe `Scenario.Ensign(side)` und die Bewegung pro Instanz wie in
[Troops.cs](../Game/Troops.cs) an [Ensign.gdshaderinc](../Game/Ensign.gdshaderinc).
Der Ruinenzustand bleibt ohne Mast und Tuch.

In `Landscape.glb` sind nur die drei Grasgruppen in Zentimetern
modelliert. Baumformen, Trichterränder und Steine verwenden Spielfelder.
Die drei Trichterraster kodieren die Tiefe relativ zu `Scenario.CraterDepth`.
Die Importdateien halten Godots automatische Detailstufen für diese
Modelle ausgeschaltet. Die Materialbilder brauchen Mipmaps und lineare
Farbwerte. Danach wie oben neu importieren und exportieren.

Der Benchmark prüft den Import aller Varianten und die Ausdehnung
der Kasernen. `--benchmark --ausstattung` prüft zusätzlich die Positionen
der Leitern, den Einsturz und Wiederaufbau der Gräben beim Zoomwechsel
sowie die Flaggen beider Seiten. Führe die Prüfung auch mit `--pozieres`
und jeweils mit und ohne `--graeben` aus. Mit `--aufnahme` speichert der
Test Nahansichten zum Prüfen der Modellübergänge.

Für sechs feste Ansichten in Beaumont-Hamel und die
zehn Kontrollbilder der Schadensstufen beider Seiten verwende
die folgenden Aufrufe. Lass für die frühere Fassung `--schaden` weg.

```sh
app="$PWD/build/Redoubt.app/Contents/MacOS/Redoubt"
"$app" --headless -- --pakettest
ausgabe="$HOME/Library/Containers/org.redoubt.game/Data/Pruefungen"
mkdir -p "$ausgabe/werkstatt"
"$app" --disable-vsync --fixed-fps 60 --fullscreen -- --benchmark --werkstatt --macbook --kompakt --schaden --aufnahme="$ausgabe/werkstatt"
"$app" --disable-vsync --fullscreen -- --benchmark --front --vergleich --aufnahme="$ausgabe/werkstatt"
"$app" --disable-vsync --fullscreen -- --benchmark --front --vergleich --pozieres --aufnahme="$ausgabe/werkstatt"
```

Für den Ausbau kommen 15 Ansichten in Beaumont-Hamel und das
australische HQ in Pozières hinzu. Der Vergleichsstand vor der Umstellung
enthält ebenfalls beide Aufrufe.

```sh
"$app" --disable-vsync --fixed-fps 60 --fullscreen -- --benchmark --werkstatt --ausbau --macbook --kompakt --aufnahme="$ausgabe/werkstatt"
"$app" --disable-vsync --fixed-fps 60 --fullscreen -- --benchmark --werkstatt --ausbau --pozieres --macbook --kompakt --aufnahme="$ausgabe/werkstatt"
```

Die [Werkstatt](../Game/DetailCheck.cs) hält Kamera, Trupps und
Zeitschritt fest. Nach 60 Bildern Vorlauf misst sie für jedes Motiv
240 Bildabstände an der realen Uhr. `--fixed-fps 60` gibt den Animationen
einen festen Zeitschritt. Die Ausgabe `DETAIL` enthält den tatsächlichen
Durchsatz und die Bildzeiten. Für die Vollbildwerte bei Zoom 10 zählt
der Test `--front --vergleich` mit laufender Simulation. Beide Tests
schreiben Aufnahmen außerhalb der Messzeit.

## Bilder für die Bedienleisten

[RenderUnitPictures.cs](../art/RenderUnitPictures.cs) rendert die feinste
Detailstufe mit Godot und den Materialien der Spielwelt. Bei Gebäuden
wählt `Scenario.Ensign(side)` die passende der drei Flaggen. Für eine
neue Einheit den Eintrag in [UnitPictures.cs](../Game/UnitPictures.cs)
ergänzen und den Bildausschnitt im Renderskript prüfen.

```sh
dotnet build Game/Redoubt.csproj
godot --headless --path Game --import
godot --windowed --path Game --fixed-fps 60 -- --einheitenbilder
godot --headless --path Game --import
```

Der dritte Aufruf braucht die Metal-Ausgabe. Er erzeugt
[Units.png](../Game/Workshop/Units.png) mit 128 × 128 Pixeln je Bild.
Die Leisten verwenden die inneren 112 × 112 Pixel. Der Rand hält beim
Verkleinern die Nachbarbilder getrennt. Der Export lädt die fertige
Textur mit Mipmaps. `--bedienung` prüft die Bilder beider Seiten, die
Abmessungen des Spielfelds und die Klickflächen.

## Leistung im Leerlauf messen

Im Vordergrund gilt bei Eingaben, Kamerafahrten und sichtbarer Aktion
die im Hauptmenü gewählte Obergrenze von 30, 40 oder 60 Bildern pro
Sekunde. Der Standard ist 30. Die App speichert die Wahl in
`user://anzeige.cfg`. Tests verwenden die Vorgabe unabhängig von der
gespeicherten Wahl. Nach 0,6 Sekunden Ruhe
fragt die App weiterhin 30-mal pro Sekunde Eingaben ab. Sie zeichnet
jeden neuen Simulationsstand und spätestens nach einer halben Sekunde
ein neues Bild. So laufen Uhr und Ton weiter. Das Menü und eine
pausierte Partie benötigen in Ruhe nur etwa zwei Bilder pro Sekunde.
Reine Umgebungsanimationen wie wehende Flaggen laufen im langsameren
Bildtakt. Auflösung, Kantenglättung, Schatten und Detailstufen bleiben
unverändert. Ohne Fensterfokus gilt weiter die Grenze von 12 Hz.

Die Vorgabe für den Leerlauf ist eine Halbierung des Rechenaufwands.
Vergleiche CPU-Zeit aller Prozess-Threads und GPU-Zeit des Spielfensters
getrennt in Millisekunden je realer Sekunde. Beide können sich zeitlich
überschneiden. Für die elektrische Leistungsaufnahme wäre eine eigene
Messung erforderlich.

```sh
app=build/Redoubt.app/Contents/MacOS/Redoubt
"$app" --fullscreen -- --benchmark --leerlauf
"$app" --fullscreen -- --benchmark --leerlauf --uebung
"$app" --fullscreen -- --benchmark --uebung
"$app" --fullscreen -- --anzeigetest
```

Wiederhole die ersten drei Aufrufe mit `--pozieres`. Lass Fenster und
Maus während der Messung in Ruhe. Der erste Lauf misst Menü, Übersicht
im HQ-Gefecht, HQ bei Zoom 10 und Pause. Der zweite hält die Züge beider
Seiten in der freien Übung an. Der dritte lässt sie zur Kontrolle in
Formation gehen. Nach einer Sekunde Vorlauf zählt jede Phase fünf Sekunden
lang die tatsächlich gezeichneten Bilder und die Simulationsschritte.
Bei Fokusverlust, Kameraverschiebung oder falschem Spieltakt schlägt
der Lauf fehl. `--anzeigetest` prüft den Wechsel aus dem Leerlauf bei
Mausbewegung, Kamerasprung und einem Trupp, der ohne Eingabe losläuft.

## Bildzeiten vergleichen

`--zoomfahrt` schwenkt beim Zoomen über die Übergänge der Baum-,
Trichter- und Grasmodelle bei 3,8, 10 und 25.
Die Ausgabe vergleicht den quadratischen Mittelwert der Pixeldifferenzen
am Wechsel mit dem Median und dem Maximum der 16 Bildpaare. Für die
Bildprüfung werden pro Übergang drei Ansichten gespeichert. Wiederhole
den Test mit `--pozieres`. `--anzeigetest` prüft F11 im Menü sowie in
einer pausierten Partie, die Kantenglättung und den Takt nach dem Fortsetzen.

Lasse für einen einzelnen Lauf im nativen Vollbild `--macbook --kompakt`
weg. Ohne weitere Optionen läuft die Spieluhr in Echtzeit. Für einen
Vergleich mit identischem Verlauf führt `--vergleich` pro Bild genau
1/60 Spielsekunde durch die normale Aktualisierung. Nach 55 Bildern
Vorlauf folgen 480 Bilder mit 32 Simulationsschritten. Die Zeit zwischen
den fertigen Bildern misst der Test weiterhin an der realen Uhr.
Die beiden Aufnahmen liegen außerhalb des Messintervalls.

Verwende für Serien [front.py](front.py) mit Python 3. Das Skript startet
den Export einzeln für beide Orte im Fenster mit 2880 × 1800 und im
Vollbild, standardmäßig dreimal pro Kombination. Gib bei `--nativ` die
tatsächliche Bildfläche des Zielgeräts an. Auf dem Testgerät sind das
3456 × 2168 bei 3456 × 2234 Displaypixeln. Die App prüft vorab Modus,
stabile Fenstergröße und das ausgelesene Bild. Das Skript prüft zusätzlich
die Zeile `FRONT`, die maschinenlesbaren Messwerte und die Szene.

Ohne Begrenzung misst das Skript den maximalen Durchsatz. `--60fps`
erhält den bisherigen Referenzlauf. Mit `--spielrate 30`, `--spielrate 40`
oder `--spielrate 60` ändern sich Bildlimit und Zeitschritt gemeinsam.
Der Vorlauf bleibt gleich. Für acht Sekunden Spielzeit und 32 Schritte
misst der Test dann 240, 320 oder 480 Bilder. Weicht die tatsächliche
Bildrate um mehr als zwei Prozent ab, verwirft das Skript den Lauf.
Mit `--kamerafahrt` schwenkt die Kamera zweimal um zwei Felder nach links
und rechts. Vergleiche beide Varianten jeweils mit genau derselben Fahrt,
Karte und Auflösung. Der aktuelle Ausgangsstand verwendet Graben A in
Beaumont-Hamel und Graben C in Pozières.

```sh
python3 docs/front.py build/Redoubt.app --spielrate 30 > build/standard.csv
python3 docs/front.py build/Redoubt.app --spielrate 30 --kamerafahrt > build/standard-fahrt.csv
python3 docs/front.py build/Redoubt.app --60fps > build/front.csv
python3 docs/front.py build/Redoubt.app --60fps --kamerafahrt > build/fahrt.csv
python3 docs/front.py build/Redoubt.app --60fps --vollbild-3d > build/referenz.csv
python3 docs/front.py build/Redoubt.app --60fps --vollbild-3d --kamerafahrt > build/referenz-fahrt.csv
"$app" --fullscreen --max-fps 60 -- --benchmark --front --vergleich --hudtest
"$app" --fullscreen --max-fps 60 -- --benchmark --front --vergleich --hudtest --pozieres
```

Mit `--vollbild-3d` zeichnet die App die 3D-Welt auch unter den Leisten.
Das funktioniert mit dem offiziellen Godot-Export im Fenster und im
Vollbild. `fieldX`, `fieldY`, `fieldWidth` und `fieldHeight` beschreiben
den Ausschnitt in physischen Pixeln. Bei direkter Ausgabe im Fenster
sind die vier Werte null. Ältere Exporte lassen die Spalten leer.

Werte die CPU-Zeit des gesamten Prozesses und die GPU-Zeit in
Millisekunden pro Bild getrennt aus. `gpu` und `renderCpu` enthalten
bereits die Summe aus Spielfeld und Fenster einschließlich der Ausgabe
der Textur. `fieldGpu` und `fieldCpu` geben die jeweiligen Anteile des
Spielfelds an. `bytes` zählt den während der Messung auf dem Hauptthread
angeforderten verwalteten Speicher pro Bild.

Vergleiche bei verschiedenen Bildraten auch die Zeiten je realer Sekunde
(`cpuMsPerSec`, `gpuMsPerSec`). Unter macOS erfasst der Fronttest mit
[`proc_pid_rusage`](https://github.com/apple-oss-distributions/xnu/blob/main/osfmk/kern/bsd_kern.c#L1187-L1206)
zusätzlich den Energiezähler des Prozesses in Millijoule pro Sekunde
(`energyMjPerSec`) sowie Millionen Instruktionen und Taktzyklen pro Sekunde
(`mInstructionsPerSec`, `mCyclesPerSec`). Nicht verfügbare Zähler bleiben
leer. Die Zeit allein gibt bei wechselndem CPU-Takt keinen Aufschluss über
die Energie. Die GPU-Zeit enthält keine Angabe in Watt.

Für das Ziel aus [#97](https://github.com/dr-dimitri/redoubt/issues/97)
müssen die Mediane beider Zeiten auf jeder Karte auf höchstens 70 % des
Ausgangswerts sinken. Wechsle zwischen beiden Exporten ab und prüfe auch
P95, P99 und die Bilder mit Simulationsschritt.

Für den [Bildvergleich](../Game/FieldViewportCheck.cs) zusätzlich
denselben Spielstand mit beiden Kameras zeichnen. Wiederhole den Aufruf
mit `--pozieres` und beide Karten mit `--klein` für 1024 × 640 und
2× MSAA. Verwende je Fenstergröße einen eigenen
Ausgabeordner. Die Prüfung umfasst das erste Bild nach dem Wechsel,
das ruhende Gelände und die Ränder an den Leisten. Der Test hält die
Shaderzeit an. Verwende diese Läufe ausschließlich für die Bildprüfung.

```sh
mkdir -p "$ausgabe/feldtest"
"$app" --fullscreen --fixed-fps 60 --disable-vsync --time-scale 0 -- \
  --benchmark --front --vergleich --feldtest --aufnahme="$ausgabe/feldtest"
```

Der gesonderte `--hudtest` zählt die Neuzeichnungen und die pro
[Anzeigeebene](../Game/HudLayers.cs) im C#-Zeichenaufruf angeforderten
Bytes über alle 480 Bilder. Im unveränderten Kartenausschnitt
bleiben der Untergrund der Minikarte und das Geländenetz der Sichtmaske
erhalten. Die Sichttextur folgt den Beobachtern. Bei Kameraänderungen
projiziert [Fog.gdshader](../Game/Fog.gdshader) dasselbe Netz neu.
Truppmarkierungen und Effekte können sich zwischen Spielschritten bewegen.
Prüfe bei Änderungen an den Ebenen außerdem die Trefferflächen mit
`--bedienung --klein`, den Seitenwechsel, die taktische Karte und F11.

Mit `--canvas=normal` erfasst der Fronttest zusätzlich die CPU-Zeit des
Hauptthreads und seiner Zeichenfunktionen sowie die Zeichenaufrufe der
Oberfläche und der sichtbaren 3D-Szene. `--canvas=neu` baut jede sichtbare
Zeichenliste für jedes Bild neu auf. `--canvas=statisch` behält die
Zeichenlisten nach dem Vorlauf bei. `--canvas=leer` blendet alle
Zeichenebenen aus, während das Bodenmaterial dieselbe Fläche ausspart.
Diese vier Diagnosen verwenden die Fensterkamera für alle Varianten,
damit auch die leere Oberfläche dieselbe 3D-Fläche hat. Sie benötigen
`--vergleich` und laufen getrennt vom
`--hudtest` und von der Zeitmessung für #97. Die [Metal-Versuche](Renderer.md)
beschreiben die zusätzlichen Zähler im Godot-Fork und den Bildvergleich.

```sh
python3 docs/front.py build/Redoubt.app --60fps --canvas=normal > build/canvas.csv
"$app" --fullscreen --max-fps 60 -- --benchmark --front --vergleich --canvas=neu
```

Bleibt beim Start vier Sekunden lang die erwartete Vollbildfläche aus,
fordert die App einmal ein Fenster an. Manchmal schließt macOS dadurch
bereits den Wechsel ins Vollbild ab. Öffnet sich das Fenster, geht es
mit F11 zurück. Der Test meldet den Versuch als `ANZEIGE WIEDERHOLUNG`.
Für jeden Wechsel bleiben höchstens 12 Sekunden. Die App bricht den Fronttest nach
60 Sekunden in Echtzeit ab, auch bei festem Simulationstakt mit `--fixed-fps`.
Falls schon der Start der Engine oder die
Bildausgabe blockiert, beendet das Skript den betreffenden Prozess nach
70 Sekunden (`--zeitlimit`). Ein Fehler beendet die Serie mit Fehlercode.
Verwirf eine unvollständige CSV und wiederhole die Serie nach der Korrektur.

Für `--profil` startet das Skript die Vollbildszene vollständig und dann
jeweils mit genau einer Änderung. `--ohne=vegetation` blendet Gräser und
Bäume aus. `--ohne=boden` ersetzt das Bodenmaterial bei unveränderter
Geometrie durch ein einfaches Material. `--ohne=schatten`, `--ohne=ssao`
und `--ohne=aa` schalten die jeweilige Funktion ab. Diese Schalter
gelten ausschließlich für die Messszene. Wegen gemeinsamer Renderpässe
und gegenseitiger Verdeckung sind die Zeitunterschiede nicht additiv.
