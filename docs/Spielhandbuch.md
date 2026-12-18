# Redoubt · Spielhandbuch

[Zurück zu Redoubt](../README.md) · [Auf dem Mac kompilieren](../README.md#auf-dem-mac-kompilieren) · [Tasten als PDF](../output/pdf/Redoubt-Tastenbelegung.pdf)

Wähle im Hauptmenü **Steuerung lernen**, um in Beaumont-Hamel zwei
Trupps zu führen. Wenn du direkt gegen den Computer spielen möchtest,
beginne mit dem [Schnellstart im Gefecht](#schnellstart-im-gefecht).

| Was möchtest du tun? | Kapitel |
| --- | --- |
| Eine Partie einrichten | [Spielweisen](#fünf-spielweisen) · [1 gegen 1](#1-gegen-1-im-netzwerk) · [Kampagne](#kampagne-die-somme) · [Ton](#ton-und-lautstärke) · [Grabenherrschaft](#grabenherrschaft) · [Computergegner](#computergegner) |
| Die Steuerung lernen | [Übungsheft](#übungsheft) · [Freie Übung](#freie-übung) · [Tastenbelegung](#tastenbelegung) · [Kamera und Pause](#kamera-und-pause) |
| Trupps führen | [Taktikübersicht](Taktik.md) · [Gruppen und Befehle](#gruppen-und-befehle) · [Zugführung](#einen-zug-führen-lassen) · [Autonomie](#autonomie-der-eigenen-bodentrupps) · [Sanitätsdienst](#sanitätsdienst) |
| Die Basis ausbauen | [Einheiten und Bauten](#einheiten-und-bauten) · [Ausbildung](#kaserne-und-warteschlange) · [Baubereiche](#baubereiche) · [Reparaturen](#befestigungen-und-reparaturen) |

## Fünf Spielweisen

| Spielweise | Ziel | Wer kontrolliert die markierten Gebiete? |
| --- | --- | --- |
| HQ-Gefecht | Das gegnerische Hauptquartier zerstören und das eigene schützen. | A und B gehören der Seite, die dort allein steht. Leere und umkämpfte Zonen sind neutral. |
| Grabenherrschaft | Mit drei Gräben um 300 Punkte spielen. Beide HQs bleiben unzerstörbar. | Zehn Sekunden ohne Gegner im Abschnitt sichern den Besitz bis zur Rückeroberung. |
| [Wechselnde Front](#wechselnde-front) | Zwei Runden gewinnen. | In jeder Runde zählt die Besitzzeit an einem anderen Graben. |
| [Kampagne „Die Somme“](#kampagne-die-somme) | Fünf Missionen abschließen und bis zu 15 Sterne sammeln. | Die Einweisung nennt Ziel und Zeitlimit. |
| Üben | In der freien Übung beide Seiten führen oder im Übungsheft eine kurze Aufgabe wiederholen. | In der freien Übung gelten die Zonenregeln des HQ-Gefechts. Im Heft steht das Regelwerk bei der Aufgabe. |

HQ-Gefecht, Grabenherrschaft und freie Übung haben kein Zeitlimit. Fallen im HQ-Gefecht beide Hauptquartiere im
selben Schritt, endet die Partie unentschieden.

### 1 gegen 1 im Netzwerk

Spielt in **Beaumont-Hamel** oder **Pozières** ein HQ-Gefecht, eine Partie
Grabenherrschaft oder Wechselnde Front. Ihr braucht dieselbe Spielversion.
Für das neue Netzwerkprotokoll 2 müssen beide ihre App aktualisieren.
Beide Rechner müssen sich direkt über **TCP-Port 41916** erreichen können.
Am einfachsten geht das im selben privaten Netzwerk oder in einem bereits
eingerichteten privaten VPN. Redoubt richtet keine Portfreigaben ein.

1. **Einladen.** Wähle Karte, Spielweise und deine Seite. Klicke neben
   „Partie starten“ auf **1 gegen 1**. Wähle deine IP-Adresse im gemeinsamen
   Netz und klicke **Einladung öffnen**. Erst jetzt wartet Redoubt auf einen
   Gast. Die Einladung gilt zwei Minuten und für einen einzigen Versuch.
2. **Code weitergeben.** Markiere den 43 Zeichen langen Code und kopiere
   ihn. Teile IP-Adresse und Code nur mit deinem Mitspieler, etwa über einen
   vertraulichen Chat. Wer den Code kennt, kann sich als Gast ausgeben.
   Achte beim Kopieren auch auf den Verlauf deiner Zwischenablage.
3. **Beitreten.** Öffne beim zweiten Rechner **1 gegen 1**. Gib rechts die
   IP-Adresse des Einladenden und den Code ein. Klicke **Verbindung anfragen**.
   Du übernimmst die andere Seite der angebotenen Partie. Eine lokale
   Gegnerstufe oder ein KI-Modell spielt dabei keine Rolle.
4. **Prüfen und starten.** Vergleicht die angezeigte Gegenstelle, den Ort,
   die Spielweise und eure Seiten. Ab dem Angebot habt ihr zwei Minuten
   für **Partie bestätigen**. Ein Klick verlängert die Frist nicht.
   Bei einem unerwarteten Gast brich ab. Nach eurer Zustimmung ermitteln
   beide Rechner gemeinsam den Zufallsstartwert.
5. **Verlassen.** Mit **Esc** oder der Leertaste öffnest du das Menü.
   **Zur Auswahl** beendet die Verbindung für beide. Der Spielstand wird
   verworfen. Für die nächste Partie braucht ihr eine neue Einladung.

**Die Zeit läuft in allen Menüs weiter.** Befehle gelten ab dem nächsten
gemeinsamen Schritt. Beide Seiten legen ihre Befehle fest, bevor sie die
Befehle der anderen Seite sehen. F2 regelt die Autonomie der eigenen Trupps.
F3 und R
können weder die Seite wechseln noch die Partie neu starten. Pro Seite
sind bis zu 192 mobile Einheiten und 192 Bauten einschließlich vorgemerkter
Aufträge möglich. Ein Verbindungsabbruch zählt für niemanden als Sieg.
Bricht die abschließende Prüfung ab, bleibt der lokale Endstand unbestätigt.

**Bei langsamer Verbindung** wartet das Spiel höchstens zehn Sekunden pro
Schritt. Auch kürzere Verzögerungen zählen zusammen. Für je 30 Spielsekunden
warnt die App ab sechs Sekunden zusätzlicher Wartezeit und beendet die Partie
bei zwölf Sekunden. Pro Schritt bleiben die ersten 250 Millisekunden frei.

**Wenn die Verbindung scheitert**, prüft die gewählte Netzwerkschnittstelle,
die Spielversion und den Zugang zum lokalen Netzwerk. macOS kann beim
ersten Beitritt nach dem Zugriff fragen. Benutzt bei einem Fehlversuch einen
neuen Code. Die App verbindet sich nicht selbstständig erneut.

**Spiele mit Personen, denen du vertraust.** Die Verbindung ist verschlüsselt.
Beide Rechner simulieren das gesamte Gefecht. Eine veränderte App könnte
deshalb auf ihrem eigenen Rechner den Nebel des Krieges ausblenden,
Befehle automatisieren oder die Partie abbrechen. Der Code bestätigt die Einladung und garantiert
keine unveränderte Software. Mehr über [Schutz und Datenmenge](Netzwerk.md).

### Wechselnde Front

Wähle Beaumont-Hamel oder Pozières. Der weiße Ring markiert das Ziel.
Die erste Runde zählt für B, danach folgen A und C. Nach C beginnt die
Folge von vorn. Oben siehst du die verbleibende Zeit und wie lange beide
Seiten das Ziel schon gehalten haben. **15 Sekunden vor dem Wechsel**
erscheint das nächste Ziel für dich und den Computer.

Nach **75 Sekunden** entscheidet die längere Besitzzeit. Bei Gleichstand
wechselt das Ziel ohne Rundensieg. Die erste Seite mit **zwei Rundensiegen**
gewinnt. Zum Rundenwechsel bleiben Trupps, Aufträge, Nachschub, Munition und
eroberte Gräben erhalten. Für die Einnahme gelten die zehn Sekunden der
Grabenherrschaft. Alle gehaltenen Gräben liefern weiter Nachschub und
erhöhen die [Munitionslieferung](#artilleriemunition).

### Kampagne „Die Somme“

Im Hauptmenü kannst du vor jeder Mission die Seite wählen. Ein Sieg bringt
einen Stern und schaltet die nächste Mission frei. **Weiter** beginnt sie
direkt. Unter **Zur Auswahl** kannst du freigeschaltete Missionen wiederholen.
Der höchste Sternestand pro Mission bleibt lokal in `user://somme.cfg`
gespeichert und gilt für beide Seiten und alle Schwierigkeitsstufen.
Jeder Versuch beginnt mit einer neuen Aufstellung.

| Ort | Siegziel | Zusatzstern für Tempo | Zweiter Zusatzstern |
| --- | --- | --- | --- |
| La Boisselle | A in 90 s erreichen | höchstens 45 s | Vorher B erreichen |
| Beaumont-Hamel | In 240 s mindestens zwei Gräben 15 s durchgehend halten | höchstens 90 s | Am Ende B halten |
| Longueval | In 150 s zwei Starttrupps jeweils über A nach B führen | höchstens 75 s | Alle drei Starttrupps über A führen |
| Serre | Mit drei Zügen beginnen und innerhalb von 300 s B für 30 s halten | höchstens 105 s | Am Ende auch A oder C halten |
| Pozières | Grabenherrschaft mit 300 Punkten gewinnen | höchstens 210 s | Am Ende alle drei Gräben halten |

Die beiden Zusatzsterne zählen nur bei einem Sieg. La Boisselle und
Longueval spielst du ohne Gegner. In Beaumont-Hamel und Pozières lohnt
sich der Blick auf die Ausbildung in der Kaserne. Der Spielablauf der
Kampagne und die [historischen Schauplätze](Somme-1916.md) sind getrennt
dokumentiert.

### Ton und Lautstärke

![Tonmenü mit Gesamtregler und zehn einzeln schaltbaren Spuren](screenshots/spiel/ton.png)

**F4** öffnet die Tonregler im Hauptmenü und im Spiel. Du findest sie
auch unter **Ton** im Startmenü und während der Pause. Die Partie wartet,
bis du **Fertig** oder **Esc** wählst. War sie vorher pausiert, bleibt sie
angehalten.

- Der obere Schalter und Regler gelten für den gesamten Spielton.
- Jede der zehn Spuren hat einen Schalter, einen Regler von 0 bis 100 Prozent
  und **Anhören**. Klicke erneut, um weitere Aufnahmen zu hören. Beim
  Abschalten bleibt der eingestellte Wert erhalten. Redoubt speichert
  die Mischung beim Schließen in `user://ton.cfg`.
- **Explosionen** und **Gefechtsgeräusche** lassen sich getrennt regeln.
  Den Abschuss deiner Artillerie hörst du über **Gefechtsgeräusche**,
  den Einschlag über **Explosionen**. Das gilt auch für Ziele außerhalb
  deiner Sicht. Der Klang verrät dir dabei nicht, ob du etwas getroffen hast.
  Beim ersten Start mit einer älteren Einstellung übernehmen beide
  Spuren den bisherigen Wert für **Fernes Gefecht**, auch bei Stummschaltung.
- Unter **Befehlsbestätigung** hörst du „Jawohl!“, „Verstanden!“, „Zu Befehl!“,
  „Bestätigt!“ und „Ausgeführt!“. Beim Losmarschieren, Vorrücken oder
  Patrouillieren hörst du stattdessen „Los, los, los!“ oder „Schnell!“
  in je drei Aufnahmen. Die Spur **Bewegungsrufe** übernimmt anfangs den Pegel
  und die Stummschaltung der bisherigen Befehlsbestätigung. Danach kannst
  du beide Spuren unabhängig einstellen.
- Ein Einschlag rechts im Bild ist rechts zu hören. Drehst du die Karte,
  wandert der Klang mit. Beim Herauszoomen klingen Geräusche entfernter.
  Auch Schritte, Ausrüstung, die deutschen Stimmen, der Warnpfiff und
  die Glocken bei Einnahme und Verlust kommen aus der jeweiligen Richtung.
- Aus der Nähe hörst du den Unterschied zwischen Gras, Wegen und weichem
  Boden. Alle Stimmen funktionieren offline.
  Im Hintergrund wechseln sich drei Klavierstücke in Stereo ab.
  Bei umkämpften Zielen wird die Musik lauter.

Für den Richtungseindruck eignen sich Kopfhörer oder zwei getrennte
Lautsprecher. Die Hörproben im Menü spielen die einzelnen Aufnahmen
ohne die Entfernung auf der Karte ab.

### Grabenherrschaft

![Pozières im Spiel mit sechs Sekunden bis zur Einnahme von Graben C](Grabenherrschaft.png)

*Die Kopfleiste zeigt, dass du C in sechs Sekunden einnimmst. Der Gegner braucht für A
noch neun Sekunden.*

Auf beiden Karten ersetzen drei zusätzliche Gräben im Mittelfeld die
bisherigen Zonen. Jeder hat sieben zusammenhängende Felder und drei
Ausstiege mit Leitern an beiden Wänden. Nur Bodentrupps **im markierten
Abschnitt** zählen. Sanitäter nehmen keine Gebiete ein und verhindern
auch keine gegnerische Einnahme. Ein anderer Trupp genügt. Weitere Trupps verkürzen die Zeit
zur Einnahme nicht.

1. Wähle deine Trupps. **Rechtsklick oder Ctrl-Klick auf A, B oder C** oben, auf dem
   Spielfeld oder auf der Minikarte erteilt den Auftrag. Linksklick auf
   den Buchstaben zentriert die Kamera. Unten siehst du drei Sekunden
   lang, wie viele Trupps den Auftrag angenommen haben. Bei fehlender
   Auswahl steht dort, was du als Nächstes tun kannst.
   Ein Rechtsklick auf den Boden bleibt ein gewöhnlicher Zielbefehl.
2. Der Ring um den Buchstaben zeigt den Fortschritt. Unter der Raute oben
   stehen während der Einnahme **Du** oder **Gegner** und die verbleibenden
   Spielsekunden. Bei gleichzeitiger
   Anwesenheit beider Seiten erscheint ein **!**. Wird der Graben leer
   oder umkämpft, beginnen die zehn Sekunden beim nächsten Versuch von vorn.
3. Ein eroberter Graben liefert auch nach dem Abzug und während einer
   gegnerischen Einnahme **1 Punkt und 3 Nachschub pro Sekunde**. Er öffnet
   ein Baugebiet und erhöht jede [Munitionslieferung](#artilleriemunition) um 1.
   Erst eine abgeschlossene Rückeroberung wechselt den Besitz.
   Ein eingestürztes Feld bleibt Teil des Ziels und verliert seine Deckung.
4. Die Anzeige oben zeigt Punkte und Punkte pro Sekunde. Nach jeder
   Spielsekunde zählen alle gerade gehaltenen Abschnitte. Erreicht
   mindestens eine Seite 300, gewinnt die höhere Punktzahl dieser Wertung.
   Bei Gleichstand endet die Partie unentschieden. Ein Punkt unter dem
   Buchstaben markiert eigenen Besitz, ein Kreuz den des Gegners. Ein
   Besitzwechsel wird kurz eingeblendet. Die Auswertung zeigt, wie viele
   Punkte jede Seite in jedem Graben erzielt hat.

### Gelernte KI ein- und ausschalten

Der Schalter **Gelernte KI** im Hauptmenü und in der Pause gilt für beide
Seiten. Redoubt merkt sich die Einstellung und das Gerät auf diesem Mac.
**Aus** ist voreingestellt. Der klassische Gegner behält alle drei Stufen,
**F2** regelt weiterhin die Autonomie jedes Trupps. Die freie Übung bleibt
gegnerfrei. Im Heft kannst du nur in einer Herausforderung einen Gegner wählen.

**Ein** erlaubt einem mitgelieferten Modell, die erreichbaren Ziele zu
bewerten. Stellst du etwa mit **F2** die Vorgabe auf **Eigenständig** und
einen einzelnen Trupp auf **Manuell**, entscheidet das Modell nur für die
freien Trupps auf Stufe 4 und den Computergegner. Eigene Aufträge, Halt und
Stellung bleiben gültig. Bau, Ausbildung und der Angriff auf das gegnerische
HQ bleiben bei dir.

**Automatisch** verwendet derzeit die **CPU**. Mit **GPU** kannst du auf
Apple Silicon Metal wählen. Unter dem Schalter stehen das tatsächliche
Gerät und die Modellkennung oder der Grund für den Wechsel zur CPU oder
zur klassischen Planung. Bis zur Freigabe eines Modells enthält der
Standardexport keine Gewichte. Das Spiel lädt nichts nach und trainiert
während des Spielens nicht.

### Autonomie der eigenen Bodentrupps

Wähle die Vorgabe im Hauptmenü. Im Spiel öffnet **F2** oder ein Klick
oben auf **Autonomie** das Menü und hält die Zeit an. Sind Trupps markiert,
änderst du zunächst nur diese Auswahl. **Tab** wechselt zwischen Auswahl
und Vorgabe. Ein Klick oder **1 bis 4** bestätigt die neue Stufe.
Oben zeigt **Eigene Stufe**, wie viele ausgewählte Trupps eine eigene Einstellung haben.
**0** lässt die gewählten Trupps wieder der Vorgabe folgen.
Unter **Wenn ein Offizier fällt** stellst du den
[Führungswechsel](#wenn-der-offizier-fällt) für deine Seite ein.
Diese Wahl gilt unabhängig von der Autonomiestufe.

| Stufe | Verhalten freier Trupps |
| --- | --- |
| 1 · Manuell | Du gibst die Marschbefehle. Freie Trupps verteidigen sich am Platz und können einen Schritt zur Seite gehen, um den Weg freizugeben. |
| 2 · Schutz | Bei Gefahr suchen sie erreichbare Deckung oder einen Unterstand. |
| 3 · Unterstützt | Neue Trupps verteilen sich und achten auf Abstand. Pioniere reparieren und Sanitäter suchen in der Nähe nach Verwundeten. Dies ist die Startvorgabe. |
| 4 · Eigenständig | Freie Bodentrupps wählen erreichbare Ziele, verstärken umkämpfte Abschnitte und verteidigen im HQ-Gefecht bei Bedarf die Basis. |

Auf den Stufen 1 bis 3 brauchen auch neu ausgebildete Trupps deinen
Auftrag, um einen der Zielgräben zu erobern. Wähle sie aus und klicke
mit rechts auf A, B oder C.

Bei der **Grabenherrschaft** behalten freie Trupps auf Stufe 4 unterwegs
in der Regel ihren Zielgraben. Sie können umplanen, wenn der Weg versperrt
ist oder sie bei drei Prüfungen in Folge dem Ziel nicht näher kommen.
Gehört der Zielgraben bereits dir, können sie sich einem noch offenen
oder gegnerischen Abschnitt zuwenden.
Ein Wechsel bleibt auch möglich, wenn du gerade einen anderen Graben
verlierst oder vor der letzten gegnerischen Wertung nur noch ein anderes
Ziel rechtzeitig erreichbar ist.

**Bau und Ausbildung bleiben bei dir.** Auch bei Stufe 4 gibst du den
Angriff auf das gegnerische HQ selbst in Auftrag. Links stehen automatische
Ziele als „Auto · A“ oder „Auto · HQ“. Die Haltung unter A, K und L ist
eine eigene Einstellung. Feste Stellungen und Flugzeuge behalten ihre
bisherige Steuerung.

Ein gültiger direkter Befehl ersetzt die laufende Aufgabe und gilt bis
zum Abschluss. Warnungen bleiben aktiv. Eine Patrouille läuft bis zum
Gegenbefehl. **S** und **V** binden Trupps bis zu einem neuen Befehl
oder der Freigabe mit **J**. **T** behält die Verteilung nach dem Rückzug
auf allen Stufen bei. Mit J kannst du auch diese Verteilung freigeben.
Für eine Hausbesatzung bleibt **E** der Auszug. Beim Neustart bleibt
die Vorgabe erhalten, Ausnahmen für einzelne Trupps entfallen.

Nach **D** (Deckung) oder **Z** (Einnahme) sichern freie Trupps auf den
Stufen 1 bis 3 die erreichte Position. Ab Stufe 2 dürfen sie bei Gefahr
kurz Schutz suchen und kehren danach zurück. Auf Stufe 4 können sie nach
Abschluss ein neues Ziel wählen. Zugmitglieder folgen nach einem solchen
Einzelauftrag wieder dem Offizier. Mit **V** bindest du sie am Ort.

### Computergegner

**Leicht**, **Normal** und **Schwer** beziehen sich nur auf den Gegner.
Er plant auf „Leicht“ alle vier Sekunden, auf „Normal“ alle zwei Sekunden
und auf „Schwer“ jede Sekunde neu. Auf allen Stufen
gelten dieselben Sichtregeln, Baukosten und Einheitenwerte. Im HQ-Gefecht
wägt er Gebietskontrolle, Schutz der Basis und den Abschluss der Partie ab.
Bei neuen Aufträgen kann er einen freien Trupp in eine eigene Zone
schicken, wenn der Weg dorthin weniger Zeit kostet als der Weg in eine
gegnerische Zone. Unterwegs behält er ein erreichbares Ziel in der Regel
bei. In der Grabenherrschaft kann er einen weiteren Trupp zu einem
freien Abschnitt umleiten, wenn der bisherige bereits Verstärkung erhält.

Auf „Normal“ und „Schwer“ variiert er den Zeitpunkt für die ersten Spezialisten und
bestellt bei Bedarf Verstärkung, sobald die Kaserne frei wird. Auf „Schwer“
berücksichtigt er zusätzlich, wer beim aktuellen Punktetempo zuerst
gewinnen würde. Gegnerische Befehle und unsichtbare Trupps bleiben geheim.

## Üben und Tastenbelegung

Mit **Steuerung lernen** im Hauptmenü gelangst du direkt zur geführten
Aufgabe **Zwei Abschnitte** in Beaumont-Hamel. Vom anfänglichen Fokus
auf Beaumont-Hamel kommst du mit **↑** und **Eingabe** dorthin. Du spielst
die gewählte Seite mit **Unterstützt** ohne Computergegner. Nach der
Rückkehr kannst du die Aufgabe wiederholen oder selbstständig lösen.
Deine Einstellungen für das nächste Gefecht bleiben erhalten.

Unter **Üben** kannst du frei spielen oder eine vorbereitete Aufgabe
auswählen. Die Uhr läuft erst nach **Losspielen** oder deiner ersten
Prognose. Während einer Abfrage und in der Pause steht die Spielzeit still.

### Übungsheft

Blättere mit **‹** und **›** durch das Heft. Wähle **Geführt** für
Hinweise zur Bedienung oder **Selbstständig** für die eigene Lösung.
Bei **Herausforderung** liefert **Neue Lage** einen anderen Startwert.
Mit **R** wiederholst du die aktuelle Lage auf derselben Seite.

| Aufgabe | Karte | Worauf es ankommt |
| --- | --- | --- |
| Zwei Abschnitte | Beaumont-Hamel | Sichere zwei Abschnitte in der vorgegebenen Reihenfolge. |
| Trommelfeuer | La Boisselle | Prüfe den Feuerauftrag in der Befehlsleiste und beende ihn auf das Signal. |
| Sperrfeuer | La Boisselle | Verbinde die beiden Marken. Im selbstständigen Lauf bestätigst du auf der Minikarte und verwirfst eine zweite Vorschau mit **Esc** oder Rechtsklick. |
| Hinterhalt | Longueval | Vergleiche deine Einschätzung mit der Gegensicht. Erst nach der Eingabe ist **F3** verfügbar. Mit Computergegner folgt der Vergleich im Ergebnis. |
| Infanteriemassenangriff | Serre | Halte B 30 Sekunden und erreiche anschließend C. Wechsle im Heft oder nach dem Versuch zwischen drei Zügen und denselben 39 ungebundenen Einheiten. |
| Wettlauf um 300 | Serre | Schätze den Ausgang bei unverändertem Besitz. Die spätere Partie kann anders ausgehen. |
| Der längere Weg | Longueval | Vergleiche die Wegvorschauen vor dem Start. Die Auswertung nennt beide Wegzeiten in Spielschritten. |
| Führungswechsel | Serre | Wähle Zug und freien Offizier gemeinsam oder nutze **!** in Sichtweite. Ohne freien Offizier kannst du Ersatz bestellen. Erst die Übergabe zählt. |
| Halt und Freigabe | La Boisselle | Prüfe nach **J**, welche Aufträge bestehen bleiben. Im F2-Menü wechselt **Tab** von der Auswahl zur Seitenvorgabe. |
| Sanitätsdienst | Longueval | Vergleiche im selbstständigen Lauf Stufe 1 mit Stufe 3. Die Auswertung zeigt Wartezeit, Abschluss und Eingriffe. |
| Feindkontakt auf dem Marsch | Serre | Führe Zug 1 mit dem Offizier und mindestens sechs der acht Trupps zu Punkt 1. Der [Zugvergleich](#zugvergleich-in-serre) zeigt Dauer, Verluste, Kampfkraft und Wiederanschluss. |
| Überschlagendes Vorgehen | Serre | Lass den Offizier entscheiden, wann die Gruppen einander ablösen. Vergleiche beim [Sprungwechsel](#sprungwechsel-in-serre) alle vier Taktiken mit und ohne frühe Aufklärung. |

Die Herausforderungen „Zwei Abschnitte“, „Hinterhalt“, „Infanteriemassenangriff“
und „Wettlauf um 300“ bieten zusätzlich einen klassischen Computergegner.
Die [Kartenquellen und Abweichungen](Somme-1916.md) und die
[Prüfergebnisse](Abnahme.md) beschreiben die Übungslagen.

![Wegvergleich in Longueval mit zwei gleich weit entfernten Zielen und den tatsächlichen Wegvorschauen](Wegvergleich.png)

#### Erste Aufgabe

Wähle **Übungsheft → Zwei Abschnitte**. In Beaumont-Hamel stehen auf
beiden Seiten je zwei Infanterietrupps, das HQ und eine fertige Kaserne
bereit. Die Aufstellung dient der Übung. Für die Aufgabe gelten die
Regeln der Grabenherrschaft. In der Ausgangslage hast du 90 Spielsekunden
für die beiden angezeigten Ziele. Wähle die Startseite, die Autonomie
und eine der drei Übungsarten.

| Übungsart | Ablauf |
| --- | --- |
| Geführt | Sichere B und dann A. Die obere Leiste zeigt den nächsten Schritt und erklärt die Bedienung. |
| Selbstständig | Spiele dieselbe Lage mit Startwert 1916 ohne Lösungshinweise. Beide Übungsarten laufen ohne Computergegner. |
| Herausforderung | Mit **Neue Lage** wechselst du Startplätze und Ziele. Spiele ohne Gegner oder wähle den klassischen Gegner auf Leicht, Normal oder Schwer. |

In der geführten Aufgabe markiert ein goldener Ring den ersten Trupp auf
der Karte und der Minikarte. Klicke ihn auf der Karte an. Nun siehst du
die markierte Zielraute. Ist der erste unterwegs zu B, kannst du den zweiten
schon zu A schicken. Die Anleitung erkennt beide Aufträge und zeigt die
Restzeit an, sobald die Einnahme beginnt.

**F2** regelt die eigenen Trupps unabhängig vom Gegner. **F3** ist nur
ohne Computergegner verfügbar. Der Auftrag bleibt bei der Startseite.
Mit **Leertaste** pausierst du, mit **Zeitlupe** halbierst du das Tempo.
**R** stellt die Startseite, Aufstellung, Autonomie und den Startwert
wieder her. Nach dem ersten Ziel kannst du in der Pause oder nach dem
Versuch **Nur Ziel 2** wählen. Dann gehört dir B bereits und du hast
45 Spielsekunden. **Gesamtaufgabe** führt zum vollständigen Versuch,
**Zur Auswahl** zurück ins Heft.

Die Auswertung zeigt die erreichten und verfehlten Ziele, die Spielzeit,
die verlorenen Bodentrupps der Startseite und die Anzahl deiner
Befehlseingaben. Eine lokale Bestzeit zählt nur für die gelöste
Gesamtaufgabe. Übungsart, Version, Startseite, Startwert, Gegner und
Autonomiestufe werden getrennt verglichen. Ein Seitenwechsel, Zeitlupe
oder eine Änderung der Autonomie im laufenden Versuch schließen eine
Bestzeit aus. Menschliche Versuche fließen nicht ins KI-Training ein.

### Freie Übung

Wähle **Üben → Freie Übung**, eine Karte, deine Startseite und **Übung
starten**. Auf allen fünf Karten führst du beide Seiten. Jede hat ein HQ und
**drei vollständige Züge**. Zu jedem Zug gehören ein Offizier, sechs
Infanterietrupps, zwei Flammenwerfer, zwei Scharfschützen, ein Pionier
und ein Sanitäter.

Zeige auf ein Zugschild, um die Mitglieder auf der Karte hervorzuheben.
Klicke auf das Schild oder die Zugzeile links, um den Zug auszuwählen.
**Umschalt + Klick** fügt ihn zur Auswahl hinzu. Ist der Zug schon vollständig
ausgewählt, entfernt ihn derselbe Klick wieder. Ein Doppelklick zentriert
die Kamera. Beide Anzeigen zählen den Offizier mit. Einzelne Trupps
wählst du auf der Karte.
Mit **F3** oder **Seite wechseln** oben im Bild übernimmst du die andere
Seite. Die Kamera bleibt am Ort. **H** bringt dich zum aktiven HQ.
Du siehst die Karte aus Sicht der aktiven Seite. Beim Wechsel wird die
Auswahl aufgehoben. Beide Seiten behalten ihre Befehle, ihre sechs
Auswahlgruppen und ihre eigenen F2-Einstellungen.

Es gibt keine Gegner-KI, kein Zeitlimit und keine Siegbedingung. Die
Trupps reagieren weiter entsprechend ihren Aufträgen und ihrer Autonomie.
Nachschub und Artilleriemunition sind beidseits unbegrenzt. Baugebiete,
Bauzeiten und die Dauer der Ausbildung bleiben gleich. Besetze A oder B, um weiter vorn
zu bauen. **R** stellt die sechs Züge wieder her und wechselt zurück zur
Startseite. Über **Esc** und **Zur Auswahl** kommst du ins Hauptmenü.

#### La Boisselle am 1. Juli 1916

![Lochnagar mit hellem Kreiderand, kleinen Trichtern und Graben](../Game/LaBoisselle.png)

Südlich der Dorfruinen liegt der **Lochnagar-Krater**. Auf der
Minikarte erkennst du ihn am hellen Ring um die dunkle Mulde. Wähle
ein Ziel auf der anderen Seite und verfolge den gestrichelten Weg.
Bodentrupps können über den Rand laufen, die Mulde bleibt gesperrt.
Am Rand gibt es weder Bauplätze noch den Deckungsbonus der kleinen
Trichter. Die [Rekonstruktion](Somme-1916.md#la-boisselle--1-juli-1916-vormittag)
erklärt, welche Geländemerkmale für den Vormittag belegt sind.

### Tastenbelegung

**F1** öffnet die Hilfe im Menü und im Spiel. Du kannst auch oben rechts
auf **Tasten** oder **F1** klicken. Beim ersten Öffnen siehst du **Erste
Handgriffe**. Mit **Tab** oder einem Klick wechselst du zwischen der
Kurzhilfe und **Alle Tasten**. Deine letzte Ansicht bleibt bis zum
Beenden des Spiels ausgewählt. Beim Nachschlagen pausiert
das Spiel. **F1**, **Esc** oder **Schließen** bringen dich zurück. Eine
vorher schon pausierte Partie bleibt angehalten.

[Tastenbelegung für macOS als PDF zum Ausdrucken](../output/pdf/Redoubt-Tastenbelegung.pdf)

## Schnellstart im Gefecht

Wähle für deine erste Partie **Beaumont-Hamel**, eine Seite und die
Schwierigkeit **Leicht**. Wähle **HQ-Gefecht** und klicke auf **Partie starten**.
Lies die Einweisung in Ruhe. Mit **Losspielen** beginnt die Partie.

Oben im Menü kannst du zwischen
nativem Vollbild und kleineren Fenstern bis 1024 × 640 wechseln. F11 wechselt
auch im Spiel den Modus.

Rechts neben **Tasten** stellst du die maximale Bildrate ein. Redoubt
startet mit **30 FPS**, um Energie zu sparen. Für flüssigere Bewegungen
kannst du **40 FPS** oder **60 FPS** wählen. Die Auswahl bleibt
nach dem Beenden gespeichert. Spieltempo, Auflösung und Effekte bleiben gleich.

1. Wähle Trupps mit Linksklick oder ziehe einen Rahmen auf. Umschalt fügt
   Trupps hinzu oder entfernt sie. Q wählt alle einsatzbereiten mobilen Einheiten.
   Am Boden erkennst du eigene Trupps am türkisen Ring. Bei der Auswahl
   wird der Ring heller und ein Lichtreflex wandert um den Trupp.
2. Rechtsklick oder Ctrl-Klick gibt ein Ziel vor. Mit S hältst du an.
   Bewaffnete Fußtrupps kämpfen auch unterwegs und ziehen danach weiter.
   Ein Klick mit der rechten Maustaste
   auf einen Gegner gibt dessen Feld Vorrang. Mit V hältst du die Stellung,
   mit D schickst du die Trupps in die nächste freie Deckung. Zum Vorrücken
   drückst du M und klickst ein Ziel an. Für eine Patrouille drückst du U
   und klickst nacheinander zwei Punkte an.
3. Drücke Z für die nächste erreichbare freie oder gegnerische Kontrollzone.
   Für ein bestimmtes Ziel klickst du neben **Einnehmen** auf den Buchstaben.
   Du findest die Buchstaben für einzelne Trupps unter **Mehr**, für Zugaufträge unter **Zug**.
   Du startest mit 340 Nachschub und erhältst 5 pro Sekunde. Jedes eigene
   Gebiet bringt weitere 3 pro Sekunde, öffnet einen Baubereich und
   erhöht die [Munitionslieferung](#artilleriemunition) um 1.
4. Drücke **N** und klicke ins markierte Gebiet, um eine Kaserne zu bauen.
   Umschalt hält die Baukarte aktiv. Rechtsklick oder Esc bricht die
   Vorschau kostenlos ab. Klicke nach acht Sekunden die fertige Kaserne an.
   Im Menü neben der Kaserne reihst du mit **+1**, **+5** und **+10**
   Trupps zur Ausbildung ein. Unten siehst du die Warteschlange.
   Unter **Ausrücken** wählst du mit einem Klick oder **G**, wie sich neue
   Trupps ab Stufe 3 verteilen. **S** stoppt die Automatik für die Auswahl,
   **J** gibt die Trupps wieder frei.
5. Baue mit **Umschalt + N** eine Waffenfabrik. Klicke die fertige Fabrik
   an und bestelle mit **6**, **7** oder **8** ein Geschütz. Du kannst es
   nach der Ausfahrt selbst verlegen oder die Aufstellung abwarten.
6. Baue mit **9** einen Flugplatz. Klicke den fertigen Platz an und
   bestelle mit **0** einen Doppeldecker. Nach dem Herausrollen wartet
   er auf deinen ersten Auftrag und kehrt dann immer hierher zurück.

![Pozières im Spiel](../Game/Pozieres.png)

## Gruppen und Befehle

Links stehen deine sechs **Gruppen**, darunter die **Züge** und die
[Gebäude](#einheiten-und-bauten). Jeder Zug hat eine Zeile mit Stärke
und Auftrag. Bei vielen Zügen und Gebäuden blätterst du mit dem Mausrad,
dem Trackpad oder den beiden Pfeilen neben der Überschrift. Der Pfeil oben klappt
die Seitenleiste ein und aus.

1. Wähle Einheiten auf der Karte mit Klick oder Rahmen. Halte **Umschalt**
   gedrückt, um einzelne Einheiten hinzuzufügen oder aus der Auswahl zu nehmen.
2. Klicke auf **+** in einem der sechs Gruppenplätze. Eine Einheit kann
   in mehreren Gruppen sein. Die Zahl neben dem Bild zählt die Mitglieder.
   Zwei überlappende Bilder kennzeichnen eine Gruppe mit verschiedenen Einheitentypen.
3. Klicke auf einen belegten Platz, um die Gruppe auszuwählen. Mit
   **Umschalt** fügst du eine weitere Gruppe hinzu. Ein Doppelklick auf
   eine Zeile oder einen Platz zentriert die Kamera auf der Auswahl.
4. Rechtsklick auf einen belegten Platz ersetzt seine Mitglieder durch
   die aktuelle Auswahl. **×** löst die Gruppe auf. Die Einheiten bleiben
   erhalten und führen ihre Aufträge weiter.

Auf dem Mac speichert **⌘ + 1–6** die Auswahl, **⌥ + 1–6** ruft sie ab.
Die Ziffern bedienen Baukarten und die Produktion im gewählten Gebäude. **Q** wählt alle
mobilen Einheiten. Verluste und abgebaute Stellungen verschwinden aus
allen Gruppen. Beim Neustart sind die Plätze wieder frei.

**Zug auswählen.** Halte **Z** gedrückt und tippe die Zugnummer.
**Z + 1** bis **Z + 9** wählen die ersten neun Züge, **Z + 0** den
zehnten. Mit **Umschalt** kannst du wie beim Klick einen Zug hinzufügen
oder abwählen. Eine freie Nummer lässt deine Auswahl unverändert.
Tippst du **Z** allein an, erteilst du beim Loslassen den Einnahmebefehl.

In der Übersicht tragen dicht beieinander stehende eigene Trupps die
Nummer ihres Zugs. Schild und Seitenleiste zeigen seine Stärke einschließlich
Offizier. Bei einer Teilauswahl steht dort zum Beispiel **3/13** für drei
ausgewählte Mitglieder von dreizehn. Ein hell hinterlegtes Schild kennzeichnet den ganzen
ausgewählten Zug. Helle Rahmen markieren die Auswahl auf der Minikarte.
Beim Heranzoomen siehst du wieder die Einzeltrupps.

![Serre mit drei Zügen. Der zweite Zug ist vollständig ausgewählt.](Serre-Auswahl.png)

### Befehlsleiste

Am unteren Bildschirmrand erscheinen von links nach rechts die Bereiche, die zu
deiner Auswahl passen. Die Taste steht jeweils rechts auf der Schaltfläche.
Zeige auf einen ausgegrauten Befehl, um den Grund zu erfahren.

| Bereich | Was du dort findest | Menü |
| --- | --- | --- |
| **Allgemein** · Türkis | **Halt**, **Angreifen** und persönliche Befehle wie **Vorrücken**, **Deckung**, **Stellung** und **Freigeben**. | **Mehr** enthält zusätzliche Einzelbefehle, die Zielbuchstaben und bei gemischter Auswahl Befehle für einzelne Truppengattungen. |
| **Spezialfähigkeiten** · Grün | Zum Beispiel **Versorgen** beim Sanitäter, **Reparieren** beim Pionier, **Hinterhalt** und **Bajonett** bei der Infanterie oder die Feuerbefehle der Artillerie. | **Weitere** zeigt die übrigen Fähigkeiten der ausgewählten Trupps. |
| **Offizier** · Gold | **Position**, **Verteidigen**, **Patrouille**, **Einnehmen** und **Rückzug** für den Zug. | Unter **Zug** wählst du Zielbuchstaben und Marschtaktik und verwaltest den Verband. Bei Teilauswahl heißt das Menü **Zug verwalten**. |

**Wer marschiert?** Wählst du einzelne Trupps, steht **M** als **Vorrücken**
unter **Allgemein**. Wählst du den führenden Offizier allein oder seinen
ganzen Zug, steht **M** als **Position** unter **Offizier**. Klicke dann
auf das Ziel. **Esc** oder Rechtsklick bricht die Vorschau ab.
Auch **Patrouille**, **Einnehmen** und **Rückzug** wechseln mit dem Empfänger
den Bereich. Bei einem Untergebenen erreichst du die Verteidigung des
ganzen Zugs über **Zug verwalten → Gebiet verteidigen**.

**Wie viele folgen?** Die Zahl auf einer Schaltfläche zeigt, wie viele
Einheiten der Befehl anspricht. Bei wenig Platz findest du die Zahl im
Hinweis, wenn du auf den Befehl zeigst. **Freigeben** zählt die Trupps, deren Halt,
Stellung oder Verteilung nach einem Rückzug du aufheben kannst. Laufende
Märsche bleiben erhalten. Im Offiziersbereich oder im Hinweis zum Zugauftrag
bedeutet **12 von 13** zum Beispiel, dass ein Mitglied noch einen
persönlichen Auftrag hat.

**Zug und Geschütze zusammen.** Die vier Feuerbefehle bleiben direkt
erreichbar. Klicke auf **Trommelfeuer** und einen Graben, dann auf
**Position** und das Ziel für den Zug. Die weiteren Zugaufträge findest
du bei dieser Auswahl unter **Zug**. **Esc** schließt ein offenes Menü.

Auf der Karte zeigt das Symbol am Mauszeiger, was ein **Rechtsklick**
oder **Ctrl-Klick** an dieser Stelle bewirkt. Über einem freien Haus
steht beispielsweise **Besetzen**, mit gedrückter **Alt**-Taste
**Angreifen**. Bei einer gemischten Auswahl weist **+ Verlegen** auf
die zusätzliche Bewegung der Geschütze hin. Ob der Weg frei ist, prüft
das Spiel beim Erteilen des Auftrags.

**Halt S** gilt für die gesamte Auswahl. Mit **C** oder dem Fadenkreuz
links neben **Allgemein** zentrierst du die Kamera auf die Auswahl.
**Feuer einstellen** betrifft nur feuernde Geschütze der Auswahl.
**Alle Geschütze · Feuer aus** ganz links beendet alle eigenen Feueraufträge,
auch außerhalb der Auswahl. Die Zahl nennt die betroffenen Stellungen.

| Drei Geschütze und zwei Fußtrupps | Sanitäter mit dem Zeiger über einem Verwundeten |
| --- | --- |
| [![Die Zahlen vor den Befehlen zeigen drei Geschütze, zwei Fußtrupps und fünf Einheiten für Halt.](screenshots/spiel/befehlsleiste.png)](screenshots/spiel/befehlsleiste.png) | [![Am verwundeten Trupp erscheint ein grünes Kreuz mit dem Hinweis Versorgen.](screenshots/spiel/versorgen.png)](screenshots/spiel/versorgen.png) |

| Taste | Schaltfläche | Wirkung |
| --- | --- | --- |
| F | Angreifen | Einheiten bevorzugen sichtbare Flammenwerfer in Reichweite. Sonst wählen sie den nächsten angreifbaren Gegner. Bei Sichtverlust oder Ausschaltung endet die Verfolgung. Artillerie behält das gewählte Feld als Ziel. |
| G | [Graben stürmen](#grabenangriff-und-trommelfeuer) | Die Auswahl greift den nächsten erreichbaren gegnerischen Graben an. Bei ausgewählter Kaserne ändert G weiterhin das Verhalten der Rekruten beim Ausrücken. |
| Umschalt + G | Grabenangriff aller Züge | Jeder geführte Zug mit freien Sturmtrupps greift die nächste erreichbare Linie an. Die Auswahl bleibt erhalten. |
| M | Vorrücken / Position | Ziel anklicken. Trupps halten zum Kampf an und setzen den Marsch anschließend fort. Für einen geführten Zug gilt die [Zugtaktik](#taktik-bei-feindkontakt). |
| U | Patrouille | Zwei Punkte anklicken. Die Trupps laufen zum ersten Punkt und wechseln dann zwischen beiden Punkten hin und her. |
| I | Sperrfeuer | Eine Linie ziehen oder zwei verschiedene Felder anklicken. Esc oder Rechtsklick verwirft die Vorschau. |
| V | Stellung | Am aktuellen Platz bleiben, selbstständig verteidigen und bis zum nächsten Auftrag niemanden verfolgen. |
| D | Deckung | Jeder Bodentrupp sucht den kürzesten freien Weg zu einem Graben, Granattrichter oder Dorfgebäude. |
| Umschalt + H | [Hinterhalt](#hinterhalt) | Einen Trichter oder ein Dorfgebäude wählen. Ein Infanterietrupp wartet dort verborgen auf den ersten Gegner im Nachbarfeld. |
| Z | Einnehmen | Die Gruppe sucht die nächste erreichbare Zone, die der eigenen Seite noch nicht gehört. |
| Z + Ziffer | Zug auswählen | Z halten und die Nummer drücken. Die 0 steht für Zug 10. |
| T | Rückzug | Fußtrupps gehen direkt zu ihren Plätzen im eigenen Graben. Bewaffnete Trupps feuern unterwegs weiter. Doppeldecker fliegen zurück. Feste Stellungen bleiben stehen. |
| Umschalt + T | Gesamtrückzug | Alle eigenen einsatzbereiten Fußtrupps ziehen sich zurück, auch ohne Auswahl. Ersetzt auch persönliche Aufträge. Geschütze und Flugzeuge behalten ihre Aufträge. |
| S | Halt | Beendet laufende Aufträge. Bodentrupps verteidigen sich weiter, Doppeldecker kehren zurück. |
| J | Freigeben | Löst Halt, Stellung oder Verteilung nach dem Rückzug. Die Trupps folgen wieder dem Offizier oder ihrer Autonomie. Laufende Märsche und Patrouillen bleiben erhalten. |
| F2 | Autonomie | Stufen 1 bis 4 für Vorgabe oder Auswahl. 0 entfernt Ausnahmen. |
| F3 | Seite wechseln | Beim Üben ohne Computergegner die andere Seite übernehmen. |
| F4 | Ton | Gesamten Ton und einzelne Effekte ein- oder ausschalten, anhören und regeln. |
| X | [Bajonett](#bajonett) | Schaltet die manuelle Einstellung für die ausgewählte Infanterie um. |
| C | Zentrieren | Richtet die Kamera auf die Auswahl und passt bei Bedarf den Zoom an. |

### Einen Zug führen lassen

Jede Seite kann **zehn Züge** gleichzeitig führen. Ein voller Zug
besteht aus **zwölf Trupps und einem Offizier**. Nach der Auflösung
eines Zugs wird seine Nummer wieder frei. Die übrigen Züge behalten
ihre Nummern.

#### Zugvorlagen

Wähle in der **Kaserne** unten im seitlichen Menü **Offizier + Zug
zusammenstellen**. Während du planst, pausiert die Partie. Ein Klick
auf den Vorlagennamen öffnet die Liste.

| Vorlage | Infanterie | Scharfschützen | Pioniere | Sanitäter | Flammenwerfer |
| --- | ---: | ---: | ---: | ---: | ---: |
| Schützenzug | 8 | 2 | 1 | 1 | 0 |
| Sturmzug | 8 | 0 | 1 | 1 | 2 |
| Pionierzug | 7 | 1 | 3 | 1 | 0 |

![Zugplanung in der Kaserne mit der Vorlage Schützenzug.](screenshots/spiel/zugvorlage.png)

Passe eine Vorlage an oder beginne mit **+ Eigene Aufstellung** bei
null. Mit **+** und **−** legst du das Soll fest. **Rest mit Infanterie
füllen** passt die Infanteriezahl an, wenn du Spezialisten hinzufügst
oder entfernst. Schalte die Option für einen kleineren Zug aus.
**Als Vorlage speichern** merkt sich die Zusammensetzung unter deinem
Namen auch für spätere Partien. Dort kannst du eigene Vorlagen ersetzen
oder löschen. Laufende Aufträge behalten ihre bisherige Aufstellung.
Du kannst auch bei einem bestehenden Zug eine kleinere Vorlage
entwerfen und speichern. **−** ändert nur den Entwurf. Die Trupps
im Zug und ihre laufenden Bestellungen bleiben erhalten.

**Freie Infanterie übernehmen** prüft einmalig beim Verlassen der Kaserne,
welche eigenen Infanterietrupps der Offizier sehen und erreichen kann.
Trupps mit Einzelbefehl oder Zugbindung bleiben bei ihrer Aufgabe.
Die Vorschau schätzt die Kosten anhand der jetzigen Lage. Der Offizier
übernimmt die nächsten passenden Trupps und bestellt nur, was noch fehlt.
Mit **Ohne Vorlage** entfällt die Nachbestellung. Ohne Häkchen kommt
der Offizier allein.

**Ausbilden** bestellt zuerst den Offizier. Ein Zugplan reserviert
einen der zehn Zugplätze. Klicke in der Warteschlange auf **Planen**
oder **Ändern**, um den Plan bis zur Fertigstellung anzupassen.
Bei einer Serie gilt die Änderung für den nächsten Offizier.
Die laufende Ausbildungszeit bleibt erhalten. Ein Storno entfernt auch
den zugehörigen Plan. Nachschub wird wie bisher einzeln bei
Ausbildungsbeginn fällig. Beim Sammeln hält der Zug die Ausgänge
einer aktiven Kaserne frei, soweit Platz ist. Hast du den Offizier
am Ausgang angehalten, gib ihn mit **J** wieder frei.

**Bestehenden Zug auffüllen.** Klicke auf **+** in der Zugzeile
links oder wähle den Offizier und klicke unten rechts auf **Zug
auffüllen**. Bei einem freien Offizier heißt die Schaltfläche **Zug
planen**. Die Spalte **Im Zug + bestellt** zählt laufende Bestellungen
mit. Wähle eine Vorlage oder **Aktuelles Zugsoll**. Die Übernahme
freier Infanterie erfolgt hier direkt beim Bestätigen. Falls die
Aufstellung mit den vorhandenen und bestellten Trupps mehr als zwölf
Plätze bräuchte, kannst du das Soll anpassen. Niemand wird automatisch
herausgelöst. Nach Verlusten füllst du den Zug bei Bedarf erneut auf.

![Der Offizier hat fünf freie Infanterietrupps übernommen. Zur Vorlage Schützenzug fehlen sieben Trupps.](screenshots/spiel/zug-auffuellen.png)

#### Trupps einzeln zuweisen und befehligen

1. Bilde in der Kaserne einen **Offizier** aus und wähle ihn aus.
   Bestelle unten mit **+1**, **+5** oder **+12** neue Trupps. Die letzte
   Schaltfläche passt sich der Zahl freier Plätze an. **1**, **2**, **3**,
   **P** und **Y** bestellen je einen Trupp. Die Kaserne mit der kürzesten
   Warteschlange übernimmt die Ausbildung. Bei Gleichstand zählt die Nähe
   zum Offizier. Die fertigen Trupps schließen sich selbstständig an.
   Ist der ganze Zug markiert, erweitert sich die Auswahl um neue Mitglieder.
   Für den Gebäudebau wählst du links das **HQ**. Klicke anschließend
   auf die Zugzeile, um wieder direkt für den Zug zu bestellen.
2. Für **vorhandene Trupps** genügt eine Auswahl und **Umschalt + Rechtsklick**
   auf den Offizier oder seine Zugzeile links. Alternativ markierst du
   Offizier und Trupps gemeinsam und wählst **Zug verwalten → Zug bilden / unterstellen**.
   Pro Offizier kannst du **bis zu zwölf Trupps** aus Infanterie,
   Scharfschützen, Flammenwerfern, Pionieren und Sanitätern kombinieren.
   Die sechs Auswahlgruppen bleiben unabhängig davon verwendbar.
3. Klicke links auf die Zugzeile oder wähle den Offizier allein. Mit **Z**
   lässt du den Zug ein Gebiet einnehmen und sichern. Mit **Rechtsklick**
   auf den Boden oder **M** bezieht er eine Position. **U** startet eine
   Patrouille zwischen zwei Punkten. **Verteidigen** sichert
   die Umgebung des Offiziers. **T** befiehlt den Rückzug.
4. Ein Doppelklick auf die Zugzeile zentriert die Kamera.
   Wähle einzelne Mitglieder auf der Karte für
   eigene Befehle oder **Zug verwalten → Herauslösen**.

Bei **M**, **U**, **Z** und **T** entscheidet die Auswahl der Fußtrupps.
Der Offizier allein oder der vollständige Zug erhält einen Zugauftrag.
Markierst du den Offizier und nur einen Teil seiner Leute oder mehrere
Züge, erhalten die gewählten Trupps Einzelaufträge. Mitgewählte Geschütze
behalten ihren Feuerauftrag. **T** ruft auch gewählte Flugzeuge zurück.

Ein Zugauftrag gilt auf allen vier Autonomiestufen. Ein persönlicher Auftrag
an einen Untergebenen hat Vorrang. Nach Abschluss kehrt er zum Zug zurück.
**S** und **V** binden ihn bis **J** oder zu einem neuen Einzelbefehl.
Nach dem Rückzug bleibt die Verteilung an der eigenen Linie bis zur
Freigabe erhalten. Manuelle Hausbesatzungen und gezielte Reparaturaufträge
bleiben gebunden. Auch automatisch reparierende oder kurz ausweichende
Trupps folgen dem Zugrückzug.

#### Geordneter Rückzug

Wähle den Offizier oder seinen vollständigen Zug und drücke **T**. Der
Offizier führt die freien Mitglieder direkt zur eigenen Grabenlinie.
Infanterie, Scharfschützen und Flammenwerfer erhalten zuerst ihre Plätze.
Danach beziehen auch **Offiziere, Pioniere und Sanitäter** freie Grabenfelder.
Die Trupps füllen zuerst den **vorderen Graben** auf. Sind dort alle
erreichbaren Plätze besetzt oder vergeben, nutzen sie die hinteren Gräben.
Wer schon im Graben steht, kann die Rückkehr der anderen decken. Auch
eine besetzte Leiter bleibt für den Durchgang nutzbar.

Sind alle erreichbaren Grabenplätze besetzt oder reserviert, sucht die
Reserve auf der eigenen Kartenhälfte Deckung. Die **Bunker** liegen direkt
am Graben und bieten je drei zusätzliche Plätze. Sind sie voll, eingestürzt
oder durch nahe Gegner gesperrt, kommen **Trichter und stehende Häuser**
infrage. Zuerst zählt der Abstand zum nächsten eigenen Graben, bei
Gleichstand der Weg des Trupps. Erst ohne erreichbare Deckung hält der
Trupp seine **Stellung im Liegen**. Wer noch vor dem Graben steht, zieht
sich dafür nach Möglichkeit hinter die Linie zurück.

Fällt ein Trupp, wird sein Platz sofort frei, auch wenn er noch unterwegs
war. Die Reserve prüft einmal pro Spielsekunde, ob sie nachrücken kann.
Das gilt schon auf dem Weg zur Ersatzdeckung. Ein begonnener Durchgang
durch einen anderen Trupp wird zuerst abgeschlossen. In der freien Übung
in Pozières verteilen sich die 39 Fußtrupps jeder Seite bei freier Linie
auf 32 Grabenplätze und sieben Bunkerplätze.

**Umschalt + T** erreicht alle eigenen Fußtrupps gleichzeitig. Jeder Zug
nutzt seine eingestellte Taktik. Freie Trupps und Trupps ohne Offizier
ziehen sich selbstständig zurück. Alle Züge stimmen ihre Grabenplätze
aufeinander ab. Auch Halt, Patrouillen, Hausbesetzungen
und gezielte Reparaturen weichen diesem Befehl. Die Auswahl bleibt erhalten.
Ist der Rückweg blockiert, suchen die betroffenen Trupps jede Spielsekunde
erneut nach einem freien Weg.

Ohne Gefahr geht der Zug gemeinsam zurück. Sobald sichtbare Gegner die
Kolonne beschießen können, zeigt das Zugmenü, wer sichert. Je nach
[Taktik](Taktik.md) bleiben ein bis zwei Trupps als **Nachhut** zurück
oder zwei Gruppen wechseln sich ab. Für den Wechsel braucht der Offizier
mindestens vier geeignete Trupps im Umkreis von sechs Feldern. Offizier,
Sanitäter, Flammenwerfer und Trupps mit höchstens halber Gesundheit
übernehmen keine Sicherung.

Bei **B sichert** hält B die Stellung und bekämpft bevorzugt Gegner,
die den Rückzug gefährden. A setzt sich ab. Erst wenn A die nächste
Position erreicht hat und Gegenfeuer geben kann, übernimmt A die
Sicherung. Die Nachhut verfolgt niemanden. Bei Kontaktverlust schließt
sie wieder auf. Bei einer Einschlagwarnung oder schweren Verlusten
brechen die Trupps die Sicherung ab. Kann die Ablösung den Gegner
nicht erreichen, zieht der Hauptteil weiter. Eine Sicherung wartet
höchstens acht Spielsekunden, bei **Auftragsorientiert** höchstens zwei.
Beim **Sammeln** warten vorausgelaufene Trupps kurz außerhalb des Feuers.

**Graben besetzen** nutzt die [automatische Verteilung](#automatische-verteilung)
mit vorderer Linie, rückwärtigen Abschnitten und Reserve. Die Anzeige
wechselt zu **Graben verteidigen**, sobald die zugewiesenen Plätze
besetzt sind. Offiziere und Sanitäter bevorzugen Plätze nahe möglichst
vielen ihrer Trupps. Mit **J** löst du die Verteilung.

#### Gebiet verteidigen

Der Befehl legt den Kreis beim Erteilen des Auftrags fest.
Der Zug sucht im Umkreis von sechs Feldern erreichbare Stellungen mit
Abstand. Er nutzt Trichter, intakte Gräben, Ruinen, eigene Sandsäcke,
Bäume und freie Dorfhäuser. Pro Haus zieht ein Trupp ein. Beim nächsten
Zugauftrag verlassen diese Besatzungen das Haus wieder.

Ein Trupp behält seinen erreichbaren Deckungsplatz schon auf dem Weg
dorthin. Der Weg zur Stellung bleibt im Kreis. Fehlt passende Deckung,
bleibt der Trupp an seinem Standort und kniet in automatischer Haltung.
Im Freien rückt er nur nach, wenn es der Abstand zu anderen Trupps oder
die Sicherung einer Kontrollzone erfordert. Wird später ein geeigneter
Platz frei, kann er ihn beziehen. Beim ausgewählten Trupp siehst du unten
**Im Trichter**, **Im Graben** und **Im Haus**.

Der Offizier hat 85 Lebenspunkte und nur eine Pistole. Seine Leute
schirmen ihn ab und suchen getrennte Plätze. Der Dienstgrad ist Zufall
und verändert keine Fähigkeit. Wer mehr als sechs Felder vom Offizier
getrennt ist, sucht selbst einen Weg zum aktuellen Standort. Dabei meidet
er die Reichweite sichtbarer gegnerischer Fußtrupps und MG-Nester. Gibt
es keinen solchen Weg, wartet er nach Möglichkeit in Deckung.
Ändert sich die Lage, prüft er den Weg erneut.

#### Wenn der Offizier fällt

Die Mitglieder bleiben zusammen auswählbar.
Sie sichern ihre Positionen, versorgen Verwundete und behalten persönliche
Aufträge. Wähle den Zug und mit Umschalt einen freien Offizier. Mit
**Offizier zuweisen** übernimmt er, sobald er den Zug erreicht. Alternativ
kannst du einen **Ersatzoffizier bestellen** oder den **Zug auflösen**.
Der neue Offizier setzt den letzten Zugauftrag fort. Fallen alle übrigen
Mitglieder, während er unterwegs ist, übernimmt er den Zug an seinem
Standort. Du kannst dann bei ihm die fehlenden Trupps nachbestellen.

Die Vorgabe **Anschluss vorschlagen** meldet einen möglichen Wechsel
mit **!** in der Zugzeile. Öffne den Vorschlag und bestätige ihn,
wenn du wechseln möchtest. Mit **×** oder **Esc** lässt du alles beim
Alten. Über **…** in der Zugzeile erreichst du die Optionen auch ohne
aktuellen Vorschlag.

![Ein freier Offizier kann in Serre den bisherigen Positionsauftrag übernehmen.](screenshots/spiel/fuehrungswechsel.png)

Ein erreichbarer freier Offizier in Sichtweite hat Vorrang. Er kommt
zum Zug und übernimmt vor Ort dessen bisherigen Auftrag. Steht er
bereits bei den Überlebenden, ist die Übergabe auch unter Beschuss
möglich. Beim Öffnen des Vorschlags prüft das Spiel die Lage erneut.
Die Zugnummer und persönliche Befehle bleiben erhalten.
Führt der nächste geeignete Offizier selbst einen Zug, wechseln alle
Überlebenden gemeinsam zu ihm.
Dann gilt der Auftrag des aufnehmenden Zugs. Dieser Wechsel erfordert
genug passende Plätze und einen erreichbaren Weg für alle. Persönliche
Bindungen und offene Bestellungen im führungslosen Zug verhindern das
Zusammenlegen. Bestellter oder unterwegs befindlicher Offiziersersatz
hat immer Vorrang.

Mit **F2** oder direkt im Führungswechsel schaltest du auf
**Zug zusammenhalten** für die manuelle Entscheidung oder
**Automatisch anschließen** für eine Übernahme ohne Rückfrage um.
Die Einstellung bleibt für die nächste Partie gespeichert.

Im Zugmenü siehst du den aktuellen Bestand, das Soll, laufende Bestellungen
und die Kosten. **Verluste ersetzen** bestellt die fehlenden Mitglieder
einmalig in einer Kaserne. Neue Bestellungen füllen zuerst passende
Ersatzplätze. Sie belegen sofort einen Platz, auch während der Ausbildung.
Die Kaserne zeigt die Zugnummer. Ein Storno gibt neu bestellte Plätze frei.
Herausgelöste Trupps senken das Soll. Nachschub
wird erst bei Ausbildungsbeginn fällig. Löst du den Zug auf, bleiben die
Bestellungen erhalten und die neuen Trupps sind anschließend frei.

#### Taktik bei Feindkontakt

Wähle den Offizier oder seinen Zug und öffne **Zug**. Jeder Klick auf
**Taktik** schaltet eine Stufe weiter. Die Wahl gilt für diesen Zug auf
dem Weg zu einer Position, zur Einnahme und auf Patrouille. Sie bleibt
beim nächsten Auftrag erhalten. Sie bestimmt auch die Sicherung beim
[Rückzug](#geordneter-rückzug). Die Gebietsverteidigung hat eigene Regeln.

| Taktik | Entscheidung des Offiziers |
| --- | --- |
| Geschlossen | Es gelten die normalen Kampfhalte. Eine bereits eingesetzte Sicherung kehrt zurück. |
| Flexibel | Der Offizier entscheidet selbst über Umgehen, Binden und überschlagendes Vorgehen. Das ist die Startvorgabe. |
| Auftragsorientiert | Der Offizier hat dieselbe Wahl. Er nimmt auch längere Umwege in Kauf und gewichtet die Wartezeit beim überschlagenden Vorgehen stärker. |
| Überschlagend | Du gibst das abwechselnde Vorrücken und Sichern auch für freie Strecken vor. |

**Warum hat der Offizier so entschieden?** Bei **Flexibel** und
**Auftragsorientiert** steht der Grund bei Feindkontakt unten im
Zugmenü. Zeige auf **Taktik**, um zwei zulässige
Möglichkeiten zu vergleichen. Die kleinere Zahl bedeutet weniger Aufwand
für den Auftrag. Die Punkte fassen Zeit und Risiko zusammen und kosten
keinen Nachschub. Gibt es nur eine zulässige Möglichkeit, entfällt der
Vergleich.

Der Offizier prüft die nächsten **zwölf Wegschritte**. Er nutzt die
Sicht deiner Seite. Ein Beobachter weiter vorn kann ihn also bereits
vor einer Stellung warnen. Bleibt der Weg frei, marschiert der Zug
weiter. Sonst vergleicht der Offizier den gemeinsamen
Kampf mit einem sicheren Umweg oder, unter Beschuss, mit einer Sicherung.
Fällt die Wahl auf einen Kampfhalt, prüft er, ob die Trupps
[überschlagend vorgehen](#überschlagendes-vorgehen) können.
Dabei zählen die verfügbare Kampfkraft, Verwundungen, noch nicht ersetzte
Verluste, Gegnerstärke und Deckung. Ein langer Rückweg oder ein nahes
Auftragsziel sprechen gegen das Abstellen einer Sicherung. Bei Gleichstand bleibt der
Zug zusammen. Unter starkem Druck bevorzugen freie Trupps ab F2-Stufe 2
nahe Deckung in der Formation. Der Marschauftrag bleibt bestehen.

Bei einer eiligen Einnahme gewichtet der Offizier den Zeitverlust durch
einen Kampf stärker. In der Grabenherrschaft gilt das, wenn der Gegner
bei unverändertem Besitz in höchstens 30 Sekunden siegen könnte. An der
wechselnden Front gilt es in den letzten 15 Sekunden für das aktuelle
Ziel. Bereits eigene Abschnitte lösen diese Eile nicht aus.

Ein **Umweg** führt außerhalb der Waffenreichweite des erkannten Gegners
zum ursprünglichen Ziel. Bei einem schwachen Gegner an der Flanke kann
der Offizier bereits beteiligte Trupps zum **Binden** zurücklassen. Sie
feuern von ihrem Standort oder aus naher Deckung. Die übrigen Trupps
ziehen an diesem Kontakt vorbei. Andere Gegner können den Vormarsch
weiterhin aufhalten. Am Ziel, im Kreuzfeuer oder bei versperrtem Weg
stellt der Offizier keine Sicherung ab.

Für das **Binden** zählen die verfügbaren Kampftrupps im Führungsradius.
Unter sechs bleibt der Zug zusammen. Bei sechs oder sieben darf ein Trupp
sichern, ab acht höchstens zwei. Offizier, Sanitäter, Flammenwerfer,
schwer Verwundete und Trupps mit Einzelbefehl übernehmen keine Sicherung.
Im Zugmenü siehst du die Stärke von Hauptteil und Sicherung.

![In Serre bindet ein Infanterietrupp den Gegner. Das Zugmenü nennt den freien Rückweg und vergleicht den Aufwand beider Möglichkeiten.](screenshots/spiel/feindkontakt.png)

In dieser Übung kann ein Trupp die Flanke sichern und den Zug wieder
erreichen. Das Binden kostet in der gezeigten Lage 8 Punkte, das
gemeinsame Gefecht 19. Mit mehreren Ausfällen kann derselbe Kontakt
anders ausgehen.

Die Sicherung verfolgt niemanden. Sie löst sich, wenn der Gegner abzieht,
der Kontakt endet, der Hauptteil die Gefahr passiert hat, ein weiterer
Gegner den Zug gefährdet oder die eigene Kampfkraft zu stark sinkt.
Nach spätestens zwölf Spielsekunden beginnt
die Rückkehr. Mit **Zug → Sicherung zurückrufen** kannst du sie früher
auslösen. Beim ausgewählten Trupp steht unten **Gegner binden**, **Schließt auf** oder
**Rückweg blockiert**. Fehlt ein sicherer Weg, warten die Trupps möglichst
in Deckung und prüfen ihn erneut. Bis zur Rückkehr darf der Offizier
weiter ausweichen, aber keine zweite Sicherung einsetzen.

**Sammeln.** Bedroht ein weiterer Gegner den Umweg, prüft der Offizier
die Lage sofort neu. Vor einem verteidigten Ziel oder bei mehreren
Gegnern kann er an einem sicheren Platz auf die Rückkehr der Sicherung
warten. Dafür nimmt er sich bei **Flexibel** höchstens fünf und bei
**Auftragsorientiert** höchstens drei Spielsekunden. Bei einer eiligen
Einnahme entfällt die Pause. Ist der Rückweg blockiert, setzt der
Hauptteil nach Ablauf der Frist den Auftrag fort. Die Sicherung sucht
weiter nach einem sicheren Weg zum Zug.

![Der Offizier wartet vor dem verteidigten Ziel in Serre. Im Zugmenü steht „Sammeln · Sicherung schließt auf“.](screenshots/spiel/sammeln.png)

Die Rückkehr zum aktuellen Standort des Offiziers gilt auch auf F2-Stufe 1.
Ab Stufe 2 darf die Sicherung in Deckung wechseln, ab Stufe 3 achtet sie
bei der Platzwahl stärker auf Abstand. Stufe 4 bevorzugt zusätzlich
gedeckte Rückwege. Ein persönlicher Befehl hat immer Vorrang.

#### Überschlagendes Vorgehen

**Den Offizier entscheiden lassen.** Lass **Flexibel** oder
**Auftragsorientiert** eingestellt. Gib wie gewohnt eine Position,
eine Patrouille oder eine Einnahme vor. Bedrohen sichtbare Gegner den
Marschweg, kann der Offizier zwei Gruppen bilden. Mehrere Gegner auf
dem Weg, ein verteidigtes Ziel und erreichbare Deckung sprechen dafür.
Verluste, Verwundungen, lange Wartezeiten und eine eilige Einnahme
sprechen dagegen. Während eines Umwegs oder bis zur Rückkehr einer
Sicherung beginnt der Offizier keinen Sprung.

Können die Trupps schon alle sichtbaren Gegner am Weg unter Feuer
nehmen, bleibt der Zug eher zusammen. Auf dem Weg zu einem verteidigten
Ziel wartet der Offizier bei unmittelbarer Gefahr von vorn. Ein freier
Kampftrupp kann die Eskorte aus der Formation unterstützen. Eine
dringende Einnahme hat weiterhin Vorrang.

![Zugmenü in Serre. Die Vorgabe bleibt Flexibel. Der Offizier wählt Überschlagend und nennt als Grund das verteidigte Ziel.](screenshots/spiel/automatischer-sprung.png)

In diesem Beispiel schützt der Flankenposten in Serre eine befohlene
Zwischenposition. Unten im Zugmenü steht **Überschlagend · Verteidigtes
Ziel**. Der erste Sprung kostet in der Abwägung 11 Punkte, der gemeinsame
Kampf 20. Deine Vorgabe bleibt **Flexibel**.

**Nach jedem Sprung** prüft der Offizier, ob sich ein weiterer Sprung
lohnt. Bis dahin behalten die Gruppen ihre Aufgaben. Droht dem Offizier
an seinem Standort oder am nächsten Platz Gefahr, bricht er den Sprung
sofort ab. Das gilt auch bei einer Einschlagwarnung für die Gruppen
oder ihre Plätze. Deine Einzelbefehle gelten jederzeit sofort.

Zeigt der Zug **Prüft Marschweg**, halten beide Gruppen kurz ihre
Plätze. Bleibt der Weg eine Spielsekunde lang frei, marschiert der Zug
wieder gemeinsam. Kehrt die Gefahr vorher zurück, kann die bisherige
Sicherungsgruppe den nächsten Sprung übernehmen.

**Überschlagendes Vorgehen selbst vorgeben.** Wähle den Offizier oder
den ganzen Zug. Klicke ausgehend von **Flexibel** zweimal auf
**Zug → Taktik**. Du kannst auch während eines Marschs umschalten.
Eine schon abgestellte Sicherung kehrt zuerst zum Zug zurück.

![Erster Sprung in Serre. Links zeigt die Zugzeile „A vor · B sichert“. Im Zugmenü stehen vier vorrückende Trupps der Gruppe A und vier sichernde der Gruppe B.](screenshots/spiel/ueberschlagend.png)

**A rückt vor, B sichert.** A bezieht die nächsten Plätze. B bleibt
stehen und schießt auf erreichbare Gegner. Sobald A bereit ist, rückt
B an A vorbei und der Offizier folgt bis zur vorherigen Linie. Erst
wenn auch der Offizier seinen Platz erreicht hat, beginnt der nächste
Wechsel. Zeige auf **Taktik**, um die Nummer des aktuellen Sprungs zu
sehen. Beim ausgewählten Trupp steht unten **Rückt vor**, **Bereit**
oder **Sichert**. Die Gruppen lösen sich selbst ab. Um den Zug wieder
gemeinsam marschieren zu lassen, wähle **Geschlossen**. Der Auftrag
bleibt erhalten.

Für den ersten Sprung braucht der Offizier mindestens vier freie
Kampftrupps im Umkreis von sechs Feldern. Sanitäter, nachrückender
Ersatz und Trupps mit Einzelbefehl zählen dabei nicht mit. Der Offizier
und die beteiligten Trupps brauchen jeweils mehr als die Hälfte ihrer
Lebenspunkte. Ab F2-Stufe 2 bevorzugen die Trupps gedeckte Plätze.

Bei zu wenigen Trupps, in Engstellen und kurz vor dem Ziel übernimmt
die normale Formation. Bleibt ein Sprung acht Spielsekunden lang
unvollständig, setzt der Zug seinen Auftrag gemeinsam fort. Der Offizier
prüft unterwegs erneut, ob er wieder in zwei Gruppen vorrücken kann.
Das Warten auf die Ablösung kostet Zeit. An der MG-Stellung in Serre
verlor der Zug [mit **Flexibel** weniger Trupps](Abnahme.md#überschlagendes-vorgehen--17-dezember-2026).

#### Zugvergleich in Serre

Wähle **Üben → Übungsheft → Feindkontakt auf dem Marsch**. Halte **Z**
und tippe **1**. Wähle bei Bedarf **Zug → Taktik**, drücke **M** und
klicke auf **Punkt 1**. Der Offizier muss innerhalb von 90 Spielsekunden
auf dem Punkt stehen. Mindestens sechs der acht ursprünglichen Trupps
müssen zum Zug gehören und höchstens sechs Felder vom Ziel entfernt
sein. Eine aktive oder noch zurückkehrende Sicherung hält die Aufgabe offen.

**Geführt** triffst du zuerst auf Infanterie an der Flanke, dann auf
einen Pionier. **Selbstständig** steht der Pionier zuerst am Weg. In
der **Herausforderung** kommen eine MG-Stellung und ein verteidigtes
Ziel hinzu. **Neue Lage** wechselt durch 40 Aufstellungen. Mit **R**
kannst du dieselbe Lage mit einer anderen Taktik wiederholen.

Probiere in der **Herausforderung** den Startwert **10003** mit
**Flexibel**. Gib nur den Befehl zu Punkt 1. Im Zugmenü kannst du
verfolgen, wie der Offizier die Flanke sichert, einen Gegner umgeht,
die Trupps sammelt und vor dem verteidigten Ziel einen Sprung befiehlt.
Die Auswertung zeigt Umwege, Sicherungen und Sprünge im selben Marsch.

![Der eigene Marsch und die beiden Vergleichszüge nach dem Auftrag in Serre.](screenshots/spiel/zugvergleich.png)

Auch bei einem Fehlschlag siehst du zwei automatische Durchläufe mit
derselben Startseite, Lage und F2-Startstufe. **Geschlossen** und
**Flexibel** erhalten sofort einen einzigen Marschbefehl zu Punkt 1.
Deine Eingriffe wirken nur auf deinen eigenen Zug.

| Anzeige | So liest du das Ergebnis |
| --- | --- |
| Dauer | Zeit vom ersten Marschbefehl zu Punkt 1 bis zum Ende des Versuchs. Ein erneuter Befehl setzt die Uhr nicht zurück. Für die Bestzeit zählt die gesamte Spielzeit. |
| Verluste | Ausgefallene eigene Fußtrupps einschließlich des Offiziers. |
| Kampfkraft | Anteil der verbliebenen Lebenspunkte aller acht ursprünglichen Infanterietrupps an ihren 1.120 Startpunkten. Ein ausgefallener Trupp trägt null bei. |
| Am Ziel | Wie viele der acht Trupps bei Versuchsende zum Zug gehören und im Zielradius stehen. |
| Zurück / abgestellt | Wie viele der abgestellten Trupps wieder aufgeschlossen haben. Auch nach einem Rückruf zählt erst die Ankunft. Ein Strich bedeutet, dass es keine Sicherung gab. |
| Sprünge / Wechsel | Bei überschlagendem Vorgehen zählt jeder begonnene Sprung. Ein Wechsel zählt erst, wenn die bisher sichernde Gruppe nach der Ankunft der anderen vorrückt. |

#### Sprungwechsel in Serre

Wähle **Üben → Übungsheft → Überschlagendes Vorgehen → Geführt**.
Lass **Flexibel** eingestellt. Halte **Z**, tippe **1**, drücke **M**
und klicke auf **Punkt 1**. Du hast 90 Spielsekunden. Es gelten
dieselben [Zielbedingungen](#zugvergleich-in-serre) wie beim Marsch
mit Feindkontakt. Der Auftrag zählt auch dann, wenn der Zug den
gesamten Weg gemeinsam zurücklegt.

Der eigene Ballon zeigt schon beim Start zwei Posten vor dem Ziel.
Öffne **Zug** und zeige auf **Taktik**. Mit **Zeitlupe** kannst du
verfolgen, wie zuerst A und dann B vorrückt. Die Vorgabe bleibt
**Flexibel**. Die Entscheidung für den einzelnen Sprung trifft der
Offizier.

![Zweiter Sprung in Serre. B rückt mit vier Trupps vor, A sichert. Das Zugmenü zeigt den Aufwand beider Möglichkeiten.](screenshots/spiel/sprungwechsel.png)

**Ohne Ballon** startet aus der Auswertung die passende Herausforderung
auf derselben Marschbahn. Gib denselben Befehl und beobachte, wann
die Trupps die beiden Posten entdecken. Wähle anschließend **Mit Ballon**
für die Gegenprobe. Beide Lagen haben eigene Bestzeiten.

| Lage | Was du beobachten kannst |
| --- | --- |
| Frühe Sicht | Die Trupps können sich mehrmals ablösen, bevor sie das verteidigte Ziel erreichen. |
| Doppelposten | Zwei Posten bedrohen den mittleren Wegabschnitt. Achte darauf, wann der Zug wieder gemeinsam marschiert. Diese Lage spielst du auch unter **Selbstständig**. |
| Freier Weg | Ein entfernter Gegner gefährdet den Auftrag nicht. Vergleiche die Marschdauer mit der Vorgabe **Überschlagend**. |
| MG am Wegrand | Ein kurzer Umweg kann den ganzen Zug aus der Reichweite des MG halten. |
| Später Kontakt | Ohne Ballon bleibt weniger Strecke zum Wechseln. Auch ein einzelner Sprung kann sich lohnen. |

**Neue Lage** wechselt in der Herausforderung zwischen 40 Aufstellungen.
Nach jedem Versuch siehst du deinen Zug und vier Vergleichszüge. Jeder
erhält bei Spielbeginn nur den Befehl zu Punkt 1. Startseite, Startwert
und F2-Startstufe entsprechen deinem Versuch.

![Auswertung für die Alliierten mit F2-Stufe Unterstützt. Der Offizier erreicht Punkt 1 mit acht Trupps nach 37,25 Sekunden.](screenshots/spiel/sprungvergleich.png)

**Sprünge 4/5** bedeutet, dass die vorrückende Gruppe und der Offizier
bei vier von fünf begonnenen Sprüngen ihre Plätze erreicht haben.
**Wechsel 4** zählt die Ablösungen. Nach einer Unterbrechung kann eine
neue Folge beginnen. Auch bei acht Trupps im Zielradius kann der Auftrag
scheitern, wenn der Offizier ausfällt.

### Sanitätsdienst

Den unbewaffneten Sanitäter erkennst du an der hellen Armbinde mit einem
dunklen **S** und der Tasche. Er hat 80 Lebenspunkte. In einem Feld
Entfernung heilt er auf jeder Stufe einen eigenen verwundeten Fußtrupp
um **sechs Lebenspunkte je Sekunde**. Zwei Sanitäter können gleichzeitig
zwei verschiedene Trupps behandeln. Offiziere und andere Sanitäter zählen
dazu. Ein Rechtsklick mit einem einzelnen Sanitäter auf einen Verwundeten
erteilt einen direkten Auftrag. Oder klicke auf **Versorgen** und dann
auf einen der markierten Verwundeten. Dafür muss genau ein Sanitäter
ausgewählt sein. Die übrigen Einheiten behalten ihre Aufträge.

Ab Stufe 3 sucht er in einem Umkreis von vier Feldern um seinen Ausgangsort
oder den Offizier nach Patienten. Bei der Auswahl zählt zuerst der niedrigste
verbliebene Anteil an Lebenspunkten. Er beendet eine laufende Behandlung
und kehrt nach dem Einsatz zurück. **V** erlaubt Versorgung am Platz,
**S** hält auch die Behandlung an.

Beim **Zugrückzug** kann ein Sanitäter an einem geschützten Zwischenhalt
direkt neben einem Verwundeten helfen. Nach der Ankunft sucht er auf
allen vier Stufen zuerst erreichbare Verwundete seines Zuges. Danach
versorgt er andere eigene Verwundete, die ein Soldat seines Zuges sieht.
Die Sicht eines Ballons allein reicht dafür nicht. In beiden Gruppen
hat der niedrigste verbleibende Anteil an Lebenspunkten Vorrang, bei
Gleichstand der kürzere Weg. Innerhalb derselben Gruppe schließt der
Sanitäter die laufende Behandlung ab, bevor er zum nächsten Patienten
geht. Sanitäter meiden bekannte Feuerbereiche
und angekündigte Einschläge. Während der automatischen Versorgung bleibt
der Grabenplatz des Sanitäters für seine Rückkehr reserviert.

Im eigenen Hinterland und im Niemandsland einschließlich der Zielgräben
ignoriert die Gegenseite den Sanitäter mit **50 Prozent Wahrscheinlichkeit**
bei der direkten Zielwahl. Die Entscheidung gilt bis zum Sichtverlust.
Ab dem ursprünglichen gegnerischen Frontgraben gilt die normale Zielwahl.
Flächenschaden trifft ihn überall wie andere Fußtrupps. Das sind
[Spielregeln für beide Schauplätze](Somme-1916.md#offiziere-und-sanitätsdienst).

### Bajonett

Wähle Infanterie und drücke **X** oder klicke unter **Spezialfähigkeiten**
auf **Bajonett**. Öffne bei Bedarf **Weitere**. In gemischten
Gruppen betrifft die Einstellung nur die Infanterie. Aufträge bleiben
erhalten. Ist das Bajonett aktiv, siehst du es in der Nahansicht an
den Gewehren aller drei Figuren des Trupps. Die Schaltfläche zeigt
den Zustand an.

- **An** bleibt aktiv, bis du die manuelle Einstellung mit X aufhebst.
- **Auto** gilt im intakten Graben, während des Befehls **Graben stürmen**
  und beim verborgenen Warten im **Hinterhalt**.
- **Aus** bedeutet, dass der Trupp ohne Bajonett kämpft. Bei gemischtem
  Zustand zeigt der Knopf die Zahl der aktiven Trupps an.

Im Nahkampf zählt ein direkt verbundenes Nachbarfeld, auch an einer
diagonalen Grabenbiegung. Ein Bajonetttreffer schaltet den gegnerischen
Fußtrupp **zu 100 %** aus. Dabei hat der Nahkampf Vorrang vor der
Handgranate. Durch Hauswände, gegen Bauten oder gegen Flugzeuge gibt
es keinen Bajonetttreffer. Bei einem direkten Angriff auf einen sichtbaren
Fußtrupp kann die Infanterie mit aktivem Bajonett bis zum Nachbarfeld
vorrücken.

Solange das Bajonett aktiv ist, verfehlen **10 % der normalen Gewehrschüsse**
ihr Ziel unabhängig von der Deckung. Kommt die [Deckungsregel](#schutz-bei-direktem-beschuss)
von 20 % hinzu, beträgt die gesamte Fehlschusschance 28 %. Die Regeln
für Handgranaten bleiben unverändert.

### Hinterhalt

Wähle Infanterie und drücke **Umschalt + H** oder klicke auf **Hinterhalt**.
Klicke auf einen grün markierten Granattrichter oder ein noch stehendes
Dorfgebäude. Auch beschädigte Häuser und Scheunen kommen infrage. Ein
bereits dort stehender Infanterietrupp kann sich am Platz verstecken.
Bei einer Gruppe erhält der Infanterietrupp mit dem kürzesten freien Weg den
Auftrag. Alle anderen behalten ihre Befehle. **Esc** oder Rechtsklick
verwirft die Vorschau. **H** allein zentriert weiter das Hauptquartier.

1. **Anmarsch.** Der Trupp geht zum gewählten Feld und zieht bei einem
   Haus selbstständig ein. Der Einzelbefehl hat auf allen vier
   Autonomiestufen Vorrang vor Zugaufträgen.
2. **Vorbereitung.** Am Ziel stellt der Trupp seine Angriffe ein. Er
   braucht drei Spielsekunden ohne gegnerischen Sichtkontakt. Bei
   erneuter Beobachtung beginnt die Wartezeit nach Sichtverlust von vorn.
   Beim ausgewählten Trupp siehst du unten, ob er noch beobachtet
   wird oder wie lange die Vorbereitung noch dauert.
3. **Verborgen.** Das Bajonett ist automatisch aktiv. Der Gegner sieht
   den Trupp weder auf dem Spielfeld noch auf der Minikarte. Wählst du
   den Trupp aus, siehst du bis zu acht Nachbarfelder einschließlich der
   Diagonalen. Ein sichtbarer, angreifbarer gegnerischer Fußtrupp auf
   einem dieser Felder löst den Hinterhalt aus.
4. **Hinterhalt ausgelöst.** Genau ein Gegner ist betroffen. Ist nach
   den [Nahkampfregeln](#bajonett) ein Bajonetttreffer möglich, gilt die
   bestehende Chance von **100 %**. Andernfalls schaltet der erste Schuss
   den ganzen gegnerischen Trupp mit **90 %** Wahrscheinlichkeit aus.
   Bei einem Fehlschuss bleibt er unverletzt. Für diesen einen Angriff
   entfallen Handgranate und zusätzliche Fehlschussprüfungen.

Nach dem Angriff endet die Tarnung auch bei einem Fehlschuss. Der Trupp
wechselt zu **Stellung halten** und verteidigt sich wieder nach den
normalen Regeln. Deine manuelle Einstellung unter **X** bleibt erhalten.
Erleidet der verborgene Trupp Flächenschaden oder stürzt sein Haus ein,
endet der Hinterhalt. Für einen weiteren Versuch ist ein neuer Befehl
nötig. **S** oder ein gültiger Folgebefehl bricht den Auftrag ab.

Der **Computergegner** kann auf allen drei Schwierigkeitsstufen einen
Hinterhalt an einer eigenen, unbestrittenen Zone einrichten. Er wählt
höchstens einen freien Infanterietrupp und prüft, welche Felder der Zone
oder ihres Zugangs neben dem Versteck liegen. Auf „Schwer“ berücksichtigt
er auch längere Wege. Für ihn gelten dieselben Sicht- und Tarnregeln.

Bei Gefahr für sein HQ oder einem drohenden Rückstand im Rennen um
die Siegpunkte gibt der Computer anderen Aufgaben Vorrang. Bleibt ein
Hinterhalt ohne Wirkung, endet der KI-Auftrag spätestens nach 32
Spielsekunden. Deine Trupps warten weiterhin auf deinen Befehl oder einen
Auslöser, auch auf Autonomiestufe 4. In der **freien Übung** kannst du mit **F3**
die Gegenseite übernehmen und die Wirkung aus beiden Perspektiven prüfen.

### Grabenangriff und Trommelfeuer

Wähle einen **Offizier** oder seinen **ganzen Zug**. Zeige auf den
gegnerischen Graben und klicke mit der linken Maustaste auf die rot
umrandete Linie. Mit **G** greifst du direkt den nächsten erreichbaren
Graben an. **Umschalt + G** schickt alle geführten Züge mit freien
Sturmtrupps los, auch bei leerer Auswahl. Jeder Offizier wählt dabei
seine eigene Angriffslinie.

Der Offizier schickt Infanterie und Flammenwerfer vor. Bedroht ein
sichtbares MG den Anmarsch oder den Graben, greifen ein oder zwei
Trupps die Stellung an. Die übrigen setzen den Sturm fort. Sobald die
ersten Trupps im Graben sind, lässt der Offizier auch die Enden und
Abzweigungen durchsuchen. Sichtbare Verteidiger haben Vorrang. Die
Zugzeile meldet **Graben gesichert**, sobald die Linie überprüft ist
und kein solcher Gegner mehr zu sehen ist. Tauchen wieder Verteidiger
auf, nimmt der Zug den Kampf auf.

**T** ruft den ausgewählten Zug zurück, auch die gegen das MG
eingesetzten Trupps. Persönliche Befehle der Untergebenen bleiben beim
Angriff und beim Zugrückzug erhalten. Für einen vollständigen Abbruch
drücke **Umschalt + T**.
Nach dem Rückzug gibt **J** die markierten Trupps wieder frei.

Auch einzelne Infanterie- und Flammenwerfertrupps können per Klick oder
**G** stürmen. Sie besetzen ihre Zielplätze ohne anschließenden
Suchauftrag. Für die Geschütze in einer gemischten Auswahl wählst du
zusätzlich **Trommelfeuer** und klickst auf den gewünschten Graben.

- Infanterie und Flammenwerfer verteilen sich auf unterschiedliche
  Grabenfelder. Trupps desselben Typs übernehmen die Plätze möglichst
  in ihrer Reihenfolge entlang der Front. Das spart Kreuzungen. Ist ein
  Einstieg dicht besetzt, können freie Trupps im Graben zur nächsten Lücke
  nachrücken. Sie versuchen, Abstand zu halten und sichtbare MG-Nester
  zu umgehen. Engstellen oder ein fehlender Ausweichweg können das verhindern.
- Jede ausgewählte Artilleriestellung wechselt im **Trommelfeuer** zwischen
  den für sie erreichbaren Feldern. Auch verschüttete Stellen gehören
  weiter zur Linie. Scharfschützen und Pioniere behalten ihren Auftrag.
- Für ein einzelnes Feld wählst du **Dauerfeuer** und klickst
  das Ziel an. **Umschalt + F** öffnet dieselbe Zielwahl.
  Das geht im unbekannten Gebiet und läuft auch nach
  einem Einsturz weiter. Die Anzeige nennt die Zeit bis zum nächsten Schuss.
- Für **Sperrfeuer** oder **I** ziehst du mit gedrückter
  linker Maustaste eine Linie. Alternativ klickst du Anfang und Ende
  an. Beides geht auch auf der Minikarte. Gold markiert auf dem Spielfeld
  die erreichbaren Felder, Rot die ausgelassenen. Häuser mit eigenen
  Trupps sind bei der Zielwahl ausgenommen. Bis zur Bestätigung
  bleibt der bisherige Auftrag bestehen. Mit **Esc** oder Rechtsklick
  brichst du die Eingabe ab.
- Beim Sperrfeuer wechselt das Ziel zufällig entlang der Linie. Das
  zuletzt gewählte Feld wird übersprungen, wenn das nächste Geschütz
  eine andere Wahl hat. Die [Streuung](#reichweite-und-automatische-deckung) bleibt bestehen.
  Stellungen ohne erreichbares Feld behalten ihren bisherigen Auftrag.
- **Feuer einstellen** beendet die Feueraufträge der markierten
  Geschütze. **Alle Geschütze · Feuer aus** links beendet alle eigenen Feueraufträge
  der Artillerie, auch nach einem Auswahlwechsel oder in der Kaserne.
  Der Grabenangriff der Trupps läuft weiter. Mit **S** beendest du nur
  die Aufträge der aktuellen Auswahl. Bereits abgefeuerte Geschosse
  schlagen noch ein. Die Stellungen verteidigen sich weiter selbstständig.

Ein gemeinsamer Auftrag für **Trommelfeuer, Sperrfeuer oder Dauerfeuer**
verteilt die Schüsse über die Zeit. Solange die [Munition](#artilleriemunition)
reicht, geben drei einsatzbereite schwere Geschütze zusammen alle
**10 Spielsekunden** einen Schuss ab. Bei gemischten
Gruppen ordnet das Spiel langsamere Geschütze in die freien Zeiten ein.
Jede Stellung behält ihre eigene Wartezeit. Wähle sie aus. Die Befehlsleiste zeigt den
nächsten Schuss oder die Wartezeit bis zur Munitionslieferung an.

### Bewegung und Stellung

Alle Fußtrupps können auf freiem Gelände auch diagonal laufen. Der
diagonale Schritt dauert wegen des längeren Wegs etwas länger. Die
beiden Felder neben der durchquerten Ecke müssen frei sein. Hauseingänge,
Grabenränder und Leitern behalten ihre bisherigen Zugänge.

**Feindkontakt auf dem Marsch.** Infanterie, Scharfschützen, Flammenwerfer,
Pioniere und Offiziere halten an und kämpfen, sobald sie einen Gegner
sehen und mit ihrer Waffe erreichen. Das gilt auch beim Rechtsklick
auf ein Feld und auf Patrouille. Im Zug kann der Offizier für einen
bestimmten Kontakt [eine Ausnahme machen](#taktik-bei-feindkontakt).
Ein Infanterietrupp sieht zum
Beispiel fünf Felder weit, schießt aber erst auf drei Felder. Bis dahin
folgt er seiner Route. Sobald er kein Ziel mehr bekämpfen kann, setzt
er seinen Auftrag fort.

Artilleriebeschuss löst keinen solchen Halt aus. Beim **Rückzug mit T**
feuern bewegte Trupps nach Möglichkeit weiter. Im Zug können einzelne
Trupps den [Rückzug sichern](#geordneter-rückzug).
Sanitäter sind unbewaffnet.

**Gemeinsam marschieren.** Ein Rechtsklick für mehrere Trupps verteilt
sie um das gemeinsame Ziel. Auf jedem Zielfeld bleibt ein Trupp stehen.
Unterwegs dürfen mehrere eigene Fußtrupps dasselbe Feld gleichzeitig
passieren. Auch ein Verteidiger an einer Leiter behält dabei seinen Platz.
Jeder durchgehende Trupp braucht einen freien Ausgang. Bei **S** oder
**V** während des Durchgangs geht er noch bis zum ersten freien Feld.
Ein neuer Marschbefehl gilt von dort aus.

Ist der Ausgang blockiert, warten die Nachfolgenden. Bei gleichem Vorrang
kommt zuerst an die Reihe, wer länger auf das Feld wartet. Bei Gegenverkehr
können zwei eigene Trupps die Plätze tauschen, wenn beide den Schritt
gehen dürfen. Häuser, Geschütze und Gegner sperren den Durchgang.

**Daneben warten.** Halt, Stellung, gesicherte Deckung und Hausbesatzungen
haben Vorrang. Schon auf dem Weg zur Deckung reserviert der Trupp seinen
Platz. Andere Trupps suchen sich eine andere freie Deckung. Gibst du
ausdrücklich dasselbe Marschziel vor, führt der Weg zum nächsten freien,
erreichbaren Nachbarfeld. Vor einem Haus hält er den letzten Zugang frei.
Er rückt nach, sobald das Ziel frei wird. Mit einem neuen Befehl kannst du
das Warten beenden.

**Vorrücken** und **Patrouillieren** gelten für die ausgewählten
Bodentrupps. Wähle die Ziele mit Linksklick auf dem Spielfeld oder auf
der Minikarte. Esc oder Rechtsklick bricht die Zielwahl ab. Bis zum
letzten Klick bleibt der bisherige Auftrag bestehen. Mit S beendest du
einen laufenden Auftrag.

Beim Vorrücken zeigt die orange Linie das Marschziel. Sobald kein
angreifbarer Gegner mehr in Reichweite ist, geht der Trupp weiter.
Bei einer Patrouille kannst du beide Punkte frei setzen. Nach dem
ersten Klick zeigt eine violette Linie den Weg zum Mauszeiger.
Ein rotes Feld weist auf einen ungültigen Punkt oder einen fehlenden
Rückweg hin. Auf der Karte sind die Punkte mit 1 und 2 markiert.
Unten siehst du, welchen Punkt der ausgewählte Trupp gerade
anläuft. Für eine Gruppe verteilt das Spiel die Trupps auf getrennte
Plätze an beiden Enden und lässt nach Möglichkeit eine Lücke dazwischen.

**Stellung halten** bleibt als Auftrag sichtbar. In automatischer Haltung
knien die Trupps in Ruhe. Ein besetztes Haus bleibt besetzt. Pioniere
unterbrechen automatische Reparaturen, solange sie ihren Platz gegen
Bodenziele verteidigen. **Halt** beendet auch „Stellung halten“.

Bei **In Deckung gehen** verteilen sich die Trupps auf freie Plätze. Wer
schon geschützt steht, bleibt dort. Intakte und beschädigte Dorfhäuser
kommen infrage, eingestürzte Grabenstücke und Ruinen scheiden als Ziele
aus. Geht die Deckung unterwegs verloren, sucht der Trupp erneut. Am Ziel
bleibt er dort, bis ein neuer Auftrag folgt, er auf Stufe 4 eine Aufgabe
übernimmt oder sich wieder seinem Zug anschließt. Eine ausdrücklich
befohlene Hausbesatzung bleibt im Haus. Die Wege zur Deckung sind hellgrün.

Mit **Kontrollzone einnehmen** bleibt die Gruppe zusammen. Vorrang hat
die Zone, die die meisten ausgewählten Bodentrupps erreichen können.
Bei gleicher Anzahl zählt die geringste Gesamtzahl an Schritten.
Die goldenen Linien zeigen das Ziel. Über die **Buchstaben** neben
dem Befehl kannst du direkt eine Zone wählen und auch eine eigene
verstärken. Ein geführter Zug sichert die Zone. Einzeln beauftragte
Zugmitglieder schließen sich danach wieder an. Freie Trupps bleiben dort,
bis sie einen neuen Auftrag erhalten oder auf Stufe 4 wieder selbst entscheiden.
Ist der Bereich besetzt, warten weitere Trupps in der Nähe auf einen
freien Platz.

Auch einzelne Fußtrupps steuern beim Rückzug direkt ihren Platz im
eigenen Graben an. Für die Platzwahl gilt der
[geordnete Rückzug](#geordneter-rückzug). Das HQ dient dabei
zur Orientierung für die erste Position. Auf Karten ohne eigene Grabenlinie
kommen fertige Sandsäcke, MG-Nester, Artilleriestellungen und zuletzt das HQ
als Ausweichziele infrage.
Die Karte zeigt Rückzugswege in
Türkis und Angriffsziele in Orange. Ein neuer Rechtsklick auf die Karte
ersetzt den jeweiligen Auftrag.

## Einheiten und Bauten

Im HQ-Gefecht und in der Grabenherrschaft beginnen beide Seiten mit je
einem Trupp Infanterie, Scharfschützen und Flammenwerfern.
Klicke links auf **HQ**. Rechts neben der Zeile öffnet sich das Baumenü
mit Kosten, Bauzeiten und Tasten. Wähle eine Baukarte. Das Menü schließt
sich und du kannst den Bauplatz auf der Karte anklicken. Fehlt dir noch
eine **Kaserne** oder **Waffenfabrik**, kommst du über **+ Bauen** in
ihrer Zeile direkt zur Platzierung.

Klicke links oder auf der Karte auf eine fertige Kaserne für Bodentrupps
oder eine Waffenfabrik für Geschütze. Klicke im Menü neben dem Gebäude
beim gewünschten Typ auf **+1**, **+5** oder **+10**. Das Menü bleibt für
weitere Aufträge offen. Zeige auf eine Menge, um unten die Gesamtkosten
und die reine Bauzeit zu sehen. Die Tasten gelten für das ausgewählte
Gebäude. Ein Doppelklick auf seine Zeile zentriert die Kamera.

Mit **× oben im Menü** gibst du die Sicht auf die Karte frei. Das Gebäude
bleibt ausgewählt und die Warteschlange unten bedienbar. Klicke erneut
auf das Gebäude, um das Menü zu öffnen. **Esc** verlässt die Gebäudeauswahl.
Flugplätze wählst du direkt auf der Karte. Beim Offizier kannst du
Trupps direkt für seinen Zug bestellen.

Jede Kaserne und Waffenfabrik hat eine eigene Zeile. Der Balken und die
Sekunden zeigen zunächst den Gebäudebau und danach die jeweils laufende
Einheit, auch wenn du etwas anderes auswählst. Bei **+5** beginnt der
Balken für jede der fünf Einheiten neu. Fehlt Nachschub oder ist der
Ausgang blockiert, steht dort der Grund für die Verzögerung.

![Bei ausgewähltem HQ zeigt die Kaserne noch drei Sekunden für die Infanterie und die Waffenfabrik sechs Sekunden für die leichte Artillerie.](screenshots/spiel/produktion.png)

| Taste | Auswahl | Funktion im Spiel |
| --- | --- | --- |
| 1 | Infanterie | Robuster Trupp für die Zonenkontrolle, 28 Nachschub und 4 Sekunden |
| 2 | Scharfschütze | Großes Sichtfeld und hohe Reichweite |
| 3 | Flammenwerfer | Kurze Reichweite und Bonus gegen Gebäude |
| 4 | Sandsäcke | Mindern Schaden an eigenen Trupps und Bauten im Umkreis |
| 5 | MG-Nest | Verteidigt auch gegen Flugzeuge |
| 6 | Leichte Artillerie | Schnelle Angriffsfolge, 2 × 2 Felder |
| 7 | Feldartillerie | Flächenschaden auf 3 × 3 Feldern |
| 8 | Schwere Artillerie | Hohe Reichweite, Gebäudebonus und 4 × 4 Felder |
| 9 | Flugplatz | Ein fester Platz für einen Doppeldecker |
| 0 | Doppeldecker | Fliegt zum Ziel und kehrt nach dem Auftrag zurück |
| W | Stacheldraht | Sperrt eine Strecke für Bodentruppen beider Seiten |
| P | Pionier | Ermöglicht den Bau vor Ort und repariert eigene Stellungen und Ballone |
| B | Beobachtungsballon | Erweitert die Sicht auf 12 Felder um den Standort, kostet 100 Nachschub und dauert 8 Sekunden |
| O | Offizier | Führt bis zu zwölf Trupps, kostet 100 Nachschub und dauert 8 Sekunden |
| Y | Sanitäter | Versorgt je einen verwundeten Fußtrupp, kostet 70 Nachschub und dauert 5 Sekunden |
| N | Kaserne | Bildet alle sechs Bodentruppentypen aus, kostet 120 Nachschub und dauert 8 Sekunden |
| Umschalt + N | Waffenfabrik | Baut alle drei Geschützklassen, kostet 180 Nachschub und dauert 12 Sekunden |

Im Gefecht kostet jeder Bauabschnitt bei Baubeginn Nachschub und kann schon beim Aufbau
zerstört werden. Wähle eine Baustelle und drücke die Löschtaste, um die
Hälfte der Kosten zurückzuerhalten. Fertige Stellungen lassen sich ohne
Erstattung räumen. Das Hauptquartier kann weder ersetzt noch abgerissen
werden. Ein Schloss am HQ kennzeichnet in der Grabenherrschaft den Schutz
vor jeglichem Schaden.

### Kaserne und Warteschlange

Jede fertige Kaserne hat eine eigene Warteschlange. Wähle sie links oder
auf der Karte aus. Bei einem Gebäudewechsel siehst du die Warteschlange
ab dem laufenden Auftrag. Mit den Pfeilen kannst du weitere Aufträge ansehen.

Klicke für die abgebildete Bestellung auf **+10** bei der
Infanterie, je **+5** bei Scharfschützen und Flammenwerfern und zweimal
auf **+1** beim Pionier. Direkt aufeinanderfolgende Aufträge desselben Typs
werden zusammengefasst. Mit Esc oder **Zurück** verlässt du die Leiste.
Die Ausbildung läuft weiter.

![Das Menü neben der Kaserne zeigt sechs Truppentypen. Unten stehen 22 Trupps in vier Aufträgen und der Löschhinweis.](screenshots/spiel/kaserne.png)

- Nachschub wird für jeden Trupp erst bei Ausbildungsbeginn abgebucht.
  Fehlt er, wartet die Kaserne und setzt die Reihe automatisch fort.
- Die Anzeige zählt den laufenden Trupp mit. Ein **Rechtsklick** auf einen
  Auftrag entfernt einen Trupp. Ein Klick auf **× am Auftrag** streicht
  den ganzen Auftrag. Brichst du damit die laufende Ausbildung ab,
  erhältst du die Hälfte der Kosten für diesen Trupp zurück.
- Jeder neue Trupp erscheint direkt neben der Kaserne und macht nach
  Möglichkeit den Ausgang frei. Sind alle vier Nachbarfelder belegt, wartet
  er ohne weitere Kosten. Bei Zerstörung oder Rückbau entfällt die dortige
  Warteschlange. Bereits ausgerückte Trupps bleiben im Spiel.
- **1**, **2**, **3**, **P**, **O** und **Y** bestellen je einen Trupp in der gewählten Kaserne.
  Auch neue Scharfschützen kommen ausschließlich aus der Kaserne. Du kannst
  sie mit **+1**, **+5** und **+10** in jede gemischte Reihe einfügen.

### Automatische Verteilung

Jede Kaserne hat eine eigene Einstellung für **Infanterie, Scharfschützen
und Flammenwerfer**. Die Bauvorschau zeigt die Vorgabe. Wähle die fertige
Kaserne und klicke unter **Ausrücken** auf die gewünschte Option oder
wechsle mit **G**. Es zählt die Einstellung, wenn der Trupp die Kaserne
verlässt. So kannst du auch während einer Serie wechseln. Bereits
ausgerückte Trupps behalten ihre Aufgabe.

| Vorgabe ab Stufe 3 | Wo sie gilt | Was die Trupps tun |
| --- | --- | --- |
| **Gehe in den Graben** | Hinter der eigenen Grabenlinie oder im Baubereich des HQ (fünf Felder) | Sie besetzen zuerst die vorderste eigene Grabenlinie. Der erste Trupp geht möglichst auf Höhe des HQ in den Graben. Die nächsten füllen die Lücken zu beiden Seiten. |
| **Verteile dich und verteidige die Stellung** | Vor der eigenen Grabenlinie im Niemandsland, auch an eroberten Punkten außerhalb des HQ-Bereichs | Sie verteilen sich auf freie Plätze zwei bis sechs Felder um die Kaserne und verteidigen den Ort. Sie bleiben dort auch dann, wenn hinten ein Grabenplatz frei wird oder die Kaserne verloren geht. |

Die Trupps berücksichtigen bereits vergebene Plätze, auch wenn mehrere
Kasernen gleichzeitig Trupps entsenden.

- Bei **Gehe in den Graben** besetzen die Trupps die hinteren Gräben,
  sobald vorne kein freier Platz erreichbar ist.
- **Reserve** bedeutet, dass gerade kein freier Grabenplatz erreichbar ist.
  Der Trupp wartet bei der Kaserne und rückt bei einer Lücke nach. Zerstörte
  Abschnitte bleiben frei. Andere eigene Fußtrupps können die Posten
  auf dem Weg zur Leiter passieren.
- **Flammenwerfer** halten bei beiden Einstellungen möglichst auch
  diagonal ein Feld Abstand zu anderen Trupps. Bei wenig Platz kann der
  Abstand kleiner ausfallen.
- **Pioniere** sammeln sich nach der Ausbildung meist drei bis vier
  Felder von der Kaserne entfernt und halten die Ausgänge frei. Dort
  können sie wie gewohnt bauen und automatisch reparieren.

Auf **Stufe 1 und 2** gibt es keine automatische Verteilung nach der Ausbildung.
Auf **Stufe 4** können freie Trupps bei beiden Einstellungen selbstständig
andere Ziele wählen. Wähle einen Trupp auf der Karte, um unten seinen Auftrag zu sehen.
Auswählen, Gruppieren und Zentrieren lassen sie aktiv. Ein gültiger
eigener Befehl, **Halt** oder eine Haltungswahl beendet die Verteilung.
Bei **Rückzug (T)** und **Umschalt + T** gilt die Grabenverteilung
ab dem Befehl unabhängig von der Kaserne für alle Fußtrupps, einschließlich
der Pioniere, Offiziere und Sanitäter.

### Schutz bei direktem Beschuss

Bei allen Fußtrupps beider Seiten kann ein direkter Angriff sein Ziel
verfehlen. Die Chance beträgt **20 Prozent**, wenn der Trupp in einem
Trichter, einer Ruine, einem Haus oder im Schutz eigener fertiger
Sandsäcke steht. Ein Baum schützt nur, wenn sein Stamm auf dem nächsten
Feld in Richtung des Angreifers steht. Im **intakten Graben** gilt
die Chance ausschließlich bei **mehr als zwei Feldern** Abstand zum
Angreifer. Verschüttete Grabenfelder bieten keinen Schutz.

Es gibt pro Angriff höchstens eine solche Prüfung. Der bisherige
Schadensabzug durch das Gelände bleibt bei Treffern erhalten.
Flächenschaden bleibt unverändert. Die Regel gilt auch für Trupps ohne
Offizier. Knien allein gewährt keinen zusätzlichen Schutz.

### MG und Geschütze erkennen

Im Baumenü und in der Waffenfabrik siehst du die Modelle deiner Seite.
Zeige auf ein Geschütz, um seine vollständige Bezeichnung zu lesen.
Die Tasten, Reichweiten, Kosten und Feueraufträge gelten für beide Seiten.

| Taste | Rolle | Britische und australische Verbände | Deutsches Reich |
| --- | --- | --- | --- |
| **5** | MG-Nest | Vickers Mk I auf Dreibein | Maxim MG 08 auf Schlittenlafette |
| **6** | Leichte Artillerie · Feldkanone | QF 18-Pounder | 7,7 cm FK 96 n.A. |
| **7** | Feldartillerie · Feldhaubitze | QF 4.5-inch Howitzer Mk I | 10,5 cm lFH 98/09 |
| **8** | Schwere Artillerie · schwere Haubitze | BL 6-inch 26 cwt Howitzer | 15 cm sFH 13 L/14 |

Die Bedienmannschaft gehört zur Waffe. Mit einem Befehl verlegst du
das ganze Geschütz. Die Trümmer eines Geschützes verschwinden nach
kurzer Zeit. Ein zerstörtes MG-Nest bleibt als Deckung auf der Karte.
[Bilder und historische Einordnung](Somme-1916.md#mg-und-artillerie-im-juli-1916)

### Waffenfabrik und mobile Artillerie

**Umschalt + N** öffnet die Vorschau. Die Fabrik braucht vier freie Felder
im Quadrat. Halte an der markierten Torseite mindestens eine Ausfahrt frei.
Nach zwölf Sekunden kannst du die Fabrik auf jedem ihrer vier Felder auswählen.
**6**, **7** und **8** bestellen leichte, Feld- und schwere Artillerie.
Jede Fabrik hat eine eigene Warteschlange mit **+1**, **+5** und **+10**.
Abrechnung und Storno funktionieren wie in der Kaserne. Ist das Tor blockiert,
bleibt das fertige Geschütz ohne weitere Kosten im Werk.

![Die Waffenfabrik zeigt den Munitionsbedarf pro Schuss. Unten wartet die schwere Artillerie auf Nachschub.](screenshots/spiel/waffenfabrik.png)

Ohne eigenen Befehl verteilen sich die Geschütze hinter dem eigenen Graben.
Ist die vordere Linie abgeschnitten, nutzen sie erreichbare Plätze hinter der
weiter hinten gelegenen Linie. Ein **Rechtsklick** auf freien Boden verlegt
die Auswahl mit halber Infanteriegeschwindigkeit. Gräben einschließlich
Leitern und Einbruchstellen, Trichter und die Talsenke sind gesperrt.

Geschütze feuern nur auf Befehl. **F** wählt einen sichtbaren Gegner,
**Umschalt + F** ein Feld und **I** eine Linie. **Angreifen** steht unter
**Allgemein**, bei mitgewählten Fußtrupps im Menü **Mehr**. **Dauerfeuer**,
**Trommelfeuer**, **Sperrfeuer** und **Feuer einstellen** stehen direkt
unter **Spezialfähigkeiten**.
Ein Feuerauftrag beendet die Fahrt nach dem aktuellen Schritt. Erst im
Stand kann das Geschütz feuern. Mit **S** hältst du es an.

### Artilleriemunition

Alle Geschütze deiner Seite teilen sich einen Vorrat. Du startest mit
**24 von 32**. Alle **30 Spielsekunden** erhältst du automatisch **8 plus
1 je gehaltener Zone**. Oben neben dem Nachschub siehst du den Vorrat,
die Lieferung bei aktuellem Besitz und die Zeit bis dahin. Der Besitz
im Moment der Lieferung entscheidet. Mehr als 32 kannst du nicht lagern.
Weitere Waffenfabriken und Geschütze erhöhen die Lieferung nicht.

| Geschütz | Verbrauch je Schuss | Schüsse aus 32 Einheiten Munition |
|---|---:|---:|
| Leichte Artillerie | 1 | 32 |
| Feldartillerie | 2 | 16 |
| Schwere Artillerie | 4 | 8 |

Beim Auswählen siehst du, wie lange der Vorrat bei voller Feuergeschwindigkeit
ungefähr reicht. Die Schätzung zählt die ausgewählten Geschütze und alle
anderen eigenen Geschütze mit Feuerauftrag. Künftige Lieferungen kommen
noch hinzu. Munition wird erst beim Abschuss verbraucht.

Reicht der Rest für ein Geschütz nicht aus, wartet es. Andere Geschütze
können den Rest nutzen. Mit der nächsten Lieferung geht das Feuer automatisch
weiter. **Alle Geschütze · Feuer aus** beendet auch wartende Aufträge.
Nutze den Stopp vor einem eigenen Vorstoß, damit du keine nachrückenden
Trupps triffst und für den nächsten Angriff Munition ansparst.

[![Die Feldartillerie in Pozières wartet 17 Sekunden auf Munition. Die Befehlsleiste zeigt den laufenden Auftrag und die Schusskosten.](screenshots/spiel/feuerpause.png)](screenshots/spiel/feuerpause.png)

*Zeige oben auf **Munition**, um unten den Zonenbonus und die Kosten je Schuss zu sehen.*

Deine drei Feldgeschütze stehen zum **Sperrfeuer** bereit, der Vorrat ist
leer und du hältst keine Zone. Die nächste Lieferung reicht für vier
Schüsse. Vom ersten bis zum vierten Schuss vergehen nur 2,5 Sekunden.
Danach bleiben dem Gegner 27,5 Sekunden bis zum nächsten Beschuss.
Für den Computer gelten dieselben Regeln. Nur in der freien Übung ist
die Munition unbegrenzt.

### Reichweite und automatische Deckung

Der rote Innenring einer Artilleriestellung markiert den Mindestabstand.
Der äußere Ring zeigt die maximale Reichweite. Beide Grenzen zählen mit.

| Artillerie | Beaumont-Hamel | Pozières | Schadensfläche |
| --- | ---: | ---: | ---: |
| Leichte Artillerie | 4 bis 15 Felder | 4 bis 17 Felder | 2 × 2 Felder |
| Feldartillerie | 4 bis 25 Felder | 4 bis 27 Felder | 3 × 3 Felder |
| Schwere Artillerie | 10 bis 84 Felder | 10 bis 84 Felder | 4 × 4 Felder |

Steht die Stellung ein Feld hinter dem vorderen eigenen Graben, reicht
die leichte Artillerie ungefähr 30 Prozent ins Niemandsland und die
Feldartillerie etwa bis zur Mitte. Maßgeblich ist der mittlere Abstand
der vorderen Grabenlinien auf der jeweiligen Karte. Der angezeigte
Radius zählt vom aktuellen Standort des Geschützes.

Die schwere Artillerie kostet **630 Nachschub** und kann alle **30 Sekunden**
feuern. Von geeigneten Standorten rund um das eigene HQ erreicht sie auf
beiden Karten auch die hinteren gegnerischen Gräben. Das gegnerische HQ
ist für sie als direktes Ziel gesperrt, auch von vorgezogenen Stellungen.
Im HQ-Gefecht können zufällige Treffer und Flächenschaden das HQ beschädigen.

Nur die schwere Artillerie streut. Das Spiel wählt das Einschlagfeld
zufällig aus einem Quadrat von **5 × 5 Feldern** rund um das Ziel.
Am Kartenrand zählen nur Felder auf der Karte. Nach dem Abschuss bleibt
der Einschlagort fest, auch wenn der anvisierte Trupp weiterläuft.
Ein helles Fluglicht folgt dem Bogen bis zum tatsächlichen Einschlag.
Bei gegnerischen Schüssen siehst du nur den Teil in deinem Sichtbereich.

Ein Pfeifton und ein **!** warnen vor einem Einschlag. Alle sechs
Bodentruppentypen beider Seiten können ab Stufe 2 reagieren, sofern
sie keinen direkten Auftrag haben. In den
**1,5 Sekunden** bis zum Einschlag suchen sie einen freien Graben,
einen Trichter oder ein Dorfgebäude, das sie noch erreichen können.
Im eigenen Graben suchen sie nach einem freien Bunker. Ohne erreichbare
Deckung legen sich freie Trupps in automatischer Haltung hin. Ein direkter
Auftrag gilt auch während der Warnung.

Ab Stufe 3 halten freie Trupps nach Möglichkeit Abstand, besonders zu eigenen
Flammenwerfern. Scharfschützen suchen bei Sichtkontakt auch vor dem ersten
Treffer nach geschützten Plätzen, von denen sie aus der Distanz wirken
können. Bei Beschuss durch Fußtrupps oder ein MG-Nest hat das Weiterkämpfen
Vorrang. Ein Trupp wechselt auf ein benachbartes Deckungsfeld, wenn er den
Angreifer von dort aus weiter bekämpfen kann. Mit **Stellung halten**
bleibt er bei diesem Beschuss am Platz.

### Flächenschaden und Rauch

Artillerieeinschläge treffen eigene und gegnerische Bodentruppen, Stellungen, Bauten
und Dorfhäuser im Quadrat. Das direkte Ziel erhält seinen Treffer einmal,
weitere Ziele die Hälfte des Grundschadens. Deckung gilt weiterhin.
Bei gerader Kantenlänge liegt das zusätzliche Feld in Einschlagsrichtung,
bei gleicher Koordinate in Richtung der höheren Feldnummer.

Wenn kein Bajonetttreffer möglich ist, setzt Infanterie gegen gegnerische
Bodentrupps in bis zu zwei Feldern Entfernung automatisch **Handgranaten** ein.
Vor dem Wurf prüft sie
das Zielfeld und mögliche Fehlwürfe auf eigene Einheiten. Ohne sichere
Möglichkeit bleibt es beim normalen Angriff. Die Handgranate ersetzt einen
Angriff und hat **8 Sekunden Abklingzeit**. Bei Auswahl eines Trupps siehst
du die Restzeit. Mit **70 %** Wahrscheinlichkeit landet die Granate auf
dem anvisierten Feld. Nach einer halben Sekunde erhalten alle Bodenziele
im tatsächlichen Quadrat von **2 × 2 Feldern** je 28 Schadenspunkte vor
Abzug der Deckung. Auch neu hineingelaufene Trupps können getroffen werden.
Der Rauch verzieht sich innerhalb von vier Sekunden. Für beide Seiten
gelten dieselben Regeln.

Beim normalen Angriff verursachen Flammenwerfer pro Sekunde rund 27 Prozent
mehr Schaden als Infanterie. Geht ein solcher Trupp verloren, explodiert er mit
**80 Prozent Wahrscheinlichkeit**. Die Explosion trifft weitere Ziele
auf **2 × 2 Feldern** einschließlich des Verlustfelds. Der Schaden beträgt
vor Abzug der Deckung 40 Punkte.
Eine Explosion kann weitere auslösen.

Für Handgranaten, die drei Artillerieklassen und Flammenwerfer gibt es
je vier zufällig ausgewählte Explosionsformen. Die Handgranate erzeugt
den kleinsten Effekt. Bei der Artillerie wächst die Explosion mit der
Größe der betroffenen Fläche. Die Variante hat keinen Einfluss auf
Schaden oder Sicht.

Erde fliegt hoch und Rauch zieht über das Gelände. Die Wolken werden
breiter und lösen sich innerhalb von elf Spielsekunden auf. Überlagerungen
verdichten den Rauch. Sobald die Sichtlinie zu dicht verqualmt ist, verlieren
beide Seiten den Sichtkontakt und die automatische Zielerfassung für
Bodentrupps. Auf unmittelbar benachbarten Feldern bleiben sie erkennbar.

### Gebäude und Ruinen

Das **Hauptquartier belegt 2 × 2 Felder**. Auf jedem dieser Felder kannst
du dasselbe Gebäude auswählen. Es hat einen gemeinsamen Lebensbalken.
In Beaumont-Hamel weht am alliierten HQ der Union Jack, in Pozières die
australische Blue Ensign. Beide deutschen HQs zeigen Schwarz-Weiß-Rot.
Kasernen, Waffenfabriken und Flugplätze tragen bis zur Zerstörung dieselbe Flagge wie ihr HQ.
Die [Quellen zu den Flaggen](Somme-1916.md#flaggen-der-hauptquartiere)
erläutern die Auswahl für Juli 1916.

Schäden erkennst du schon am Dach. Mit weiteren Treffern brechen Wände
ein, Sparren liegen frei und am Ende bleiben Mauerreste und Balken liegen.
In Pozières sind einige Häuser und Scheunen bereits zu Beginn beschädigt.
Wenn du die Maus über ein Haus bewegst, siehst du die verbleibenden Lebenspunkte.

**Besetzen.** Wähle einen Bodentrupp und klicke mit rechts auf ein freies
Haus oder eine Scheune. Solange das Gebäude steht, kann ein Trupp hinein.
Das gilt für alle sechs Bodentruppentypen beider Seiten. Bei einer Gruppenauswahl geht der Trupp mit dem kürzesten Weg hinein.
Die anderen behalten ihre Aufträge. Hauptquartiere, Kasernen, Waffenfabriken
und Flugplätze bleiben ihren eigenen Aufgaben vorbehalten.

**Im Haus.** Bewaffnete Soldaten gehen in Deckung und schießen selbstständig
aus den Fenstern. Der obere Balken am Haussymbol zeigt die Gesundheit des
Trupps, der untere den Gebäudezustand. Ein intaktes Haus verringert den
Schaden durch Treffer um 50 Prozent. Mit zunehmenden Schäden sinkt der
Schutz auf 45, 40 und schließlich 30 Prozent.

**Verlassen.** Klicke auf das besetzte Haus oder sein Symbol. Ein Rechtsklick
auf ein freies Feld schickt den Trupp dorthin. Mit **E** oder **Gebäude
verlassen** wechselt er auf ein freies Nachbarfeld. Mit **S** brichst du
einen laufenden Auftrag ab. Ein Trupp im Haus bleibt dabei in Deckung.

**Angreifen.** Mit **Alt (⌥) + Rechtsklick** greifst du auch ein leeres
Haus an. Bei sichtbarer gegnerischer Besatzung genügt ein Rechtsklick.
Nahe Artillerieeinschläge können das Haus ebenfalls beschädigen.

**Einsturz.** Die Besatzung verliert einmalig 40 Prozent ihrer maximalen
Lebenspunkte. Das kann einen angeschlagenen Trupp vollständig ausschalten.
Überlebende stehen zunächst in den Trümmern. Ein bereits bestätigter
Marsch oder eine Patrouille läuft weiter. Mit Rechtsklick kannst du auch
andere Bodentruppen in eine freie Ruine schicken. Dort erleiden
sie rund **20 Prozent weniger Schaden**. Die Trupps können auch durch die
Trümmer laufen. Du kannst im eigenen Baubereich auf einer freien Ruine
bauen. Der Neubau räumt die Trümmer sofort weg. Die Ausbildung eines
Trupps erhält die Deckung. Beim freiwilligen Rückbau entsteht keine Ruine.

Nach dem HQ-Gefecht führt **Schlachtfeld** zum zerstörten Hauptquartier.
In der Grabenherrschaft öffnet sich die Ansicht bei Graben B.
Du kannst die Kamera bewegen und zoomen. Mit **Esc** oder
**Zur Auswertung** kehrst du zum Ergebnis zurück.

### Baubereiche

Der Bauradius von fünf Feldern zählt ab dem nächsten der vier HQ-Felder.
Gehaltene Zonen, fertige MG-Nester und stehende Geschütze öffnen im
Umkreis von drei Feldern einen Baubereich. Während der Ausfahrt und
Fahrt entfällt der Radius des Geschützes bis zum Stillstand. Die freien
Felder für die gewählte Karte sind türkis markiert.

Schicke einen Pionier mit Rechtsklick an einen Bauplatz. Sobald er dort
steht, kannst du im Umkreis von drei Feldern Gebäude und Befestigungen errichten.
Das umfasst Sandsäcke, Draht, MG-Nester, Waffenfabriken, Kasernen, Flugplätze und die
Bodenstation des Beobachtungsballons.
Die zusätzlichen Felder sind goldfarben. Wählst du den Pionier oder eine
fertige Stellung aus, zeigt ein goldener Kreis ihren Bauradius.

Zieht der Pionier weiter oder geht eine Stellung verloren, entfällt der
jeweilige Baubereich. Bereits begonnene Bauabschnitte werden fertiggestellt.
Eine fertige Stellung eröffnet dort wieder alle Bauoptionen.

### Doppeldecker

Drücke **9** für den Flugplatz. **Eingabe** bestätigt den weiß markierten
Bauplatz beim HQ. Der Vorschlag hält nach Möglichkeit Abstand zum
Grabenrand. Du kannst auch ein freies, farbig markiertes Feld
anklicken. Mit **H** kommst du zum Vorschlag zurück. Das HQ selbst
bleibt belegt. Im Gefecht kostet der Flugplatz 150 Nachschub.

Klicke den fertigen Platz an und bestelle mit **Bauen** oder **0** einen
Doppeldecker für 95 Nachschub. Nach sechs Sekunden rollt er aus dem
Hangar und wartet startbereit. Wähle die Maschine auf dem Vorfeld
oder mit **0** am Flugplatz. Rechtsklick gibt ein
Ziel vor. Über einem leeren Zielfeld dreht sie eine Runde. An einem
besetzten Ziel bleibt sie, bis der Gegner das Feld verlässt oder
ausgeschaltet ist. **S**, **T** oder Rechtsklick auf einen eigenen
Flugplatz ruft sie zum Heimatflugplatz zurück.

Nach jedem Auftrag landet die Maschine auf ihrem eigenen Platz. Ein neuer
Auftrag im Landeanflug wartet bis zum Ende des Ausrollens. Auch während
des Flugs bleibt der Platz belegt. Erst nach einem Abschuss kannst du
Ersatz bestellen. Geht der Platz verloren, verlierst du auch die Maschine.
Am Boden gibt sie keine zusätzliche Sicht.

### Befestigungen und Reparaturen

Wähle **4** für Sandsäcke oder **W** für Stacheldraht. Ziehe eine Linie
oder klicke Anfang und Ende an. Die Vorschau zeigt alle Abschnitte und
den Gesamtpreis. Beide Enden zählen mit, auch schräge Linien schließen
über gemeinsame Feldkanten an. Rot markierte Felder musst du vor der
Bestätigung vermeiden. **Esc** oder Rechtsklick verwirft die Vorschau.

Pro Seite wird jeweils ein Abschnitt bezahlt und gebaut. Draht kostet
20 Nachschub und dauert zwei Sekunden, Sandsäcke kosten 35 und dauern drei.
Fehlt Nachschub, wartet die Reihe. Wird ein Feld nach der Bestätigung belegt
oder fällt es aus dem Baubereich, entfällt dieser Abschnitt kostenlos.
Mit Umschalt bleibt die Baukarte für die nächste Linie aktiv.

Fertige Sandsäcke verbinden sich mit eigenen Sandsäcken, fertiger
Stacheldraht mit eigenem Stacheldraht. Eine gemeinsame Feldkante genügt.
Ecken, Abzweigungen und Kreuzungen passen sich automatisch an. Jeder
Abschnitt bleibt einzeln auswählbar, abbaubar und zerstörbar.

Ein Pionier kostet 75 Nachschub und braucht 5 Sekunden. Ab Stufe 3 repariert
er innerhalb von drei Feldern automatisch ein beschädigtes eigenes MG-Nest,
eine der drei Artilleriestellungen oder einen Beobachtungsballon. Er beginnt
mit dem niedrigsten verbleibenden Anteil an Lebenspunkten. Ein grünes Plus
markiert die laufende Reparatur. Sie kostet keinen Nachschub und stellt
acht Lebenspunkte pro Sekunde wieder her. Mehrere Pioniere können sich auf
unterschiedliche Ziele verteilen. Pro Ziel arbeitet ein Trupp.

Wähle den Pionier und klicke mit der rechten Maustaste auf eine beschädigte
Stellung, die Hülle oder die Bodenstation eines Ballons. Alternativ wählst
du **Reparieren** und klickst auf ein markiertes Ziel. Dann erhalten nur
die ausgewählten Pioniere den Auftrag. Dieser Auftrag hat
Vorrang. Der Pionier läuft bei Bedarf in Reichweite. Ein neuer Marschbefehl
unterbricht die Reparatur. Mit **S** beendest du den Auftrag und hältst
den Trupp an. **J** gibt ihn wieder frei.

### Beobachtungsballon

Wähle die Karte „Ballon“ oder drücke **B**. Klicke auf einen freien eigenen
Bauplatz, auch beim Pionier. Der Ballon ist mit einem Seil an seine
Bodenstation gebunden und steigt während des Baus auf. Seine Sicht wird
mit der Fertigstellung aktiv. Sie erlaubt dir, weitere gegnerische Einheiten
zu sehen. Der Baubereich bleibt unverändert.

Klicke auf die Hülle oder die Bodenstation, um den Ballon auszuwählen.
Die Sichtweite erscheint auch auf der Minikarte. Das britische Zeichen
besteht aus blau-weiß-roten Kreisen, das deutsche aus einem hell umrandeten
schwarzen Kreuz. Ein Ballon hat 90 Lebenspunkte und keinen eigenen Angriff.

Nur Infanterie, MG-Nester und Doppeldecker können im Spiel
gegnerische Ballone treffen. Bei einem Rechtsklick auf einen sichtbaren
Ballon behalten andere Truppentypen in der Auswahl ihre bisherigen Aufträge.
Bei Abschuss oder Rückbau entfällt die zusätzliche Sicht sofort. Der Platz
wird wieder frei.

### Haltung und Granattrichter

Wähle einen oder mehrere Bodentrupps. Unten rechts findest du
**A** für Automatik, **K** für Knien und **L** für Liegen. Du kannst die
Schaltflächen anklicken oder die Tasten drücken. Beim Marsch stehen die
Soldaten auf und nehmen am Ziel die gewählte Haltung wieder ein.

Im Automatikmodus reagieren die Trupps auf Gelände, eigene Angriffe und
eingehende Treffer. Im Graben ducken sie sich und richten sich beim
Schießen auf. Die gewählte Haltung beeinflusst die Animation. Der
Schadensschutz hängt vom Gelände ab.

Ein Rechtsklick in einen Granattrichter schickt den Trupp in Deckung.
Dort nimmt er rund 20 Prozent weniger Schaden. Das Verlassen dauert
eine halbe Sekunde länger. Gebäude brauchen ebenen Boden.

### Schützengräben

Beaumont-Hamel hat **78 × 32 Felder**, Pozières **76 × 32 Felder**.
Zwischen den vordersten Gräben liegen im Mittel rund 48 beziehungsweise
52 Felder. Ein Rechtsklick in den Graben lässt den Trupp über die Kante
springen. Im intakten Graben nimmt er ein Viertel weniger
Schaden. Gib ihm ein Ziel außerhalb, dann führt ihn die Wegfindung automatisch
über eine Leiter oder eine eingestürzte Stelle. Bei näherem Zoom erkennst du
Leitern am goldenen Leitersymbol und Einbruchstellen am hellblauen Winkel.
An den drei Zielgräben stehen Leitern auf beiden Seiten, an den übrigen
Ausstiegen jeweils eine Leiter. Das Ausstiegsfeld
kannst du weiter in beide Richtungen verlassen.

Bei Artilleriewarnung laufen freie Fußtrupps ab Stufe 2 im eigenen Graben zum
nächsten erreichbaren Bunker. Die kleinen Dachzeichen markieren die Eingänge.
Jeder Bunker bietet **drei Trupps** Platz. Die Zahl zeigt die eigene Belegung,
die fünf Striche zeigen den verbleibenden Schutz. Unter der Erde sind die
Trupps geschützt, können aber weder beobachten noch kämpfen.

Nach einer Artilleriewarnung kehren die Trupps nach **zehn Sekunden**
an ihre Plätze zurück. Die [Rückzugsreserve](#geordneter-rückzug) bleibt
im Bunker, bis sie in den Graben nachrücken kann. **J** gibt die Reserve
frei. Ein direkter Befehl holt die Trupps sofort heraus. Nähert sich ein gegnerischer Bodentrupp der verbundenen
Grabenlinie auf **zehn Felder** oder weniger, kommen sie sofort heraus.
Solange der Gegner so nah ist, bleiben sie oben.

Ein gewöhnlicher Grabenabschnitt stürzt beim ersten direkten Artillerietreffer
ein. Ein Bunker hält fünf direkte Treffer aus und stürzt beim sechsten ein.
Nahe Einschläge zählen dafür nicht. Am eingestürzten Abschnitt entfällt die Deckung.
Beide Seiten können dort bis zum Ende der Partie herausklettern.

### Wegvorschau

Wähle einen Bodentrupp und zeige auf ein freies Feld oder einen
Zielbuchstaben. Die gestrichelte Vorschau zeigt den Weg. Gold markiert
langsame Abschnitte. Bei mehreren Einheiten siehst du die Schätzung für
den Offizier oder einen vorderen Trupp. Ein Warteplatz liegt außerhalb
des besetzten Ziels. Die Zeit bezieht sich auf den Weg und enthält keine
Einnahmezeit. Andere Trupps und neue Hindernisse können die Ankunft
verzögern. Erst der Rechtsklick oder Ctrl-Klick gibt den Auftrag.

### Kamera und Pause

Halte den Zeiger oben, unten, links oder rechts am Bildschirmrand, im
Fenstermodus am Fensterrand. Die Kamera schwenkt weiter, solange der
Zeiger dort bleibt. In den Ecken bewegt sie sich diagonal. Auch am
inneren Rand der Spielfläche kannst du schwenken. Über den Bedienleisten
hält die Kamera an, bis du den schmalen äußeren Rand erreichst.
Ziehe die Karte mit der mittleren Maustaste oder verschiebe sie per
Trackpad mit zwei Fingern. Beim Heranzoomen wird das Wischen feiner.
Die Bewegung läuft kurz und weich aus. Ein Klick stoppt sie.
Mausrad und Spreizgeste zoomen zum Mauszeiger. Die Pfeiltasten bewegen
die Ansicht direkt. H springt zum Hauptquartier. Ein Klick auf die
Minikarte fährt zum gewählten Ort, ein Rechtsklick gibt einen Auftrag.

Halte **Komma** oder **Punkt** gedrückt, um die Karte frei zu drehen.
Auf dem Trackpad hältst du **Umschalt** und wischst mit zwei Fingern
waagerecht. Mit der Maus hältst du **Umschalt** und ziehst mit der
mittleren Maustaste. **Tab kurz drücken** wechselt zwischen der schrägen
3D-Ansicht und der senkrechten Draufsicht. Ausrichtung und Auswahl bleiben erhalten.
**Tab halten** öffnet die taktische Karte. Eigene Einheiten erscheinen als
Quadrate, sichtbare Gegner als Rauten. Der helle Rahmen zeigt deinen
Ausschnitt. Klicke auf den gewünschten Ort und lasse Tab los, um mit
derselben Blickrichtung und Zoomstufe dorthin zu springen. Ohne Klick
oder mit **Esc** bleibst du am bisherigen Ort. Die Partie läuft weiter.

![Taktische Karte von Serre mit dem neuen Bildausschnitt im hellen Rahmen](screenshots/spiel/taktische-karte.png)

Die Minikarte behält ihre Orientierung und zeigt den gedrehten Ausschnitt.

Abgedunkelte Gebiete liegen außerhalb der Sichtweite. Beide Hauptquartiere
und die Kontrolle über die Ziele sind immer bekannt. Die Leertaste pausiert.
Im laufenden oder pausierten Gefecht fragen **R** und **Neu starten**
vor dem Zurücksetzen nach. **Abbrechen** ist vorausgewählt. **Esc**
kehrt zum bisherigen Spiel oder zur Pause zurück. Zum Bestätigen klickst
du auf **Neu starten** oder drückst **→** und **Eingabe**. In der freien
Übung, im Übungsheft und nach Partieende startet **R** sofort neu.
Mit „Zur Auswahl“ geht es zurück ins Menü.
„Beenden“ schließt das Spiel auch im Vollbild. Der Knopf befindet sich im
Hauptmenü, in der Einweisung, in der Pause und im Ergebnisfenster.

[↑ Zum Inhaltsverzeichnis](#redoubt--spielhandbuch) · [Zurück zu Redoubt](../README.md)
