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
