# Beenden nach einer großen Übung · 18. Dezember 2026

Nach „Beenden“ in der Pause von Beaumont-Hamel blieb das letzte Bild
der freien Übung sichtbar. Laut macOS-Protokoll endete der Prozess mit
Status 0. Der Fensterserver ersetzte das Spielfenster durch ein Standbild
und entfernte den Vollbildbereich erst rund 206 Sekunden später.

[Redoubt](../Game/Lobby.cs) fordert jetzt zuerst das Verlassen des
Vollbilds bei macOS an. [Godot 4.8](https://github.com/godotengine/godot/blob/4.8-stable/platform/macos/display_server_macos.mm#L2194-L2199)
setzt beim Zuweisen des Fenstermodus das Vollbildkennzeichen sofort zurück.
Beim direkten Aufruf von `toggleFullScreen:` aktualisiert Godot es erst
[nach dem Wechsel](https://github.com/godotengine/godot/blob/4.8-stable/platform/macos/godot_window_delegate.mm#L157-L168).
Währenddessen bleiben die Simulation und weitere Eingaben gesperrt.
Bleibt die Bestätigung aus, beendet Redoubt das Warten nach 2,5 Sekunden
mit einer Warnung und schließt das Spiel.

Der [Beendentest](Erweiterungen.md#prüfen-auf-macos) lief im signierten
macOS-Export auf einem M2 Pro mit Metal und Forward+. Die Zeit vom Klick
bis zum Prozessende umfasst den Wechsel zurück zum Schreibtisch.

| Ausgangslage | Auflösung | Läufe | Zeit bis zum Prozessende |
| --- | --- | ---: | ---: |
| Freie Übung in Beaumont-Hamel, 104 eigene Trupps beim Angriff | 3456 × 2168 | 3 | 0,727–0,731 s |
| Freie Übung in Pozières, 104 eigene Trupps beim Angriff | 3456 × 2168 | 3 | 0,732–0,805 s |
| Pause kurz nach Gefechtsbeginn | 3456 × 2168 | 1 | 0,730 s |
| Hauptmenü | 3456 × 2168 | 1 | 0,743 s |
| Freie Übung in Beaumont-Hamel im Fenster | 1280 × 800 | 1 | 0,184 s |

Alle neun Prozesse endeten mit Status 0. In allen acht Vollbildläufen
entfernte macOS den jeweiligen Vollbildbereich vor dem Beenden der App.
Eine zweite Schließanforderung während des Wechsels blieb ohne Wirkung.
Auch beim separaten Test mit ⌘Q im Hauptmenü entfernte macOS den
Vollbildbereich, bevor Redoubt das Fenster schloss.

# Leistungsaufnahme im Gefecht · 18. Dezember 2026

Der macOS-Export bietet **30, 40 und 60 FPS**. Die neue Vorgabe von
30 FPS halbiert die Zahl der zu zeichnenden Bilder. Der
Abstand zwischen zwei Bildern steigt dadurch von 16,7 auf 33,3 ms.
Die Spieluhr läuft mit vier Schritten pro Sekunde weiter. Kleine
Truppsymbole kommen aus einer gemeinsamen Textur. Bei unveränderter
Beinhaltung entfällt die erneute Berechnung beider Knie und Hüften.
Die .NET-Laufzeit optimiert Methoden beim ersten Aufruf. Das kann Arbeit
aus dem Gefecht zum Start der Partie verschieben.

## Vergleich der Standardeinstellungen

Apple M2 Pro, macOS, Godot 4.8 .NET, Metal 4, Forward+, 3456 × 2168
Pixel, Zoom 10, FXAA, SSAO, Schatten und alle Effekte. Als Referenz
diente `1d2136e` mit der erweiterten Zeitmessung. Pro Karte wechselten
sich zunächst drei Starts der Referenz bei 60 FPS mit drei Starts der
optimierten Fassung bei 40 FPS ab. Danach folgte eine eigene Messreihe
mit drei Starts pro Karte bei 30 FPS. In Beaumont-Hamel lag die GPU nahe
an der Zielmarke. Zwei weitere Paare mit 60 und 30 FPS erweitern dort die
Stichprobe auf fünf Läufe pro Stand. Der Benchmark setzte das Bildlimit
bei jedem Start explizit. Für die letzten beiden Paare kam der fertige
Export mit 30 FPS als neuer Voreinstellung zum Einsatz.

Die Tabelle vergleicht die Mediane der alten und neuen Vorgabe
(60 → 30 FPS). Bei bewegter Kamera gab es jeweils einen Durchlauf
pro Ort, Bildrate und Fassung. Die [einzelnen Messwerte](Energie-macOS.csv)
enthalten auch die Bildabstände P95, P99 und P95 bei Simulationsschritten.

Alle Läufe starteten mit 46 Trupps und dem klassischen Gegner.
Nach 55 Bildern Vorlauf folgten acht Spielsekunden mit 32 Schritten
in Beaumont-Hamel an A (582–614) und Pozières an C (569–601).
Die feste Kamera zeigte bis zu 15 beziehungsweise 12 Trupps.

| Ort und Kamera | CPU des Spiels (mW) | GPU gesamt (W) | CPU-Zeit (ms/s) | GPU-Zeit (ms/s) |
| --- | ---: | ---: | ---: | ---: |
| Beaumont-Hamel, fest | 309,5 → 74,1 (-76,1 %) | 9,76 → 6,33 (-35,2 %) | 359,5 → 335,0 (-6,8 %) | 745,7 → 368,6 (-50,6 %) |
| Pozières, fest | 235,5 → 75,5 (-67,9 %) | 9,67 → 4,80 (-50,4 %) | 453,2 → 325,2 (-28,2 %) | 714,5 → 356,8 (-50,1 %) |
| Beaumont-Hamel, Fahrt | 549,2 → 102,2 (-81,4 %) | 14,28 → 6,32 (-55,7 %) | 319,8 → 328,8 (+2,8 %) | 774,3 → 384,7 (-50,3 %) |
| Pozières, Fahrt | 393,4 → 99,8 (-74,6 %) | 10,09 → 6,60 (-34,6 %) | 410,8 → 335,0 (-18,4 %) | 749,7 → 369,8 (-50,7 %) |

In beiden Szenen sank die geschätzte Leistungsaufnahme von CPU und GPU
jeweils um mehr als 30 %. Die CPU-Zeit des Prozesses pro Sekunde sank
bei fester Kamera um 6,8 % und 28,2 %. Bei der Kamerafahrt in Beaumont-Hamel
stieg sie um 2,8 %. Der Energiegewinn lässt sich daher nicht direkt auf
die CPU-Auslastung übertragen.

Im ersten Vergleich mit drei Läufen pro Karte und fester Kamera sank
die Leistungsaufnahme der GPU bei 40 FPS in Beaumont-Hamel um 20,2 %
und in Pozières um 43,3 %. Deshalb sind 30 FPS voreingestellt. Je ein
zusätzlicher Durchlauf der neuen Fassung mit unveränderten 60 FPS
ergab gegenüber den ersten drei Referenzläufen pro Karte 37,9 %
beziehungsweise 33,2 % weniger CPU-Instruktionen pro Sekunde.
Die GPU-Zeit blieb bei 60 FPS nahezu gleich, der Schätzwert für die
Leistungsaufnahme der GPU lag in beiden Einzelläufen höher.
Die GPU-Ersparnis hängt damit wesentlich von der Bildrate ab. Das frühere Ziel aus
[#97](https://github.com/dr-dimitri/redoubt/issues/97), bei 60 FPS beide
Zeiten je Bild um 30 % zu senken, bleibt offen.

## Messverfahren

- Der [Fronttest](Erweiterungen.md#bildzeiten-vergleichen) liest den
  macOS-Zähler `ri_energy_nj` für den Prozess am Anfang und Ende der
  Messung aus. Die Differenz in Millijoule geteilt durch die verstrichene
  Zeit in Sekunden ergibt den Schätzwert in Milliwatt.
- Ein separater Messprozess las am Testgerät den Kanal `GPU Energy`
  der Gruppe `Energy Model` mit IOReport aus. Die Differenz der Zählerstände
  in Nanajoule zwischen den Messpunkten etwa sieben und eine Sekunde vor
  Ausgabe von `FRONTDATEN` ergibt die Energie für rund sechs Sekunden
  innerhalb des Gefechts. Die CSV enthält Zeit, Joule und mittlere Watt.
  Der Kanal umfasst die gesamte GPU einschließlich anderer Anwendungen.
  Der Wert schwankt mit der Systemlast. Die Messung erfasst weder die
  Leistungsaufnahme des gesamten Macs noch die Akkulaufzeit.

## Funktionsprüfung

`./pruefen.sh`, macOS-Universal-Export, Signaturprüfung und Pakettest
bestanden. Die Abnahme umfasste außerdem `--anzeigetest`,
`--bedienung --klein`, `--abnahme --klein`, `--hudtest`, `--feldtest`
und den Leerlauf. Die Bildkontrolle erfasste den Kartennamen im kleinen
Fenster, beide Farben der Truppsymbole, die Gruppenleiste, Kamerafahrt,
Übersicht und Nahansicht. Die Zeitmessungen liefen ohne Bildaufnahmen.

# Geführter Grabenangriff und Rückzug · 18. Dezember 2026

Die [Prüfung mit `--grabenangriff`](../Checks/TrenchSweep.cs) umfasst
beide Spielseiten. Auf einer verzweigten Linie mit nur einem Ausstieg
folgen die Angreifer mit und ohne versteckten Verteidiger bis zum
Sichtkontakt denselben Wegen. Sie überprüfen alle 20 Felder, bekämpfen
den Verteidiger im Seitenast und reagieren auf spätere Verstärkung.
Ein persönlicher Haltebefehl bleibt beim Zugrückzug erhalten.

| Prüfablauf | Ergebnis |
| --- | --- |
| Offizier mit einem Infanterietrupp auf fünf Übungskarten und zwei Varianten mit Grabenherrschaft | Der Trupp durchsucht die gewählte Linie in allen 14 Fällen. |
| MG vor dem Graben, persönlicher Halt für einen der beiden Angreifer | Ein anderer Trupp übernimmt. Der Hauptteil passiert das MG noch während des Kampfes. Der Zug erkennt auch eine zweite Stellung am gesicherten Graben. |
| Führungsausfall mit und ohne Gesamtrückzug | Der Ersatzoffizier übernimmt die unterbrochene Suche. Nach dem Gesamtrückzug bleibt sie beendet. |
| Drei volle Züge gegen die Gegenseite im freien Üben, elf Abbruchzeitpunkte je Seite und Kartenvariante | 154 Gesamtrückzüge bestanden. Nach dem Abbruch bei Schritt 20 folgten 14 zweite Angriffswellen mit erneutem Rückzug. |
| Drei volle Züge gegen zwei Verteidiger an den Grabenenden und ein MG auf Beaumont-Hamel und Pozières | 32 Gesamtrückzüge mit den vier Marschtaktiken bestanden, je zur Hälfte bei MG-Kontakt und nach erfolgreicher Suche. |

Der Test prüft die Reservierungen sofort beim Befehl und die getrennten
Halteplätze in jedem Schritt. Nach der Versorgung kehren die überlebenden
Trupps in die eigenen Gräben oder bei voller Linie in die Bunker zurück.
Die 32 bisherigen Angriffe mit 32 bis 64 einzeln befehligten Trupps
bestanden ebenfalls. Die beiden Vergleichsserien mit `--zugtaktik`
und `--zugtaktik --sprungwechsel` lieferten in allen 2.560 Fällen
dieselben Ergebnisse wie vor der Änderung.

Der [Eingabetest](../Game/ExerciseCheck.cs) prüft Linksklick, **G**,
**Umschalt + G** und den anschließenden Gesamtrückzug per **Umschalt + T**.
Der signierte macOS-Export bestand die Abnahme bei 1024 × 640 im Fenster,
den Pakettest, den Somme-Test und die Übungsspiele. Die Bedienungstests
bestanden bei 3456 × 2168 im randlosen Fenster und im nativen Vollbild
sowie bei 1024 × 640 im Fenster. Mehrere Vollbildwechsel überschritten
zunächst das Zeitlimit. Ein Lauf mit Aufnahmen stürzte beim Beenden
ab. Die Wiederholungen mit und ohne Aufnahmen einschließlich F11 und
die separaten Beendentests aus Hauptmenü und Pause verliefen fehlerfrei.
Die Ursache des einmaligen Absturzes ist offen.

# MG-Nester und Geschütze · 18. Dezember 2026

Die [Vergleichsbilder und historischen Vorbilder](Somme-1916.md#mg-und-artillerie-im-juli-1916)
zeigen die vier Paare in der Spielansicht. Der macOS-Export wurde auf
Beaumont-Hamel und Pozières mit `--benchmark --waffen --macbook --kompakt`
geprüft, für Pozières zusätzlich mit `--pozieres`. Die Prüfung umfasst
beide Seiten, alle drei Detailstufen, Feuer, Pause, Laden, Verlegung
und die Trümmer nach der Zerstörung.

Die Messung verwendet eine feste Szene mit acht feuernden Waffen und
32 Infanterietrupps. Nach 60 Bildern zum Aufwärmen folgen je 180 Messbilder.
KI und Wegfindung laufen in dieser Szene nicht mit. Die Bildraten gelten
für den M2 Pro mit Metal 4, Forward+, FXAA und 2880 × 1800 im Fenster.

| Karte | Zoom | Bilder pro Sekunde im Mittel | Bildzeit im 95. Perzentil |
| --- | ---: | ---: | ---: |
| Beaumont-Hamel | 5 | 79,0 | 12,9 ms |
| Beaumont-Hamel | 10 | 89,4 | 11,6 ms |
| Pozières | 5 | 79,7 | 12,8 ms |
| Pozières | 10 | 89,8 | 11,4 ms |

`./pruefen.sh`, Signaturprüfung, Pakettest, Somme-Test mit Raumklang,
Bedienung, Spiele und Abnahme bestanden. Beim ersten Bedienungstest
überschritt ein F11-Wechsel das Zeitlimit. Beide Wiederholungen mit
Start im Fenster und im Vollbild schlossen alle Wechsel erfolgreich ab.
Die Spielwerte und die Regeln in `Core` blieben unverändert.

# Geordneter Rückzug und gemeinsame Wege · 18. Dezember 2026

[Die Zugprüfungen](../Checks/Retreat.cs) laufen mit `--zuege` für beide
Spielseiten auf den fünf Übungskarten und den beiden Varianten mit
Grabenherrschaft. In 28 Durchläufen starten drei vollständige Züge
aus der Übungsaufstellung oder aus dem Niemandsland. Ab dem Befehl
prüft der Test 360 Spielschritte lang die Ziele aller 39 Fußtrupps.
Infanterie, Scharfschützen und Flammenwerfer erhalten sofort 30 verschiedene
Frontplätze. Nach spätestens 90 Spielsekunden verteidigen sie diese Plätze.
Offiziere, Sanitäter und Pioniere nutzen die übrigen Grabenplätze.
Jeder der 39 Trupps hat ein eigenes Ziel. Auch für die Reserve im Bunker
bleibt je ein eigenes Feld für den Ausstieg frei. Die
[Prüfungen zur Reserve](../Checks/RetreatCover.cs) laufen für beide Seiten.

| Prüfablauf | Ergebnis |
| --- | --- |
| Dieselben Trupps in derselben Reihenfolge mit und ohne Zugführung zurückschicken. | Jeder Trupp besetzt dasselbe Grabenfeld. Ein erneuter Gesamtrückzug lässt die besetzte Linie und die Unterstützung vor Ort. |
| Sechs Trupps an eine Front mit vier Plätzen zurückrufen. Danach einen Frontplatz räumen. | Die ersten vier Ziele liegen vorne, zwei im zweiten Graben. Ein Trupp rückt in die Lücke nach. |
| Sieben weitere Trupps bei voller Linie zurückrufen. Ein Bunker, ein Haus und ein Trichter sind frei. | Drei Trupps belegen den Bunker länger als zehn Sekunden. Das Haus liegt näher am Graben und wird vor dem Trichter vergeben. Die letzten beiden Trupps halten die Stellung im Liegen. |
| Der Trupp mit dem letzten Grabenplatz fällt auf dem Rückweg unter MG-Feuer. | Der Pionier ändert innerhalb einer Spielsekunde sein Marschziel vom Haus zum freien Grabenplatz und besetzt ihn. |
| Den Rückzugsbunker zum Einsturz bringen. In einem weiteren Versuch das Zielhaus während des Anmarschs zerstören. | Der Sanitäter verlässt den Bunker. Der Pionier gibt das Haus als Ziel auf. Beide erreichen jeweils den freien Trichter. |
| Einen Offizier durch eine besetzte Leiter direkt in ein Haus schicken. Danach einen Pionier zurückrufen. | Die Wache bleibt stehen, der Offizier bezieht das Haus und der Pionier nutzt den nächsten Trichter. |
| In der Übung sechs Kampftrupps mehr zurückrufen, als an der Front Platz haben, sofern im zweiten Graben mindestens sechs Felder frei sind. | Die Front ist vollständig besetzt. Sechs Kampftrupps und je nach Platz bis zu neun weitere Fußtrupps stehen im zweiten Graben. |
| Bei voller Front einen Nachzügler durch die einzige besetzte Leiter schicken. | Er erreicht den zweiten Graben. Alle Verteidiger bleiben durchgehend auf ihren ursprünglichen Plätzen. |
| Beide Leitern eines vollen Grabens besetzen und außerhalb einen Verwundeten platzieren. Nach der Versorgung den Sanitäter per Einzelbefehl abziehen. | Der Sanitäter passiert den Posten und kehrt nach der Behandlung auf seinen Platz zurück. Erst nach dem Einzelbefehl rückt ein Pionier nach. |
| Alle vier Taktiken unter MG-Feuer einsetzen. | Die Sicherung feuert beim Absetzen. Bei wechselseitiger Sicherung übernimmt die zweite Gruppe erst nach Ankunft in Schussweite. Kontaktverlust, Einschlagwarnung und Einzelbefehl lösen die Nachhut. |
| Einen Sanitäter mit einem leicht verwundeten Kameraden und einem schwerer verwundeten Trupp außerhalb des Zuges einsetzen. | Der Kamerad kommt zuerst. Ein entfernter Verwundeter bleibt unversorgt, bis ihn ein Zugmitglied sieht. Ballonsicht allein genügt nicht. Der Sanitäter kehrt zum Zug zurück. |
| Mit **Umschalt + T** einen Offizier aus dem Haus und einen Pionier von der Reparatur zurückrufen. Einen zweiten Versuch mit gesperrtem Rückweg durchführen. | Beide brechen ihren Einzelauftrag ab. Bei gesperrtem Weg bleibt der Befehl bestehen und der Zug marschiert nach Öffnen des Durchgangs weiter. |

Der [Eingabetest im macOS-Export](../Game/ExerciseCheck.cs) prüft
**Umschalt + T** mit ausgewähltem Offizier und ohne Auswahl. In beiden
Fällen erhalten alle drei Züge den Befehl und die Auswahl bleibt erhalten.
Er prüft die Belegung beim Befehl und nach 90 Spielsekunden. In
Beaumont-Hamel stehen auf der blauen Seite 32 Trupps vorne und sieben
im hinteren Graben. In Pozières stehen 32 Trupps im Graben, sieben weitere
sind in Bunkern geschützt.

Die [Marschprüfung](../Checks/Traffic.cs) mit `--marsch` lässt einen
Offizier und einen Pionier gleichzeitig den Posten eines Verteidigers
kreuzen. Bei Halt und Zielwechsel gehen beide bis zu ihrem jeweils
reservierten Ausgang weiter. Ein zweiter Test führt einen Sanitäter
an zwei Posten vorbei. Sein Ausgang bleibt für Bauten gesperrt.
Ohne freien Ausgang wartet der Trupp vor dem besetzten Feld.

Der Wechseltest umfasste 96 Durchläufe mit 17.541 Eingaben und 87.640
Spielschritten. Die macOS-Abnahme lief auf dem M2 Pro bei 3456 × 2168
Pixeln, die Bedienprüfung bei 1024 × 640 Pixeln. Im Fronttest mit Zügen
starteten jeweils 46 Trupps. Bei Zoom 10 und 2880 × 1800 Pixeln ergaben
480 Messbilder pro Karte ohne VSync folgende Werte.

| Karte | Bilder/s | Bildzeit im Median | 95. Perzentil |
| --- | ---: | ---: | ---: |
| Beaumont-Hamel | 108,0 | 9,02 ms | 10,12 ms |
| Pozières | 106,0 | 9,13 ms | 10,16 ms |

Mit der erweiterten Platzwahl erreichte derselbe Fronttest in
Beaumont-Hamel 106,2 Bilder/s (Median 9,14 ms, 95. Perzentil 10,56 ms)
und in Pozières 103,3 Bilder/s (Median 9,38 ms, 95. Perzentil 10,87 ms).
Die macOS-Abnahme bestand bei 3456 × 2168 und 1024 × 640 Pixeln.
Beim ersten Test im kleinen Fenster fehlte der Hinweis zur Munition.
Bei der vollständigen Wiederholung erschien er wie erwartet. Auch die
separate Bedienprüfung bestand.

# Zugvorlagen und Führungswechsel · 18. Dezember 2026

## Nachprüfung nach Verlusten und bei laufender Ausbildung

| Prüfablauf | Erwartetes Ergebnis |
| --- | --- |
| Nach dem Verlust von zwei Infanterietrupps einen Infanterietrupp und einen Sanitäter bestellen. Danach stornieren oder die Kaserne abreißen. | Der Ersatzplatz für die Infanterie bleibt erhalten. Nur der zusätzliche Sanitäterplatz entfällt. |
| Eine Offiziersserie ohne Änderung bestätigen. | Anzahl, Gruppierung und Fertigstellungstermin bleiben gleich. |
| Einen Offizier am einzigen Kasernenausgang anhalten und mit **J** freigeben. | Er macht nach der Freigabe Platz. Alle drei bestellten Trupps rücken aus. |
| Bei einem bestehenden Zug in einer neuen Vorlage Infanterie und Scharfschützen hinzufügen und wieder abziehen. | Der Entwurf ist leer. Die Zugmitglieder und die laufenden Aufträge sind unverändert. |
| Den vorgeschlagenen Offizier anhalten, den Dialog öffnen, schließen und nach Freigabe erneut öffnen. | Der Vorschlag verschwindet und kehrt ohne weiteren Spielschritt zurück. Nach Bestätigung entfällt er bei anderen Zügen. |
| Einen freien Offizier neben den Überlebenden unter Beschuss einsetzen. | Die Übergabe vor Ort gelingt. Ein vollständig abgeschnittener Offizier wird weiterhin ausgeschlossen. |
| Einen Verteidiger aus automatischer Hausdeckung einem anderen Zug anschließen und diesen verlegen. | Der Trupp verlässt das Haus und folgt dem neuen Offizier. |
| Nach Verlusten das letzte Mitglied eines führungslosen Zugs herauslösen. | Die Zugnummer wird frei. Bereits bezahlter Ersatz bleibt mit bisherigem Fertigstellungstermin in der Kaserne. |

## Bedienung und Leistung

Im macOS-Export prüft `--abnahme` die [Zugplanung](screenshots/spiel/zugvorlage.png)
auf beiden Spielseiten in Beaumont-Hamel und Pozières bei
1024 × 640 und 2880 × 1800 Pixeln.
Im geöffneten Planer steht die Spielzeit still. Der Test beginnt mit
einer leeren Aufstellung, fügt Spezialisten hinzu, füllt mit Infanterie
auf und speichert die Vorlage. Er ändert den Auftrag in der Warteschlange
und storniert ihn per Rechtsklick. Die Einstellung unter **F2** beginnt
bei **Anschluss vorschlagen** und lässt sich durch alle drei Modi schalten.

| Prüfablauf | Ergebnis |
| --- | --- |
| Den laufenden Offiziersauftrag auf **Ohne Vorlage** mit **Freie Infanterie übernehmen** setzen. | Der Fertigstellungstermin bleibt gleich. Fünf Infanterietrupps schließen sich an. Die Kaserne bestellt keine weiteren Trupps. |
| Über **+** beim vierten Zug den [Schützenzug auffüllen](screenshots/spiel/zug-auffuellen.png). | Die Kaserne bestellt drei Infanterietrupps, zwei Scharfschützen, einen Pionier und einen Sanitäter. |
| In Serre mit einem freien Offizier in Sichtweite marschieren und den [Vorschlag](screenshots/spiel/fuehrungswechsel.png) bestätigen. | Nach seiner Ankunft führt der Offizier den Positionsauftrag fort. Der persönliche Halt eines Trupps bleibt bestehen. |

`--zuege` prüft zusätzlich blockierte Wege, ausstehenden Ersatz,
reservierte Plätze, konkurrierende Züge und den gemeinsamen Anschluss
an einen anderen Zug. In `--spiele` nutzt die alliierte Seite den
Vorschlag, die deutsche Seite weist den freien Offizier manuell zu.
Beim Infanteriemassenangriff mit 39 sichtbaren Trupps auf dem M2 Pro
lag die Bildzeit bei 1024 × 640 Pixeln und Zoom 10 oder 29 auf beiden
Seiten im Median zwischen 16,63 und 16,69 ms. Das 95. Perzentil lag
zwischen 17,52 und 17,98 ms bei einer Begrenzung auf 60 Bilder pro Sekunde.

Mit geschlossenem Planer ergaben die beiden Fronttests im Vollbild
bei 3456 × 2168 Pixeln und anfänglich 46 Trupps jeweils 32 Aufrufe
für die Seitenleiste in 480 Bildern. Die Ebenen für Baukarten und
Dialoge blieben in beiden Läufen bei null Aufrufen.

# Baumenü neben dem Gebäude · 18. Dezember 2026

Im macOS-Export prüft `--abnahme` die Baukarten am
[HQ](screenshots/spiel/produktion.png), die sechs Truppentypen der
[Kaserne](screenshots/spiel/kaserne.png), die Geschütze der
[Waffenfabrik](screenshots/spiel/waffenfabrik.png) und den Flugplatz.
Bei zwei laufenden Aufträgen und geöffnetem HQ-Menü zeichneten sich
Seitenleiste und Baumenü in 80 Bildern jeweils fünfmal neu. In dieser
Zeit vergingen fünf Spielschritte. Die Abnahme lief bei 1024 × 640
und 2880 × 1800 Pixeln auf beiden Seiten in Beaumont-Hamel und Pozières.

Mit geschlossenem Menü zeichnete Godot in den beiden Fronttests
(`--benchmark --front --vergleich --hudtest`) keine Baukarten.
Bei Zoom 10 und anfangs 46 Trupps entfielen auf 480 Bilder jeweils
32 Neuzeichnungen der Seitenleiste. Die mittlere Bildzeit (Median)
lag auf dem M2 Pro bei 3456 × 2168 Pixeln in Beaumont-Hamel bei
16,67 ms und in Pozières bei 16,66 ms.

| Prüfablauf | Erwartetes Ergebnis |
| --- | --- |
| HQ auswählen, Seitenleiste einklappen und wieder öffnen. | Das Menü bleibt im Spielfeld. Der Pfeil zum Einblenden der Leiste ist frei. |
| Auf die Baukarte der Kaserne doppelklicken. | Das Menü gibt die Karte frei. Erst ein weiterer Klick legt den Bauplatz fest. |
| Über dem Fabrikmenü das Mausrad drehen, rechts auf **+5** klicken und unten auf die frühere Baufläche klicken. | Zoom, Auswahl und Warteschlange bleiben unverändert. |
| Schwere Artillerie ohne ausreichenden Nachschub bestellen, das Menü oben mit **×** schließen und den Auftrag unten per Rechtsklick stornieren. | Die Fabrik bleibt ausgewählt. Der Auftrag verschwindet aus der Warteschlange. |
| In der Kaserne 22 Trupps bestellen, rechts auf den Pionierauftrag klicken und beim Scharfschützenauftrag auf **×** klicken. | Zunächst bleiben 21, dann 16 Trupps in der Warteschlange. Der Löschhinweis bleibt sichtbar. |

# Seitenleiste und Randscrollen · 18. Dezember 2026

Im macOS-Export prüft `--abnahme` in Beaumont-Hamel und Pozières für
beide Seiten die Auswahl von HQ, Kaserne und Waffenfabrik. Der Test
platziert Gebäude, bestellt Trupps und Geschütze und prüft Bauzeit,
fehlenden Nachschub, Pause, den Wechsel zur nächsten Einheit, Abbruch
und Neubau. Mit zehn Zügen und mehreren Kasernen erreicht das Mausrad
auch die letzte Kaserne, ohne die Karte zu zoomen.

Die folgenden Prüfungen decken schnelle Eingaben und einen
Führungswechsel unter Verlusten ab.

| Prüfablauf | Erwartetes Ergebnis |
| --- | --- |
| In der Zeile **Waffenfabrik** zweimal schnell auf **+ Bauen** klicken, dann den Bauplatz wählen. | Die Vorschau bleibt nach dem zweiten Klick aktiv. Genau eine Waffenfabrik entsteht. |
| Abwechselnd Infanterie und Scharfschützen bestellen, danach abwechselnd leichte und Feldartillerie. Sobald beide Warteschlangen mehrere Seiten füllen, die Kaserne auf der Karte anklicken und den ersten sichtbaren Auftrag per Rechtsklick stornieren. | Der erste Infanterietrupp entfällt. Der Scharfschütze rückt nach. Die Fabrik behält alle Aufträge. |
| Bei gewählter Kaserne **Ctrl + 1**, **⌘ + O**, **⌥ + P** und **⌘ + Rückschritt** an die Spielansicht senden. | Warteschlange, Nachschub, Gebäude und Auswahl bleiben erhalten. |
| Während einer Minikartenfahrt den Zeiger zum oberen Fensterrand bewegen. Im zweiten Durchlauf den Rand vor dem Ende der Fahrt wieder verlassen. | Nur im ersten Durchlauf schwenkt die Kamera nach der Fahrt weiter. |
| In `--zuege` auf beiden Seiten den letzten Trupp verlieren, während sein Ersatzoffizier unterwegs ist. | Der Offizier übernimmt den Verteidigungsauftrag und kann den freien Platz wieder besetzen lassen. |

Bei [zwei laufenden Aufträgen](screenshots/spiel/produktion.png) und
ausgewähltem HQ zeichnete Godot die Seitenleiste in 80 Bildern fünfmal
neu, einmal pro simuliertem Spielschritt. Die Anzeige verwendet die
vorhandenen Fertigstellungszeiten. Sie fordert keine zusätzlichen Bilder an.

Der Kameratest bewegt den Zeiger sechs logische Pixel vor jeden
Fensterrand. Bei Zoom 10 legte die Kamera rechts in 15 Schritten zu
je 1/60 s **112,7 Pixel** zurück. Mit der bisherigen Geschwindigkeit
ergibt dieselbe Beschleunigungskurve am äußeren Rand 86,7 Pixel. Auch
in der Ecke bleibt der Betrag der Geschwindigkeit begrenzt. Über der
Minikarte, im Inneren der Leiste und außerhalb des Fensters hält die
Kamera an.

Der Fronttest mit `--benchmark --front --vergleich --hudtest` lief auf
dem M2 Pro mit Metal bei 3456 × 2168 Pixeln, Zoom 10 und 46 Trupps.
Pro Lauf waren es 480 Bilder mit 32 Spielschritten und 32 Neuzeichnungen
der Seitenleiste. Die letzte Spalte zählt die dabei in C# für die
Seitenleiste reservierten Bytes.

| Karte und Stand | Läufe | Bildzeit im Median | CPU pro Bild | GPU pro Bild | Bytes pro Lauf |
| --- | ---: | ---: | ---: | ---: | ---: |
| Beaumont-Hamel vor der Änderung | 1 | 16,66 ms | 6,20 ms | 12,23 ms | 276 688 |
| Beaumont-Hamel mit Gebäudezeilen | 3 | 16,66 ms | 6,33–7,62 ms | 12,13–12,23 ms | 15 872 |
| Pozières mit Gebäudezeilen | 1 | 16,67 ms | 7,64 ms | 12,25 ms | 15 872 |

Die Bildzeiten schwankten. In Beaumont-Hamel lag das 95. Perzentil zuvor
bei 17,26 ms, danach zwischen 17,39 und 19,24 ms. CPU und GPU erfassen
das gesamte Gefecht. Der Anteil des Balkens lässt sich daraus nicht
einzeln bestimmen.

# Befehlsleiste im macOS-Export · 17. Dezember 2026

Die [Befehlsleiste](Spielhandbuch.md#befehlsleiste) nutzt 16 logische
Pixel der bisherigen Bau- und Ausbildungskarten für die Überschriften.
Der untere Rand bleibt insgesamt 130 Pixel hoch. Minikarte und
Einheitenliste behalten ihren Platz. Bei ausgewählter Kaserne,
Waffenfabrik oder ausgewähltem Flugplatz bleibt die Warteschlange
in voller Höhe erhalten.

Die Abnahme kombiniert die sechs Bodentruppentypen des ersten Übungszugs
in Beaumont-Hamel und drei schwere Geschütze als siebte Gruppe. Für alle
127 nicht leeren Auswahlen prüft sie die Zuordnung der Befehle, die Breite
der Überschriften und Schaltflächen sowie die Abstände zur Minikarte und
zu den benachbarten Schaltflächen. Die folgenden Klicktests ergänzen diese Prüfung.

| Auswahl | Prüfschritt |
| --- | --- |
| Infanterie | **Mehr** öffnen, mit F11 das Fenster wechseln, Patrouille und Zielbuchstaben prüfen. |
| [Ganzer Zug](screenshots/spiel/spezialfaehigkeiten.png) | Fünf Zugaufträge rechts prüfen. Unter **Weitere** einen Hinterhalt starten und die Vorschau abbrechen. |
| Führender Offizier | Ein Mitglied mit **Stellung** binden. Zwölf von dreizehn Mitgliedern können folgen. Unter **Zug** Ziel B anklicken. Nach **Halt** an der bisherigen Stelle auf **Freigeben** klicken und die Fortsetzung prüfen. |
| [Geschütze und Fußtrupps](screenshots/spiel/befehlsleiste.png) | Alle vier Feuerbefehle bleiben erreichbar. **Stellung** lässt das Artilleriefeuer weiterlaufen. **Freigeben** und **Feuer einstellen** bleiben am selben Platz. Der Feuerstopp lässt die Stellung der Fußtrupps bestehen. |
| Zug mit Geschützen | **Position** bleibt rechts sichtbar. Das Menü **Zug** enthält die weiteren Zugaufträge und passt ins Spielfeld. |

`./pruefen.sh`, Pakettest, Abnahme im kleinen Fenster und 22 Übungsläufe
bestanden. Die Bedienungsprüfung im randlosen Fenster maß im normalen
Gefecht 1232 × 688 logische Pixel Spielfeld bei 1024 × 640 Bildpunkten
und 1488 × 851 bei 3456 × 2168. Das Übungsheft belegt oben zusätzlich
56 logische Pixel. Bei der Messung in Serre waren bei 1024 × 640 auf
beiden Seiten und bei Zoom 29 und 10 alle 39 Trupps sichtbar. Auf dem
Apple M2 Pro lag der Median der Bildzeiten zwischen 8,16 und 8,47 ms,
das 95. Perzentil zwischen 9,24 und 9,34 ms.

Die Abnahme bestand auch im nativen Vollbild mit 3456 × 2168 Pixeln.
Bei mehreren Starts meldete macOS zunächst Vollbild in Fenstergröße.
Die Abnahme lief mit `--fullscreen --resolution 3456x2168`. Beide
Bedienungstests bestanden anschließend ohne vorgegebene Auflösung.
F11 wechselte mit offenem Menü von 1024 × 640 ins Vollbild und zurück
sowie vom Vollbild zu 1280 × 800 und zurück. Nach dem Wechsel stimmten
Hinweis, angeklickter Buchstabe und Zielauftrag überein.

# Befehlsvorrang und Marschtaktiken

Am 17. Dezember 2026 wurden die [Taktiken der Trupps und Offiziere](Taktik.md)
mit dem Stand `fb76efb` verglichen. In Serre liefern **Feindkontakt** und
**Sprungwechsel** je 40 Aufstellungen auf zwei Seiten mit vier F2-Stufen.
Das ergibt je 320 Versuche pro Taktik und Übung. Die Verluste zählen alle
Versuche einschließlich Fehlschlägen und Verlusten des Offiziers.

| Marschtaktik | Feindkontakt erfüllt | Verluste | Sprungwechsel erfüllt | Verluste |
| --- | ---: | ---: | ---: | ---: |
| Geschlossen | 284/320 | 72 | 192/320 | 132 |
| Flexibel | 320/320 | 8 | 320/320 | 9 |
| Auftragsorientiert | 320/320 | 8 | 320/320 | 6 |
| Überschlagend | 320/320 | 45 | 288/320 | 77 |

**Flexibel und Auftragsorientiert bleiben getrennt.** Bei gleicher Seite,
Aufstellung, F2-Stufe und gleichem Startwert unterscheiden sich die
Messwerte in 33 der 320 Paare bei Feindkontakt und 52 der 320 Paare
beim Sprungwechsel. In 77 dieser insgesamt 85 Fälle weicht die Dauer ab.
Beim Sprungwechsel verlor der auftragsorientierte Zug dreimal einen
Trupp weniger. Die beiden Übungen bilden nur einen Teil der Spielsituationen ab.

**Deckung während eines Sprungs bleibt möglich.** Eine Variante, die
den Deckungswechsel der vorrückenden Gruppe bei direktem Beschuss
unterband, verlängerte 15 Märsche. In sechs davon blieben je 45 Lebenspunkte
weniger übrig. Eine zweite Variante mit eingeschränkter Deckungssuche und
festen Sprungplätzen verlängerte ebenfalls 15 Märsche. Drei Züge behielten
je 27 Lebenspunkte mehr, sechs verloren je 88 zusätzliche Lebenspunkte.
Beide Varianten wurden verworfen. Ein Trupp kann weiter Deckung suchen
und dabei den Sprung unterbrechen. Der Zug behält sein Marschziel.

Die beiden CSV-Dateien aus den folgenden Läufen stimmen für alle 2.560
Versuche jeweils bytegenau mit der Ausgangsversion überein. Die gezielt
geänderten Fälle wie Rückzug während einer Reparatur oder Hausdeckung
prüft [OrderPriority.cs](../Checks/OrderPriority.cs) für beide Seiten.

**Doppelte Einträge.** Bei Auswahl des Offiziers oder des ganzen Zugs
steht **Verteidigen** direkt in der Leiste. Der zweite Eintrag **Gebiet
verteidigen** im Zugmenü entfällt dort. Bei einem Untergebenen bleibt er über das Menü
zugänglich. Ein Teilangriff erscheint nur, wenn mindestens zwei Gruppen
der Auswahl angreifen können. Die Zielbuchstaben für **Einnehmen**
stehen bei Einzelbefehlen unter **Mehr** und bei Zugaufträgen unter **Zug**.
**Halt** und **Stellung** bleiben getrennt. Nur bei Stellung versorgt ein
Sanitäter am Platz weiter.

**Weitere Prüfungen.** `--wechsel 12` prüfte 17.411 Eingaben in 96 Läufen.
Die Protokolle von `--eingriffe 10` sind für alle 960 Partien unverändert.
Von 13.863 Aufträgen wurden 13.834 angenommen. In 29 Fällen fehlte ein
freier Platz an der Zone. Pakettest, Abnahme, Bedienung und 22 Übungsläufe
bestanden im macOS-Export. In Serre waren bei 1024 × 640 auf beiden Seiten
in Zoom 29 und 10 jeweils alle 39 Trupps sichtbar. Der Median der
Bildzeit lag auf dem M2 Pro zwischen 8,28 und 8,31 ms.

```sh
dotnet run -c Release --project Checks -- --zuege
dotnet run -c Release --no-build --project Checks -- --zugtaktik > build/marsch.csv
dotnet run -c Release --no-build --project Checks -- --zugtaktik --sprungwechsel > build/spruenge.csv
```

# Übung und Balance beim Sprungwechsel · 17. Dezember 2026

Für die neue [Übung in Serre](Spielhandbuch.md#sprungwechsel-in-serre)
wurden dieselben 40 Aufstellungen mit der Zugführung aus Schritt 2
und nach dem Abgleich gespielt. Jede Taktik erhielt bei Spielbeginn
einen Marschbefehl zu Punkt 1. Beide Seiten und alle vier F2-Stufen
ergeben je 320 Versuche. Verluste schließen den Offizier und alle
Fehlversuche ein. Sprünge und Wechsel beziehen sich auf den neuen Stand.

| Vorgabe | Erfüllt vorher | Erfüllt jetzt | Verluste vorher | Verluste jetzt | Sprünge abgeschlossen / begonnen | Wechsel |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Geschlossen | 192/320 | 192/320 | 132 | 132 | 0/0 | 0 |
| Flexibel | 316/320 | 320/320 | 43 | 9 | 493/651 | 442 |
| Auftragsorientiert | 316/320 | 320/320 | 44 | 6 | 484/603 | 411 |
| Überschlagend | 288/320 | 288/320 | 77 | 77 | 1.841/2.119 | 1.547 |

Die vier früheren Fehlschläge je automatischer Vorgabe betrafen Gold
bei spätem Kontakt mit Startwert 10034. Beim schrägen Anmarsch wartet
der Offizier jetzt vor einer unmittelbaren Bedrohung. Ein weiterer
Trupp unterstützt die Eskorte aus der Formation. Sind alle Posten
am Weg bereits für die eigenen Trupps erreichbar, kostet ein weiterer
Sprung [zehn Punkte mehr](Erweiterungen.md#entscheidung-bei-feindkontakt).
Die Zahl der begonnenen Sprünge sank bei beiden automatischen Vorgaben,
die Zahl der Ablösungen blieb gleich.

Für die **Dauer** zählen je automatischer Vorgabe die 316 Aufträge,
die vor und nach dem Abgleich gelangen. Der Mittelwert sank bei Flexibel von 24,85 auf
24,23 Sekunden und bei Auftragsorientiert von 24,01 auf 23,31 Sekunden.
Die mittlere verbleibende Kampfkraft änderte sich von 91,93 auf 91,90 %
bzw. von 92,31 auf 92,45 %. Weniger Ausfälle können also mit mehr
Verwundungen bei den übrigen Trupps einhergehen.

| Lage | Märsche mit automatischem Sprung je Vorgabe | Davon mit Ablösung | Verluste flexibel | Verluste auftragsorientiert |
| --- | ---: | ---: | ---: | ---: |
| Frühe Sicht | 64/64 | 64 | 3 | 3 |
| Doppelposten | 64/64 | 64 | 3 | 0 |
| Freier Weg | 0/64 | 0 | 0 | 0 |
| MG am Wegrand | 0/64 | 0 | 0 | 0 |
| Später Kontakt | 64/64 | 0 | 3 | 3 |

Im [geführten Versuch](screenshots/spiel/sprungvergleich.png) mit Blau
und F2-Stufe 3 lösten sich die Gruppen viermal ab. Nach 37,25 Sekunden
standen alle acht Trupps im Zielradius. Über **Ohne Ballon** erreichte
der Offizier dieselbe Position nach einem Umweg und einem Sprung in
23 Sekunden mit sieben Trupps im Radius. Beide Versuche blieben
verlustfrei. Die Aufstellungen teilen Marschbahn und Posten, haben
aber eigene Startwerte. Ein früher Sichtkontakt kann den Marsch
verlängern. Die Ergebnisse gelten für die festen Übungsgegner.

Beim bisherigen **Feindkontakt auf dem Marsch** lösten beide
automatischen Vorgaben wieder alle 320 Aufträge. Die Verluste sanken
von 18 bzw. 21 auf je acht. Alle acht entfielen auf die MG-Stellung.
Sämtliche 280 bzw. 284 abgestellten Trupps kehrten zurück. Bei beiden
Übungen stimmten die bisherigen Messfelder für Geschlossen und
Überschlagend vor und nach dem Abgleich zeilenweise überein.

Die [Vergleichsserien](Erweiterungen.md#übungen-mit-mehreren-schritten)
ergaben je 1.280 Ergebnisse. Das Entscheidungsprotokoll enthält 7.533
Einträge beim Sprungwechsel und 5.281 beim Feindkontakt. Beide CSV-Dateien und
beide JSONL-Dateien waren bei Wiederholung bytegleich. In den
480 Partien von `--liga 10` und `--spiegel 40` änderten sich gegenüber
Schritt 2 insgesamt 149 Verläufe und zehn Sieger. Bei `--autonomie 20`
wechselte in einer von 240 Partien der Sieger. Bei `--eingriffe 10`
gewann in allen 960 Partien dieselbe Seite wie vorher. Alle vier
Wiederholungen waren bytegleich.

Die vollständige Kernprüfung, 96 Befehlswechseltests, 32 Grabenangriffe,
Zielwahl, Zugführung und Somme bestanden. Der signierte macOS-Export
bestand Pakettest, Übungsheft mit beiden Ballonvarianten auf beiden
Seiten, Bedienung, Gefechtsabnahme und Kampagne. Bei 2880 × 1800,
Zoom 10 und 46 Trupps mit Zugführung lag das 95. Perzentil der
Bildzeiten unter Metal bei 11,25 ms in Beaumont-Hamel und 10,51 ms
in Pozières. Davon waren bis zu sieben bzw. sechs Trupps sichtbar.
In Serre mit allen 39 Trupps im Bild bei 1024 × 640 und Zoom 10
waren es 11,17 ms auf Blau und 11,59 ms auf Gold.

# Dynamische Lagebeurteilung · 17. Dezember 2026

Im [Zugvergleich in Serre](Spielhandbuch.md#zugvergleich-in-serre)
erhielt jeder Zug genau einen Auftrag zu Punkt 1. Mit **Flexibel** und
**Auftragsorientiert** erreichten jetzt jeweils alle 320 Züge das Ziel.
Die 40 früheren Fehlschläge je Vorgabe betrafen ein verteidigtes Ziel.
Die Ergebnisse für **Geschlossen** und **Überschlagend** blieben
zeilenweise gleich.

| Vorgabe | Erfüllt vorher | Erfüllt jetzt | Verluste vorher | Verluste jetzt | Sprünge jetzt |
| --- | ---: | ---: | ---: | ---: | ---: |
| Geschlossen | 284/320 | 284/320 | 72 | 72 | 0 |
| Flexibel | 280/320 | 320/320 | 52 | 18 | 97 |
| Auftragsorientiert | 280/320 | 320/320 | 52 | 21 | 77 |
| Überschlagend | 320/320 | 320/320 | 45 | 45 | 2.853 |

Die Verluste enthalten den Offizier und zählen auch bei Fehlschlägen.
Bei beiden automatischen Vorgaben schlossen alle 280 abgestellten
Trupps wieder auf. Am verteidigten Ziel wählte der Offizier in 76 von
80 flexiblen und 70 von 80 auftragsorientierten Märschen mindestens
einen Sprung. In dieser kurzen Annäherung kam es bei beiden Vorgaben
zu keinem Rollenwechsel. Weitere Sprünge begannen nach einer Pause.

Für den **Zeitvergleich** zählen pro Vorgabe nur die 280 Aufträge,
die vor und nach der Änderung gelangen. Die mittlere Dauer stieg
von 21,07 auf 21,13 Sekunden bei flexibler und auf 21,28 Sekunden
bei auftragsorientierter Führung. In den 40 schon zuvor gelösten
Märschen zum verteidigten Ziel gab es zuvor keine Verluste, jetzt
fünf bzw. sechs. Die höhere Erfolgsquote gilt für diese Übungsserie.

Bei Startwert 10003, Blau und F2-Stufe 3 befahl der Offizier in
Schritt 10 eine Sicherung und in Schritt 39 einen Umweg. In Schritt
52 [wartete er auf die Sicherung](screenshots/spiel/sammeln.png).
In Schritt 62 begann der Sprung. Alle acht Trupps erreichten mit
dem Offizier nach 30,25 Sekunden das Ziel. Der [Test im Export](../Game/ExerciseBookCheck.cs)
prüft den Ablauf für beide Seiten. Die [Marschtests](../Checks/MarchReview.cs)
prüfen außerdem eine nur am Umweg gefährliche Stellung, die Ablösung
mit neuer Bedrohung, Sichtverlust, Einschlagwarnung und Wartefristen.

Zwei Läufe von `--zugtaktik` und `--zugtaktik --entscheidungen`
ergaben je 1.280 Ergebnisse und 5.285 Protokolleinträge. Die Dateien
beider Durchläufe waren bytegleich.
In 480 Partien von `--liga 10` und `--spiegel 40` änderten sich gegenüber
dem vorherigen Stand 85 Verläufe und zwei Sieger. Bei `--autonomie 20`
wechselte in einer von 240 Partien der Sieger. Bei `--eingriffe 10`
gewann in allen 960 Partien dieselbe Seite wie vorher.
Die Wiederholung aller vier Serien war bytegleich.

Die vollständige Kernprüfung, 96 Befehlswechseltests, 32 Grabenangriffe,
Zielwahl, Zugführung und Somme bestanden. Der signierte macOS-Export
bestand Pakettest, Übungsheft, Bedienung, Gefechtsabnahme und Kampagne.
Bei 2880 × 1800, Zoom 10 und 46 Trupps mit Zugführung lag das 95.
Perzentil der Bildzeiten unter Metal bei 10,21 ms in Beaumont-Hamel
und 10,11 ms in Pozières.

# Automatische Wahl des überschlagenden Vorgehens · 17. Dezember 2026

Im [geführten Marsch in Serre](Spielhandbuch.md#überschlagendes-vorgehen)
erhält derselbe Zug mit **Flexibel** zwei verschiedene Aufträge aus
derselben Startlage. Beim direkten Marsch zu Punkt 1 stellt der
Offizier eine Sicherung ab. Liegt das befohlene Zwischenziel drei
Felder hinter dem Infanterieposten in Marschrichtung, wählt er auf
beiden Seiten **Überschlagend · Verteidigtes Ziel**. Die
[Aufnahme aus dem Export](screenshots/spiel/automatischer-sprung.png)
zeigt die unveränderte Vorgabe, die beiden Gruppen und den Aufwand.

Die [Marschtests](../Checks/Bounding.cs) prüfen beide automatischen
Vorgaben bis zur Ablösung und Ankunft. Sie prüfen außerdem Patrouille,
Einnahme, eine nicht sichtbare Stellung, fehlende Plätze, Einzelhalt
und den Wechsel zu **Geschlossen**. Der [Kostenvergleich](../Checks/MarchDecision.cs)
prüft Deckung, Verluste, Zeitdruck und Gleichstand.

Die beiden Durchläufe von `--zugtaktik` und die Entscheidungsprotokolle
waren mit dem Stand vor dieser Änderung bytegleich. In den 640 Märschen
mit **Flexibel** und **Auftragsorientiert** zum festen Punkt 1 begann
kein automatischer Sprung. Die [1.280 Ergebnisse der bisherigen Serie](#überschlagendes-vorgehen--17-dezember-2026)
belegen damit keine Verbesserung der Erfolgsquote. Laufende Umwege und
zurückkehrende Sicherungen behalten in diesem Schritt Vorrang.

In den 480 simulierten Partien von `--liga 10` und `--spiegel 40`
begann der Offizier zweimal selbstständig einen Sprung. In beiden
Fällen ging es um die Einnahme eines verteidigten Ziels. In Pozières
mit Startwert 1923 entschied sich der blaue Zug in Schritt 570 dafür,
in Beaumont-Hamel mit Startwert 1955 in Schritt 549. Dauer und
Punktedifferenz dieser beiden Partien änderten sich. Alle Sieger
blieben gleich. Eine Wiederholung lieferte dieselben Ergebnisse.

Die vollständige Kernprüfung, 96 Befehlswechseltests und 32
Grabenangriffe bestanden. Der signierte macOS-Export bestand
Pakettest, Übungsheft mit beiden Seiten, Bedienung, Gefechtsabnahme
und Kampagne. Bei 2880 × 1800, Zoom 10 und 46 Trupps mit Zugführung
lag das 95. Perzentil der Bildzeiten unter Metal bei 10,79 ms in
Beaumont-Hamel und 11,21 ms in Pozières.

# Überschlagendes Vorgehen · 17. Dezember 2026

Die [Serie in Serre](../Checks/Exercises.cs) prüft 40 Aufstellungen,
zwei Spielseiten und vier F2-Stufen. Jeder Zug erhielt nur den ersten
Positionsauftrag. **Überschlagend erreichte der Zug in allen 320 Fällen
das Ziel.** Am verteidigten Ziel kamen damit 80 von 80 Zügen an, bei
geschlossener Führung 44 und bei flexibler 40. An der MG-Stellung
verlor der überschlagend geführte Zug über 80 Läufe dagegen 32 Trupps,
der geschlossene 24 und der flexible 12.

| Lage bei überschlagendem Vorgehen | Erfüllt | Mittlere Dauer | Verluste gesamt | Wechsel im Mittel |
| --- | ---: | ---: | ---: | ---: |
| Flankenposten | 80/80 | 44,98 s | 0 | 7,74 |
| Pionier am Weg | 80/80 | 50,70 s | 0 | 7,33 |
| MG-Stellung | 80/80 | 41,08 s | 32 | 5,10 |
| Verteidigtes Ziel | 80/80 | 51,20 s | 13 | 6,85 |
| **Gesamt** | **320/320** | **46,99 s** | **45** | **6,75** |

Für den direkten Zeitvergleich zählen nur die 244 Fälle, in denen
alle vier Taktiken den Auftrag erfüllten. Überschlagend standen im
Mittel über sieben der acht Trupps am Ziel. Der Marsch dauerte mehr
als doppelt so lange wie bei den anderen Taktiken.

| Zugführung | Mittlere Dauer | Verluste gesamt | Mittlere Kampfkraft | Trupps am Ziel im Mittel |
| --- | ---: | ---: | ---: | ---: |
| Geschlossen | 18,80 s | 24 | 89,79 % | 6,31 |
| Flexibel | 19,92 s | 12 | 91,86 % | 6,54 |
| Auftragsorientiert | 19,92 s | 12 | 91,86 % | 6,54 |
| Überschlagend | 45,60 s | 32 | 89,65 % | 7,60 |

Zwei Läufe mit `--zugtaktik` ergaben bytegleiche CSV-Dateien mit je
1.280 Ergebnissen. Alle bisherigen Messwerte der 960 früheren Fälle
blieben gleich. Die beiden neuen Spalten zählen 2.853 begonnene
Sprünge und 2.161 tatsächliche Rollenwechsel. Beide Protokolle mit
`--zugtaktik --entscheidungen` entsprechen den bisherigen 3.520 Einträgen.
Beim überschlagenden Vorgehen gibt es keine Abwägung zwischen Umweg
und Binden.

Die [Marschtests](../Checks/Bounding.cs) prüfen beide Seiten mit drei
bis zwölf Trupps, das Feuer der stehenden Gruppe, den Wechsel nach
Ankunft, Einzelhalt, Herauslösen, Engstellen und Führungsverlust.
Die [Übung im Export](../Game/ExerciseBookCheck.cs) prüft auf beiden
Seiten die [Gruppenanzeige](screenshots/spiel/ueberschlagend.png) und
die Ergebniswerte nach einem Neustart.

Der signierte macOS-Build bestand Pakettest, Übungsheft, Bedienung,
Gefechtsabnahme und Kampagne. Alle 96 Befehlswechseltests und 32
Grabenangriffe bestanden. Unter Metal bei 2880 × 1800, Zoom 10 und
46 Trupps zu Beginn mit Zugführung lag das 95. Perzentil der
Bildzeiten in Beaumont-Hamel bei 11,99 ms und in Pozières bei 11,76 ms.

# Zugvergleich in Serre · 17. Dezember 2026

Die [Marschübung](Spielhandbuch.md#zugvergleich-in-serre) verwendet
in Version 2 vier Gruppen mit je zehn Aufstellungen. Die [Vergleichsserie](../Checks/Exercises.cs)
prüfte jede Aufstellung mit beiden Seiten, allen vier F2-Stufen und
drei Taktiken. Die beiden Durchläufe von `--zugtaktik` lieferten
bytegleiche CSV-Dateien mit jeweils 960 Ergebnissen. Auch die beiden
Entscheidungsprotokolle mit je 3.520 Einträgen stimmten überein.

**244 von 320 Aufträgen gelangen beiden Zugführungen.** In diesen
direkt vergleichbaren Fällen war der geschlossene Zug im Mittel
1,12 Sekunden schneller. Der flexibel geführte Zug verlor halb so
viele Trupps und behielt im Mittel 2,07 Prozentpunkte mehr Kampfkraft.
Geschlossen war 195-mal schneller, flexibel 38-mal. Elf Läufe endeten
zeitgleich.

| Beide erfolgreich | Mittlere Dauer | Verluste gesamt | Mittlere Kampfkraft | Trupps am Ziel im Mittel |
| --- | ---: | ---: | ---: | ---: |
| Geschlossen | 18,80 s | 24 | 89,79 % | 6,31 |
| Flexibel | 19,92 s | 12 | 91,86 % | 6,54 |

Die folgende Auswertung schließt alle Fehlschläge ein. Die Verluste
umfassen auch den Offizier. Die letzte Spalte zählt die bis zum
Versuchsende wieder angeschlossenen Trupps unter allen abgestellten
Trupps. Bei geschlossener Führung gab es keine Sicherung.

| Lage | Geschlossen erfüllt | Flexibel erfüllt | Verluste geschlossen | Verluste flexibel | Zurück / abgestellt |
| --- | ---: | ---: | ---: | ---: | ---: |
| Flankenposten | 80/80 | 80/80 | 0 | 0 | 80/80 |
| Pionier am Weg | 80/80 | 80/80 | 0 | 0 | 40/40 |
| MG-Stellung | 80/80 | 80/80 | 24 | 12 | 80/80 |
| Verteidigtes Ziel | 44/80 | 40/80 | 48 | 40 | 48/80 |
| **Gesamt** | **284/320** | **280/320** | **72** | **52** | **248/280** |

Am verteidigten Ziel gelangen 40 Aufträge nur geschlossen, 36 nur
flexibel und vier mit beiden Taktiken. Auf britischer Seite mit
F2-Stufe 3 gelingt Startwert 10003 geschlossen in 26,75 Sekunden,
Startwert 10027 flexibel in 27 Sekunden. Bei den erfolgreichen
flexiblen Märschen insgesamt schlossen alle 240 abgestellten Trupps
wieder auf. Die 32 offenen Rückwege bei Fehlschlägen sind keine
zusätzlichen Verluste.

Im ersten Entwurf verteidigten zwei Infanterietrupps und ein
Scharfschütze das Ziel. Alle 80 geschlossenen Märsche scheiterten.
Nach dem Wegfall des Scharfschützen und der Anpassung der Stellungen
lässt sich jede Lage mit wenigstens einer der beiden Taktiken lösen.
Die Gewichte des Offiziers blieben unverändert. Auftragsorientiert
und flexibel ergaben hier dieselben Werte. Die Unterschiede bei längeren
Umwegen prüft der [Marschtest](../Checks/MarchTactics.cs) gesondert.

Die [Kernprüfung](../Checks/MarchExercise.cs) prüft unter anderem die
Zeitmessung bei erneutem Befehl, den Taktikwechsel und den direkten
Halt eines abgestellten Trupps. Die 96 Befehlswechseltests und 32
Grabenangriffe bestanden. Der signierte macOS-Export bestand Pakettest,
Übungsheft mit beiden Seiten, Bedienung, Gefechtsabnahme und Kampagne.
Bei 1024 × 640 zeigte das [Ergebnisfenster](screenshots/spiel/zugvergleich.png)
alle drei Zeilen auch nach einem Zeitablauf ohne Befehl. Unter Metal
bei 2880 × 1800, Zoom 10 und 46 aktiven Einheiten mit Zugführung lag
das 95. Perzentil der Bildzeiten in Beaumont-Hamel bei 11,13 ms und
in Pozières bei 11,76 ms. Die Messung umfasst 32 Schritte je Karte.

# Entscheidung des Offiziers · 17. Dezember 2026

Die [Vergleichstests](../Checks/MarchDecision.cs) spielen dieselbe
Flanke für beide Seiten. Von acht gesunden Infanterietrupps binden
zwei den Gegner, wenn der Rückweg frei ist. Bei 80 von 140 Lebenspunkten pro Trupp
bleibt der Zug beisammen und bevorzugt Deckung. Mit dringender
Einnahme oder auftragsorientierter Taktik übernimmt wieder eine
Sicherung. Die Tests prüfen außerdem vier frühere Ausfälle, neu
bestellte Plätze, Zielnähe, gegnerische Deckung, Rollenwahl,
Gleichstand und einen Graben ohne Rückweg. Die [Marschtests](../Checks/MarchTactics.cs)
prüfen zusätzlich einen kurzen, durch Trichter verlangsamten Umweg,
eine zweite Gefahr sowie eine während der Sicherung sinkende Zugstärke.
Ein verborgener Gegner verändert weder die Wahl noch die Bewertung.

Zwei Wiederholungen des [Vergleichs in Serre](#zugtaktik-bei-feindkontakt--17-dezember-2026)
lieferten für die 240 Fälle dieselben CSV-Daten wie vor der Erweiterung.
Auch die beiden Protokolle mit `--zugtaktik --entscheidungen` stimmten
überein. Sie enthalten jeweils 560 Einträge, davon 240 für freien Marsch,
160 für Binden und 160 für Umgehen. Ein Eintrag erfasst eine veränderte
Bewertung. Ein einzelner Kontakt kann mehrere Einträge erzeugen.
Für die erste blaue Aufstellung nennt die Entscheidung in Schritt 10
acht Punkte für Binden und 19 für gemeinsames Kämpfen.

Die 96 Läufe mit Befehlswechseln und die 32 gemeinsamen Grabenangriffe
bestanden. Die 720 Partien aus `--liga 10`, `--spiegel 40` und
`--autonomie 20` endeten alle. Die Sieg-, Unentschieden- und
Niederlagenzahlen jeder Vergleichsgruppe stimmten mit der ersten
Zugtaktik überein. Einzelne Verläufe und Spielzeiten änderten sich.

Der signierte macOS-Export bestand Pakettest, Bedienung einschließlich
Vollbildwechsel, Übungsheft für beide Seiten, Gefechtsabnahme und
Somme-Kampagne. Die Bildmessung der 39 Einheiten blieb im ersten
Fensterlauf stehen. Die Wiederholung mit `--always-on-top` lief durch.
Unter Metal bei 2880 × 1800, Zoom 10 und 46 aktiven Einheiten mit
Zugführung lag das 95. Perzentil der Bildzeiten in Beaumont-Hamel bei
10,56 ms und in Pozières bei 10,34 ms. Die Messung umfasst 32
Simulationsschritte je Karte.

# Zugtaktik bei Feindkontakt · 17. Dezember 2026

In Version 1 führte der [Vergleich in Serre](../Checks/Exercises.cs) mit
`--zugtaktik` zehn Aufstellungen je Seite mit allen vier Autonomiestufen
und drei Zugtaktiken aus. Der einzige Marschauftrag gilt Punkt 1. Die Zeit endet,
wenn der Offizier am Ziel steht, mindestens sechs der acht Infanterietrupps
im Umkreis von sechs Feldern sind und keine Sicherung mehr aussteht.

| Taktik | Ziel erreicht | Mittlere Spielzeit | Trupps am Ziel im Mittel | Umwege | Sicherungen | Wieder angeschlossen |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Geschlossen | 80/80 | 18,65 s | 6,45 | 0 | 0 | – |
| Flexibel | 80/80 | 19,88 s | 7,00 | 80 | 80 | 80/80 |
| Auftragsorientiert | 80/80 | 19,88 s | 7,00 | 80 | 80 | 80/80 |

Alle Durchläufe blieben ohne eigene Verluste. Ein zweiter Lauf erzeugte
dieselbe CSV-Datei. In dieser Lage war der geschlossene Zug im Mittel
1,23 Sekunden früher fertig. Bei den beiden anderen Taktiken erreichten
mehr Trupps gemeinsam das Ziel. Der Umweg war hier kurz genug für beide
Taktiken. Ihre unterschiedlichen Grenzen prüft ein eigener Lauf mit
einem längeren Weg um ein MG-Nest. Die Messreihe gilt für die
Übungsaufstellung mit zwei festen Gegnern.

Die [Marschtests](../Checks/MarchTactics.cs) prüfen beide Seiten,
die Grenzen bei fünf bis zwölf Kampftrupps, einen zweiten Kontakt,
direkte Befehle, einen abziehenden Gegner, gesperrte Rückwege und den
Verlust des Offiziers. Der [Bedientest](../Game/ExerciseBookCheck.cs)
wechselt im Zugmenü durch alle drei Taktiken. Auf einer Seite erfolgt
der Wiederanschluss automatisch, auf der anderen per Rückruf.

# Artilleriemunition · 17. Dezember 2026

Im [Test der Feueraufträge](../Checks/FireOrders.cs) verbrauchten
drei Feldgeschütze die 24 Einheiten des Startvorrats mit zwölf Schüssen.
Das galt für Dauerfeuer, Trommelfeuer und Sperrfeuer. Ohne gehaltene
Zone reichte die nächste Lieferung für die Schüsse in den Schritten
121, 124, 127 und 131. Der Stopp während der anschließenden Feuerpause
verhinderte den automatischen Wiederbeginn.

Sechs schwere Geschütze begannen mit 32 Einheiten auf einer Linie.
In fünf aufeinanderfolgenden Zeiträumen von je 30 Spielsekunden fielen
6, 4, 2, 2 und 2 Schüsse. Ab dem dritten Zeitraum lagen zwischen den
beiden Schüssen 5 Sekunden, bis zum nächsten Paar blieben 25 Sekunden.
Alle sechs Geschütze kamen dabei zum Zug.

Die [Besitzprüfung](../Checks/Control.cs) erfasst drei gehaltene Gräben
und den Bonus während der Rückeroberung. Im HQ-Gefecht übernahm eine
Seite im Lieferschritt eine Zone und erhielt 9 statt 8 Einheiten.
Im [macOS-Export](../Game/ExportCheck.cs) war bei beiden Seiten in
Beaumont-Hamel und Pozières der Vorrat in Schritt 295 aufgebraucht.
Die [Anzeige](screenshots/spiel/feuerpause.png) meldete 17 Sekunden
Wartezeit. Die Lieferung kam in Schritt 360. Ohne weiteren Befehl
folgte in Schritt 361 der nächste Schuss.

In `--liga 10`, `--spiegel 40` und `--autonomie 20` endeten jeweils
alle 240 Partien innerhalb des Testlimits von 15 Spielminuten.
Gegenüber dem Ausgangsstand `62ad022` wechselte der Sieger in vier
Ligapartien und zwei Partien mit identischen KI-Profilen. In Pozières
gewann bei zwei schweren KI-Profilen in beiden Ständen jeweils Gold
alle 40 Partien der Grabenherrschaft. Die Seiten sind in dieser
Testreihe weiterhin ungleich stark.

Die signierte macOS-App bestand `--abnahme` bei 1024 × 640 und
2880 × 1800 Pixeln mit jeweils 24 Partien sowie die Prüfungen
`--bedienung` und `--sommetest` im kleinen Fenster. Auf dem Apple M2 Pro
liefen bei `--front --vergleich --zuege` auf jeder Karte 46 Trupps.
Bei Zoom 10 und 2880 × 1800 Pixeln betrug die Bildzeit über 480 Bilder
in Beaumont-Hamel 9,42 ms im Median und 9,95 ms im 95. Perzentil,
in Pozières 9,33 ms und 9,86 ms. Beide Läufe nutzten Metal und Forward+.

# Feindkontakt auf dem Marsch und Zugauswahl · 17. Dezember 2026

[`--marsch`](../Checks/MarchCombat.cs) prüft beide Seiten. Die fünf
bewaffneten Fußtruppentypen halten unter MG-Feuer an und setzen ihren
Weg nach dem Gefecht fort. Die Infanterie marschiert auf einen sichtbaren
Pionier zu und eröffnet bei drei Feldern Abstand das Feuer. Beim Rückzug
mit T schießt sie im Gehen. Ein entfernter Scharfschütze und ein Treffer
der Feldartillerie lenken sie nicht vom Ziel ab.

Bei den 32 erneuten Grabenangriffen erreichten alle 1.121 Überlebenden
von 1.152 Trupps ihren Abschnitt. In `--liga 10`, `--spiegel 40` und
`--autonomie 20` endeten jeweils alle 240 Partien innerhalb von
15 Spielminuten. In `--wechsel 12` bestanden 96 Durchläufe mit
17.359 Eingaben und 86.712 Schritten.

[`--zuege`](../Checks/Platoons.cs) prüft zwölf Trupps plus Offizier,
die Grenze von zehn Zügen auf beiden Seiten und die erneute Vergabe
einer Nummer bei laufenden Bestellungen. Die App prüft Z allein,
Z + 1, Z + 2 und Z + 0, das Hinzufügen und Abwählen mit Umschalt und
eine unbelegte Zugnummer. Z + 2 bei ausgewählter Kaserne ließ die
Warteschlange leer. In der [Übersicht von Serre](Serre-Auswahl.png)
sind alle 13 Mitglieder des zweiten Zugs ausgewählt.

In der exportierten App endete die längste der zwölf HQ-Partien in
Schritt 2.842, nach 11 Minuten und 50,5 Sekunden Spielzeit
(Beaumont-Hamel, Gold, Normal). Die frühere Abnahme brach den
anhaltenden Angriff in Schritt 2.516 ab. `--abnahme` prüft jetzt
zusätzlich, dass die Spieluhr weiterläuft. Der Test bricht nach zehn
Minuten ohne weiteren HQ-Schaden oder nach insgesamt zwanzig Minuten
Angriff ab. Für Spieler gilt weiterhin kein Zeitlimit im HQ-Gefecht.

In der macOS-App blieben mit `--spiele --fensterstart --klein` auf
beiden Seiten bei Zoom 29 und 10 alle 39 Trupps im Bild. Bei 1024 × 640
Pixeln lagen die Mediane der vier Messungen zwischen 8,30 und 8,32 ms,
die 95. Perzentile zwischen 9,04 und 9,83 ms. Gemessen wurden je
120 Bilder nach 20 Bildern Vorlauf mit Godot 4.8 .NET, Metal und
Forward+ auf einem Apple M2 Pro.

Mit `--front --vergleich --zuege` begannen auf beiden Karten je
46 Trupps, davon je ein voller Zug pro Seite. Bei 2880 × 1800 Pixeln
und Zoom 10 lag die Bildzeit in Beaumont-Hamel bei 8,91 ms im Median
und 10,02 ms im 95. Perzentil, in Pozières bei 8,90 und 9,78 ms.

# Gemeinsamer Marsch und Grabenangriff · 17. Dezember 2026

Bei 32 Angriffen erreichten alle 1.101 überlebenden Infanterietrupps
den befohlenen Grabenabschnitt. 51 der 1.152 eingesetzten Trupps fielen
im Kampf. In den Läufen ohne Verteidiger kamen alle Angreifer an.

Die [Prüfung](../Checks/Assaults.cs) verwendet den Startwert 1916,
beide Seiten und beide Gefechtsarten in Beaumont-Hamel und Pozières.
In jeder Partie erhalten alle Angreifer vor dem ersten Spielschritt
gemeinsam den Befehl für die Mitte der gegnerischen Linie. Sie beginnen
entweder entlang der eigenen Front oder dicht dahinter. Die Blockgröße
richtet sich nach den erreichbaren Plätzen im zusammenhängenden Zielgraben,
bis zu 64 Trupps. Vier gegnerische Infanterietrupps mit **Stellung halten**
verteidigen in jedem zweiten Lauf den Zielgraben.

| Aufstellung | Verteidiger | Läufe | Angekommen / gestartet | Letzter Auftrag beendet in Schritt |
|---|---:|---:|---:|---:|
| 32 an der Front | 0 | 8 | 256 / 256 | 185–226 |
| 32 an der Front | 4 | 8 | 232 / 256 | 185–226 |
| 32 dicht dahinter | 0 | 6 | 192 / 192 | 241–255 |
| 32 dicht dahinter | 4 | 6 | 171 / 192 | 246–281 |
| 64 dicht dahinter | 0 | 2 | 128 / 128 | 298–307 |
| 64 dicht dahinter | 4 | 2 | 122 / 128 | 297–323 |

`--grabenangriff` prüft eindeutige Sturmziele, Schrittdauer, Grabenränder,
Doppelbelegungen und unmittelbare Umkehr vor dem Zielgraben. Jeder
Verteidiger blieb bis zu seinem Ausfall auf seinem Feld. Die Angreifer
hielten nach Abschluss des letzten Auftrags ihre Plätze für die weiteren
20 geprüften Schritte.

In `--marsch` verlassen vier Trupps den eigenen Graben über dieselbe
Leiter in den Schritten 5, 10, 15 und 20. Das gilt auch bei umgekehrter
Reihenfolge der Einheiten-IDs. Ein Gegner auf der einzigen Leiter wird
im Nahkampf bekämpft. Weitere Prüfungen decken Gegenverkehr, freie
Trupps auf Stufe 1, feste Stellungen, Hausbesatzungen, Zugführung und
die erneute Zielwahl auf Stufe 4 ab.

# Spielfeld mit dem offiziellen Godot-Export · 17. Dezember 2026

**Mit dem offiziellen Godot spart Redoubt seit Beginn der Messreihe
4,5 bis 10,4 % GPU-Zeit. Die CPU-Zeit reicht von 4,4 % weniger bis
0,8 % mehr. Keine Szene erreicht 30 % Einsparung.** Das Ziel aus [#97](https://github.com/dr-dimitri/redoubt/issues/97)
gilt für CPU und GPU getrennt auf beiden Karten.

## Welche Fläche die Engine zeichnet

Das aktive Gefecht verwendet einen [SubViewport](../Game/FieldViewport.cs)
mit derselben Welt und derselben Pixeldichte wie das Fenster. Die
Fensterkamera bleibt für Eingabe und Markierungen verfügbar. Die Engine
rendert die 3D-Welt pro Bild einmal. Das Fenster setzt die Textur und
die Oberfläche zusammen. Die Bodenberechnung folgt der aktiven Kamera.
Spielregeln, Simulation, Modelle, Animationen und Detailstufen bleiben
unverändert.

Im Vollbild mit 3456 × 2168 Pixeln und ausgeklappter Seitenleiste
ergeben sich auf beiden Karten folgende 3D-Flächen.

| Ansicht | Ab Pixel (x, y) | Größe | Eingesparte Pixel |
|---|---:|---:|---:|
| Übersicht | 280, 40 | 3176 × 1936 | 17,9 % |
| Zoom 10 | 220, 0 | 3236 × 2028 | 12,4 % |
| Zoom 5 | 120, 0 | 3336 × 2132 | 5,1 % |

Bei Zoom 10 bleiben 128 Pixel Reserve für Umgebungsverdeckung und FXAA,
zuzüglich der Rundung am Abtastraster. Dadurch wird der obere Streifen
hier vollständig mitberechnet. Das vermeidet abgeschnittene Abtastungen
an den Leisten. Mit eingeklappter Seitenleiste entfallen noch 6,5 % der
Pixel. Unter Zoom 5, während der Größenänderung und für Ansichten wie
Pause oder taktische Karte übernimmt die volle Fensterfläche. Die
3D-Effekte einschließlich SSAO laufen mit den normalen Godot-Einstellungen.
Die [Versuche mit dem Godot-Fork](Renderer.md) bleiben separat.

## Zeiten im laufenden Spiel

Die [52 Einzelmessungen](Spielfeld.csv) vergleichen den bisherigen
macOS-Export von `c3adb9a` (#107) mit dem neuen Export auf demselben
Apple M2 Pro. Beide verwenden das offizielle Godot 4.8 .NET
(`6b1d9928d`), Metal 4, Forward+, 3D-Faktor 1, FXAA, SSAO und
Sonnenschatten. Die [Frontmessung](Erweiterungen.md#bildzeiten-vergleichen)
lief mit einer Grenze von 60 FPS ohne Aufnahmen oder Profiler.

Je Szene liefen fünf Paare bei 3456 × 2168 mit wechselnder Reihenfolge.
Die klassische KI, Startwert 1916, 46 Bodentrupps und Zoom 10 waren
fest vorgegeben. Nach 55 Bildern Vorlauf folgten 480 Bilder mit
32 Spielschritten. In Beaumont-Hamel waren an Graben B bis zu elf Trupps
im Bild (Schritte 582–614), in Pozières an Graben C bis zu zwölf
(569–601). Die Kamera blieb fest oder schwenkte zweimal um zwei Felder
in beide Richtungen. In 37 der 40 Vollbildläufe musste
die App den anfänglichen Wechsel aus 1280 × 800 wiederholen.
Der Test prüfte die Bildgröße vor und nach jedem Messintervall.

Die Tabelle zeigt die Mediane der Laufmittel in ms pro Bild.
Die CPU-Zeit umfasst alle Threads des Prozesses. Die GPU-Zeit enthält
die getrennt gemessenen Zeiten des Spielfelds und des Fensters. Beide
Zeitwerte überlappen sich und erlauben keine Aussage über den Verbrauch
in Watt. Die Spalte **ab #107** isoliert die Änderung gegenüber dem
direkt davor oder danach gemessenen Vorgänger. **Ab #97** vergleicht den neuen Stand
mit der [Ausgangsmessung](Gefecht-97.csv) von `1d3c453` am selben Tag
bei gleicher Kamerabewegung (fünf Läufe fest, drei bei Fahrt).
Negative Werte bedeuten kürzere Zeiten. Das Ziel liegt bei 70 % dieser
Referenz. Der Rest gibt die noch einzusparende Zeit in ms an.

| Szene | Zeit | #97 | #107 | Neu | Ab #107 | Ab #97 | Ziel | Rest |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Beaumont-Hamel fest | CPU | 7,490 | 6,225 | 7,341 | +17,9 % | −2,0 % | 5,243 | 2,098 |
| Beaumont-Hamel fest | GPU | 14,097 | 13,705 | 12,630 | −7,8 % | −10,4 % | 9,868 | 2,763 |
| Pozières fest | CPU | 7,395 | 7,570 | 7,454 | −1,5 % | +0,8 % | 5,177 | 2,278 |
| Pozières fest | GPU | 13,153 | 12,828 | 12,067 | −5,9 % | −8,3 % | 9,207 | 2,860 |
| Beaumont-Hamel Fahrt | CPU | 7,529 | 7,178 | 7,270 | +1,3 % | −3,4 % | 5,271 | 2,000 |
| Beaumont-Hamel Fahrt | GPU | 14,032 | 14,215 | 13,140 | −7,6 % | −6,4 % | 9,823 | 3,317 |
| Pozières Fahrt | CPU | 7,603 | 7,296 | 7,269 | −0,4 % | −4,4 % | 5,322 | 1,946 |
| Pozières Fahrt | GPU | 13,223 | 13,346 | 12,627 | −5,4 % | −4,5 % | 9,256 | 3,371 |

Auch die im Issue zuerst festgelegten Grenzwerte bei fester Kamera
von 5,307 / 9,842 ms CPU / GPU in Beaumont-Hamel und 5,249 / 9,227 ms
in Pozières bleiben unerreicht.

**Direkte Paare.** Bei allen 20 Paaren sinkt die GPU-Zeit, im Median
um 0,941 ms bzw. 6,8 %. Der Fensterdurchgang einschließlich Oberfläche
und Texturausgabe kostet dabei je nach Szene 0,440 bis 0,446 ms.
Die CPU-Zeit ist in neun Paaren niedriger. Im Median steigt sie um
0,099 ms bzw. 1,4 %. Die folgende Tabelle zählt die Verbesserungen
von jeweils fünf Paaren und gibt die Mediane der paarweisen Änderungen
an. Diese können von den Änderungen der Szenenmediane oben abweichen.

| Szene | CPU kürzer | CPU in ms | CPU in % | GPU kürzer | GPU in ms | GPU in % |
|---|---:|---:|---:|---:|---:|---:|
| Beaumont-Hamel fest | 1 | 0,524 | +10,6 % | 5 | −1,054 | −7,7 % |
| Pozières fest | 4 | −0,246 | −3,2 % | 5 | −0,839 | −6,5 % |
| Beaumont-Hamel Fahrt | 2 | 0,115 | +1,6 % | 5 | −1,100 | −7,8 % |
| Pozières Fahrt | 2 | 0,082 | +1,1 % | 5 | −0,744 | −5,6 % |

**Streuung.** Die Spannweiten zeigen Minimum und Maximum der
fünf Laufmittel je Variante in ms pro Bild.

| Szene | Zeit | #107 | Neu |
|---|---|---:|---:|
| Beaumont-Hamel fest | CPU | 4,584–8,292 | 5,070–7,817 |
| Beaumont-Hamel fest | GPU | 13,674–13,965 | 12,620–12,859 |
| Pozières fest | CPU | 7,132–7,700 | 6,081–7,914 |
| Pozières fest | GPU | 12,777–13,089 | 11,897–12,357 |
| Beaumont-Hamel Fahrt | CPU | 6,910–7,311 | 6,119–7,426 |
| Beaumont-Hamel Fahrt | GPU | 14,142–14,539 | 13,057–13,452 |
| Pozières Fahrt | CPU | 4,508–7,670 | 4,645–7,446 |
| Pozières Fahrt | GPU | 13,312–13,641 | 12,436–12,746 |

**Bildabstände und Speicher.** Je Spalte steht #107 links und
der SubViewport rechts. P95 und P99 betreffen die realen Bildabstände,
Schritt-P95 nur die Bilder mit Simulationsschritt. Die Bytes je Bild
betreffen die verwalteten Allokationen des Hauptthreads, RSS den
residenten Speicher des Prozesses.

| Szene | FPS | P95 ms | P99 ms | Schritt-P95 ms | Bytes/Bild | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|
| Beaumont-Hamel fest | 60,00 → 60,00 | 17,56 → 18,32 | 21,23 → 20,32 | 20,26 → 21,64 | 13117 → 13118 | 877 → 877 |
| Pozières fest | 60,01 → 60,00 | 17,20 → 17,38 | 19,24 → 17,54 | 20,99 → 18,01 | 14938 → 15938 | 863 → 863 |
| Beaumont-Hamel Fahrt | 60,01 → 60,00 | 16,96 → 17,38 | 18,53 → 20,47 | 21,45 → 21,78 | 25979 → 25977 | 876 → 874 |
| Pozières Fahrt | 60,01 → 60,01 | 17,17 → 16,84 | 17,54 → 17,56 | 17,77 → 19,15 | 25068 → 25057 | 868 → 868 |

Die mittlere Bildrate liegt in allen Vollbildläufen zwischen 59,96
und 60,06 FPS. Bei der Fahrt durch Beaumont-Hamel steigt P99 in
vier von fünf Paaren. Der Median steigt um 1,94 ms, der höchste
P99-Einzelwert liegt bei 24,97 ms. In Pozières ändert sich der
P99-Median bei der Fahrt nur um 0,02 ms. Die kürzere GPU-Zeit
garantiert also keine gleichmäßigeren Bildabstände. Bei fester Kamera
in Pozières steigen die verwalteten Allokationen im Median um rund
1000 Bytes pro Bild. Der mediane RSS ändert sich dort um weniger als
1 MiB.

**Gegenprobe in Beaumont-Hamel.** Bei fester Kamera liegt der
CPU-Median der neuen App im ersten Vergleich 17,9 % über #107.
Schon #107 streut hier zwischen 4,584 und 8,292 ms. In
[fünf weiteren Paaren](Spielfeld-Schalter.csv) lief jeweils dieselbe
neue App mit und ohne `--vollbild-3d`. Diese Gegenprobe bleibt
getrennt vom Vergleich mit dem Vorgänger.

| Ausgabe | CPU ms (Spanne) | GPU ms (Spanne) | FPS | P95 ms | P99 ms | Schritt-P95 ms |
|---|---:|---:|---:|---:|---:|---:|
| Ganze Fensterfläche | 7,057 (6,835–7,933) | 13,699 (13,669–13,715) | 60,00 | 17,29 | 20,70 | 21,65 |
| SubViewport | 7,078 (4,826–7,663) | 12,734 (12,619–12,788) | 60,03 | 17,73 | 20,24 | 21,44 |

Mit dem SubViewport sinkt die GPU-Zeit in jedem Paar, im Median
um 7,0 %. Die CPU-Mediane weichen hier um +0,3 % voneinander ab.
Nur in zwei von fünf Paaren sinkt die CPU-Zeit. Die Größe des ersten
CPU-Anstiegs ließ sich nicht bestätigen. Eine CPU-Einsparung ist
ebenfalls nicht belegt.

## Bildqualität und weitere Prüfungen

Der [Feldtest](../Game/FieldViewportCheck.cs) hat die Kamera bei
identischem Spielstand und angehaltener Shaderzeit umgeschaltet.
Je Karte und Auflösung entstanden fünf Paare bei Zoom 10, nach einem
Schwenk, mit eingeklappter Leiste, in der Übersicht und bei Zoom 5.
Der Test prüft außerdem das erste Bild nach dem Wechsel, die Projektion
und die Rückkehr zur Fensterkamera bei Zoom 2, taktischer Karte,
ausgeblendeter Oberfläche und Pause sowie den Wechsel zurück nach dem
Fortsetzen. Für diese Prüfungen liefen eigene Prozesse.

Mittlere absolute Abweichung pro Farbkanal auf der Skala 0 bis 255,
aus den vollständigen PNG-Paaren im sichtbaren Feld. Der Rand umfasst
24 Pixel entlang der Leisten. Die Spalten zeigen die jeweils größte
mittlere Abweichung der fünf Motive.

| Karte | 3456 × 2168 FXAA | Rand | 1024 × 640 2× MSAA | Rand |
|---|---:|---:|---:|---:|
| Beaumont-Hamel | 0,93 | 1,01 | 0,77 | 0,37 |
| Pozières | 0,58 | 0,72 | 0,41 | 0,23 |

Die Bilder sind nicht pixelgleich. Im direkten Vergleich waren kleine Unterschiede
an Schattenkanten und in der Schattierung des Bodens zu sehen. Bei
der Sichtprüfung blieben Grabenränder, Figuren, Rauch, Einschläge,
Sichtgrenzen und Markierungen scharf und an denselben Positionen.
Es gab keine sichtbaren Lücken an den Leisten. Die vollständig deckenden
Leisten stimmen im Inneren pixelgenau überein.

**Kontrollmessung bei 2880 × 1800.** Drei Paare je Karte bei
fester Kamera. Jede Spalte nennt die Mediane von CPU-Zeit, GPU-Zeit
und P99 in ms. Die 3D-Fläche maß 2700 × 1688 Pixel.

| Karte | #107 | Neu |
|---|---:|---:|
| Beaumont-Hamel | 6,616 / 11,292 / 18,074 | 6,650 / 11,295 / 18,096 |
| Pozières | 6,573 / 10,408 / 20,625 | 6,718 / 10,914 / 18,163 |

Der im nativen Vollbild beobachtete GPU-Vorteil ist hier nicht
nachweisbar. Der GPU-Median bleibt in Beaumont-Hamel praktisch
unverändert und liegt in Pozières um 4,9 % höher. Dort reichen die
drei Laufmittel von 10,350 bis 11,356 ms bei #107 und von 10,864
bis 11,250 ms mit SubViewport. Für einen Vergleich auf anderen
Geräten oder bei anderen Fenstergrößen gibt es `--vollbild-3d`.

**Funktionsprüfung.** `./pruefen.sh`, die elf Tests von
`Checks/test_front.py`, der macOS-Export und die Prüfung der
Ad-hoc-Signatur bestanden. Auf dem M2 Pro liefen `--anzeigetest`
einschließlich F11, `--bedienung --klein`, `--sommetest --klein`,
`--abnahme --macbook --kompakt` und der HUD-Test auf beiden Karten
erfolgreich. Modelle mit und ohne Grabenmodus sowie die Effekte
bestanden auf beiden Karten. Die gesonderte Zoomfahrt prüft bei
ausgeblendeter Oberfläche die Modellwechsel über die Fensterkamera.
Ein Start in Pozières lieferte innerhalb von 140 Sekunden kein Bild.
Die Wiederholung bestand wie der Lauf in Beaumont-Hamel. Der
abgebrochene Start enthält keine Zeitmessung und gehört zu keiner
der Vergleichsserien.

In beiden HQ-Partien blieb der Leerlauf bei 5,0 FPS mit
20 Simulationsschritten in fünf Sekunden. In der Pause liefen 2,2 FPS
ohne Simulationsschritt. Die bewegte Übersicht der freien Übung erreichte auf
beiden Karten 60,1 FPS mit je 20 Spielschritten in rund fünf Sekunden.
Mit angehaltenen Trupps waren es 4,0 FPS bei unverändertem Spieltakt.
Diese Einzelstarts dienen zur Funktionsprüfung.

# Figuren im Gefecht · 17. Dezember 2026

**Das Ziel aus [#97](https://github.com/dr-dimitri/redoubt/issues/97)
bleibt in allen vier Szenen offen.** Mit allen Änderungen seit Beginn
der Messreihe spart der Standardexport bei fester Kamera in
Beaumont-Hamel 5,4 % CPU- und 2,9 % GPU-Zeit. In Pozières steigt
die CPU-Zeit um 5,1 % und die GPU-Zeit sinkt um 2,3 %.
Bei der Fahrt sinkt die CPU-Zeit auf
beiden Karten um rund 5 %, während die GPU-Zeit leicht steigt.
Der optionale Fork spart über alle Szenen 9,7 bis 13,4 % GPU-Zeit
gegenüber der ursprünglichen Referenz. Auch mit ihm wird die
Schwelle von 30 % auf keiner Karte erreicht.

Für [#102](https://github.com/dr-dimitri/redoubt/issues/102) speichert
jede Figur die zuletzt übertragenen Werte für Körper, Hüften und Knie.
Der Vergleich erfolgt in C# ohne Toleranz. Bei einer neuen Detailstufe,
geänderter Ausrüstung, beim Eintritt ins Haus und beim Wiedererscheinen
wird die Pose vollständig gesetzt. Beim Seitenwechsel entstehen neue
Modelle. Die normale Aktualisierung liest für den Vergleich keine
zusätzlichen Werte aus Godot. Die Lesezugriffe auf die lokale Position
und Größe pro Körper entfallen.

## Was die Figuren einsparen

Die Tabelle zählt die Schreibzugriffe für alle dargestellten Bodentrupps
einschließlich derjenigen außerhalb des Kameraausschnitts. Je Karte
liefen die bisherigen und die neuen Figuren mit denselben Spielzuständen
über 480 Bilder. Die Zahlen waren bei fester Kamera und bei der Fahrt
gleich. Jede Spalte zeigt **#106 → #102**.

| Schreibzugriff | Beaumont-Hamel | Pozières |
|---|---:|---:|
| `motion` für Knien, Liegen, Anlegen und Rückstoß | 36.835 → 7.915 | 40.970 → 5.525 |
| `posture` für Schritt, Blick und Neigung | 36.835 → 28.433 | 40.970 → 33.399 |
| Hüftrotation | 73.670 → 50.104 | 81.940 → 56.184 |
| Knierotation | 73.670 → 50.103 | 81.940 → 56.183 |
| Position | 36.858 → 25.200 | 41.031 → 28.156 |
| Drehung | 36.858 → 24.327 | 41.031 → 27.039 |
| Größe | 23 → 65 | 61 → 85 |
| **Summe** | **294.749 → 186.147 (−36,8 %)** | **327.943 → 206.571 (−37,0 %)** |

Die Größe wird bei der erneuten Initialisierung mitgesetzt. Die Summe
enthält die Aufstellung der Trupps und die Werte der einzelnen Figuren.
Transformationen des gesamten Trupps, Meshwechsel und sonstige
Engine-Aufrufe sind darin nicht enthalten. Die Zahl der Aufrufe sagt
nichts über die Größe der von Metal übertragenen Puffer aus.

**Atmung beim Zielen.** Mit unveränderter Atmung blieben 35.485 bzw.
37.792 Übertragungen von `posture`. Ohne Atmung waren es 28.433 bzw.
33.399. Genau diese Anzahl erreicht auch die gewählte Variante.
Die Figuren halten beim Zielen den Atem an. Beim Absetzen kehrt
die Atembewegung zurück. Im Stand bewegt sich der Blick ohnehin,
sodass der Shader dort bereits einen neuen Wert erhält.

Die Messkopie hat in einem eigenen Durchgang nach jeder Aktualisierung
die Knoten und Shaderwerte ausgelesen. Ohne Änderung an der Atmung
stimmten alle 77.805 Körperposen mit #106 überein. Mit der Änderung
stimmten bei fester Kamera und Fahrt weiterhin Sichtbarkeit, Schritt,
Transformationen von Trupp, Körper und beiden Beinen, Blick und `motion`
exakt überein. Ausschließlich die Oberkörperneigung beim Anlegen und
Absetzen sowie bei angelegter Waffe durfte sich ändern. Die geprüfte
Grenze entspricht der bisherigen Amplitude von 0,012 rad im Feld bzw.
0,022 rad am Fenster, gewichtet mit dem Fortschritt beim Anlegen.

## CPU-Zeit für die Figuren

Zur Messung von `Troops.Update` liefen pro Bild drei getrennte
Gruppen von Figuren im selben Szenenbaum mit demselben Spielzustand.
Die Reihenfolge wechselte über alle sechs Permutationen. Die Messung
verwendete die CPU-Zeit des aufrufenden Threads unter macOS
(`CLOCK_THREAD_CPUTIME_ID`). Sie enthielt die Vergleiche und synchronen
Godot-Aufrufe. Die nachgelagerte Rendererarbeit erfasst erst der
gesonderte Vergleich der regulären Exporte. Die Messkopie für Zeiten
enthielt keine Schreibzähler oder zusätzlichen Knotenabfragen.

Die [Einzelwerte](Figuren-102.csv) enthalten pro Karte und Serie drei
Läufe mit fester Kamera und zwei mit Fahrt. `cpu_ns` ist die mittlere
Zeit je Aktualisierung in Nanosekunden, `median_ns` und `p95_ns` sind
die entsprechenden Perzentile. `alloc` zählt die verwalteten Bytes pro
Aufruf. Die Serie „Vollständig“ verglich #106, die Zwischenspeicherung
allein (`Cache`) und den vollständigen Verzicht auf die Atmung zusätzlich
zum Cache. „Zielen“ verglich #106, die endgültige Fassung #102 und
`Cache`. Die Tabelle zeigt für diese zweite Serie die Mediane der fünf
paarweisen Differenzen bzw. der fünf relativen Einsparungen.

| Karte | Ersparnis #102 gegenüber #106 pro Bild | Relativ in `Troops.Update` | Davon gegenüber `Cache` | Bytes #106 → #102 |
|---|---:|---:|---:|---:|
| Beaumont-Hamel | 26,8 µs | 14,1 % | 3,7 µs | 1.729 → 1.731 |
| Pozières | 42,8 µs | 17,6 % | 0,4 µs | 2.429 → 2.433 |

In allen zehn Vergleichen mit #106 war die Aktualisierung schneller.
Der zusätzliche Vorteil der ruhigeren Haltung beim Zielen zeigte sich
in acht von zehn Läufen. Er ist klein und schwankt. Die wenigen
zusätzlichen Bytes fallen über das gesamte Intervall mit neu erscheinenden
Figuren an. Ein Vergleich typgleicher Vektoren im Godot-Fork wurde nicht
ergänzt. Für einen verbleibenden Engpass durch gleiche Uniformwerte gibt
es nach der Filterung in C# keinen Nachweis.

## Messverfahren für das gesamte Gefecht

- **#106** ist der vor der Änderung gesicherte Export von `203aabf`.
- **#102** enthält die geänderte Animation und verwendet wie #106 das
  offizielle Godot 4.8 .NET. Dieser Export bleibt der Standard.
- **#102 Fork** enthält denselben neuen Spielcode mit dem bisherigen
  [ARM64-Versuch](Renderer.md) aus #106. Aktiv waren `--scissor`,
  `--kompakt-ao` und `--join-outlines`.

Die [Einzelmessungen](Animation-102.csv) stammen von einem Apple M2 Pro
unter macOS mit Metal 4 und Forward+. Alle drei Exporte liefen bei
3456 × 2168 Pixeln, 3D-Faktor 1, FXAA, SSAO, Sonnenschatten und mit
einer Obergrenze von 60 FPS. Die Messung des eigentlichen Spiels
enthielt keine Profiler, zusätzlichen Zähler oder Bildaufnahmen.

Der [Fronttest](Erweiterungen.md#bildzeiten-vergleichen) verwendete den
klassischen Gegner, Startwert 1916, 46 Bodentrupps zu Beginn und Zoom 10.
Nach 55 Bildern Vorlauf folgten bei jedem Start 480 Bilder mit 32
Simulationsschritten. Der Kampf lief in Beaumont-Hamel an Graben B
von Schritt 582 bis 614 mit bis zu elf sichtbaren Trupps. In Pozières
waren es an Graben C die Schritte 569 bis 601 mit bis zu zwölf Trupps.
Die Kamerafahrt schwenkte zweimal um zwei Felder nach links und rechts.
Die Reihenfolge der Exporte wechselte von Lauf zu Lauf.

Für die folgenden Werte zählt jeweils der Median aus fünf Starts pro
Szene und Export. Die Prozesszeit aller CPU-Threads und die GPU-Zeit
des Spielfensters sind in Millisekunden pro Bild angegeben. Sie
überlappen sich und erlauben keine Aussage über den Verbrauch in Watt.
Für das Gesamtziel zählt wie in #106 die [Referenz vor den Optimierungen](Gefecht-97.csv)
mit `1d3c453` vom selben Tag auf demselben Gerät, jeweils bei gleicher
Kamerabewegung. Die Prozentangaben beziehen sich auf diese Referenz
in der Spalte #97. Positive Änderungen bedeuten höhere Last. Das Ziel
liegt bei 70 % der Referenzzeit. Die letzte Spalte nennt die noch
einzusparende Zeit für **#102 / #102 Fork**.

| Szene | Zeit | #97 | #106 | #102 | #102 Fork | Ziel | Rest |
|---|---|---:|---:|---:|---:|---:|---:|
| Beaumont-Hamel fest | CPU | 7,490 | 6,991 | 7,082 (−5,4 %) | 7,542 (+0,7 %) | 5,243 | 1,839 / 2,300 |
| Beaumont-Hamel fest | GPU | 14,097 | 13,708 | 13,692 (−2,9 %) | 12,213 (−13,4 %) | 9,868 | 3,825 / 2,345 |
| Pozières fest | CPU | 7,395 | 8,030 | 7,769 (+5,1 %) | 7,424 (+0,4 %) | 5,177 | 2,592 / 2,248 |
| Pozières fest | GPU | 13,153 | 12,843 | 12,848 (−2,3 %) | 11,728 (−10,8 %) | 9,207 | 3,641 / 2,521 |
| Beaumont-Hamel Fahrt | CPU | 7,529 | 7,301 | 7,118 (−5,5 %) | 6,018 (−20,1 %) | 5,271 | 1,848 / 0,747 |
| Beaumont-Hamel Fahrt | GPU | 14,032 | 14,187 | 14,223 (+1,4 %) | 12,678 (−9,7 %) | 9,823 | 4,400 / 2,855 |
| Pozières Fahrt | CPU | 7,603 | 7,227 | 7,230 (−4,9 %) | 7,354 (−3,3 %) | 5,322 | 1,908 / 2,032 |
| Pozières Fahrt | GPU | 13,223 | 13,351 | 13,330 (+0,8 %) | 11,941 (−9,7 %) | 9,256 | 4,074 / 2,685 |

Auch die ursprünglich in #97 genannten festen Grenzen von
5,307 / 9,842 ms in Beaumont-Hamel und 5,249 / 9,227 ms in Pozières
für CPU / GPU bleiben außer Reichweite.

**Direkter Vergleich mit #106.** Die CPU-Mediane ändern sich bei
fester Kamera um +1,3 % in Beaumont-Hamel und −3,3 % in Pozières.
Bei der Fahrt sind es −2,5 % und gerundet 0,0 %. In acht der 20 Paare
ist die Prozesszeit mit #102 niedriger. Der Median aller paarweisen
Änderungen liegt bei +0,7 % für die CPU und +0,02 % für die GPU.
Die zusätzliche Speicherung bleibt wegen des in allen zehn Einzelvergleichen
gemessenen Nettovorteils in `Troops.Update` erhalten. Eine verlässliche
Entlastung des Gesamtprozesses durch #102 ist nicht nachgewiesen.

Der Fork verkürzt gegenüber #102 mit offiziellem Godot die GPU-Zeit
in allen 20 Paaren, im Median um 10,3 %. Die CPU-Zeit sinkt in elf
Paaren. Der große Unterschied der CPU-Mediane bei der Fahrt durch
Beaumont-Hamel ist mit Vorsicht zu lesen. Die Messwerte des Forks
streuen von 4,86 bis 7,46 ms. Im Median der fünf direkten Paare
liegt der Fork hier nur 0,043 ms unter dem offiziellen Export.

### Schwankungen und Bildabstände

Spannweite der fünf Mittelwerte pro Szene und Export in ms je Bild.

| Szene | Zeit | #106 | #102 | #102 Fork |
|---|---|---:|---:|---:|
| Beaumont-Hamel fest | CPU | 3,791–7,941 | 4,717–8,020 | 4,950–7,962 |
| Beaumont-Hamel fest | GPU | 13,637–13,862 | 13,669–13,741 | 12,176–12,337 |
| Pozières fest | CPU | 7,156–8,440 | 5,027–8,122 | 6,490–8,388 |
| Pozières fest | GPU | 12,781–13,035 | 12,785–12,921 | 11,420–11,929 |
| Beaumont-Hamel Fahrt | CPU | 7,051–7,505 | 5,054–7,407 | 4,860–7,456 |
| Beaumont-Hamel Fahrt | GPU | 14,169–14,242 | 14,185–14,324 | 12,623–13,439 |
| Pozières Fahrt | CPU | 7,128–7,775 | 7,178–7,739 | 7,187–7,799 |
| Pozières Fahrt | GPU | 13,312–13,470 | 13,321–13,557 | 11,901–12,284 |

Die Werte stehen jeweils für **#106 → #102 → #102 Fork**.
P95 und P99 betreffen den Abstand zwischen fertigen Bildern in
Millisekunden. „Mit Schritt“ wertet nur die 32 Bilder mit
Simulationsschritt aus. Die Bytes zählen den auf dem Hauptthread
angeforderten verwalteten Speicher je Bild. RSS steht für den
residenten Speicher des Prozesses in MiB.

| Szene | FPS | P95 | P99 | P95 mit Schritt | Bytes je Bild | RSS |
|---|---|---|---|---|---|---|
| Beaumont-Hamel fest | 60,01 → 60,00 → 60,00 | 17,17 → 17,35 → 17,35 | 18,67 → 18,48 → 19,24 | 19,97 → 19,86 → 19,82 | 13113 → 13115 → 13661 | 876 → 878 → 864 |
| Pozières fest | 60,01 → 60,01 → 60,01 | 17,29 → 17,22 → 17,36 | 17,50 → 18,32 → 19,21 | 17,48 → 19,13 → 20,58 | 14935 → 14941 → 15484 | 862 → 869 → 851 |
| Beaumont-Hamel Fahrt | 59,99 → 59,99 → 60,00 | 18,94 → 18,27 → 17,47 | 21,00 → 20,85 → 18,48 | 23,85 → 23,38 → 20,04 | 25986 → 25982 → 26521 | 874 → 875 → 860 |
| Pozières Fahrt | 60,02 → 60,01 → 60,01 | 17,31 → 16,93 → 17,09 | 17,56 → 17,54 → 17,52 | 19,29 → 17,61 → 19,64 | 25053 → 25062 → 25600 | 860 → 864 → 849 |

Alle 60 Vollbildläufe erreichten durchschnittlich 59,97 bis 60,06 FPS.
In 30 Fällen war vor dem Vorlauf ein erneuter Wechsel ins Vollbild
nötig (`retry`). Während der Messung blieben Modus und Auflösung stabil.
Einzelne Bildabstände überschritten das Budget von 16,67 ms.
In Pozières stieg P99 bei fester Kamera von 17,50 auf
18,32 ms. Der höchste P99-Wert eines Laufs mit #102 lag bei
22,83 ms gegenüber 23,71 ms mit #106. Auf beiden Fahrten sank der
Median von P99 leicht. Die Allokationen pro Bild änderten sich
gegenüber #106 im Median der Paare um zwei Bytes.

Bei 2880 × 1800 im Fenster lief pro Karte und Export ein Kontrolllauf
mit fester Kamera. Jede Zelle enthält **CPU / GPU / P99** in ms.

| Karte | #106 | #102 | #102 Fork |
|---|---|---|---|
| Beaumont-Hamel | 6,362 / 11,045 / 20,052 | 6,256 / 11,033 / 19,445 | 6,479 / 10,882 / 18,645 |
| Pozières | 6,746 / 11,078 / 18,036 | 6,775 / 11,292 / 17,828 | 6,570 / 10,205 / 19,901 |

## Kontrollen

`./pruefen.sh`, die zehn Tests von `Checks/test_front.py`, der macOS-Export
und die Signaturprüfung bestanden. Gleiches gilt für `--anzeigetest`,
`--bedienung --klein`, `--sommetest --klein`, `--abnahme --macbook --kompakt`
und den HUD-Test auf beiden Karten. Die Frontmessungen wurden mit
`docs/front.py` aus den Protokollen nachgeprüft.

In der freien Übung mit 33 Trupps je Seite erreichte die bewegte
Übersicht in Beaumont-Hamel 60,0 und in Pozières 60,1 FPS.
Im Leerlauf waren es 5,0 und 5,2 FPS. Beide Modi lieferten
20 Schritte in rund fünf Sekunden. In der Pause zeichneten beide
Karten 2,0 Bilder pro Sekunde, die Simulation hielt an.
Die Übung dient als Funktionskontrolle. Ein Einzelstart je Variante
und Karte reicht nicht aus, um die CPU-Änderung zu beziffern.

Die Modelltests liefen auf beiden Karten mit und ohne `--graeben`.
`--benchmark --effekte` prüfte beide Seiten, den Bajonettwechsel,
Blick, Atmung, Anlegen und Absetzen der Waffe und den Rückstoß.
Nach simuliertem Verlust von Shaderwerten bei einem Detailwechsel
und nach dem Auftauchen aus einem Unterstand waren die erwarteten
Werte wieder gesetzt. Nach dem Verlassen eines Hauses stimmten
Formation, Größe und Gelenkstellungen wieder mit dem Feldmodell überein.

## Bildvergleich

Die regulären Aufnahmen mit laufenden Effekten wurden auf beiden
Karten durch einen Vergleich mit angehaltener Shaderzeit ergänzt
(`--fixed-fps 60 --disable-vsync --time-scale 0`). So veränderten
Wolken, Wasser und Wind die Vergleichsbilder nicht fortlaufend.
Die Animationsfolge und der Fronttest treiben die Figuren unabhängig
davon mit ihren vorgegebenen Zeitschritten an.

Bei Zoom 2, 5, 10 und Übersicht unterschieden sich in den acht
Kartenansichten höchstens 503 von 7.492.608 Pixeln pro Bild.
Die größte mittlere absolute Abweichung pro RGB-Kanal betrug
0,000058 auf der Skala von 0 bis 255. Bei den Zoomfahrten stimmten
die gemeldeten RMS-Werte an den Übergängen 3,8, 10 und 25 auf beiden
Karten auf vier Nachkommastellen überein. Texturdetails, Schatten,
Sichtgrenzen und Markierungen blieben in der Sichtprüfung erhalten.

Beim Gefecht mit zielenden Soldaten waren die Unterschiede größer.
Die mittlere absolute Abweichung pro RGB-Kanal lag bei Zoom 10 unter
0,008 und in der Nahaufnahme bei Zoom 5 unter 0,048. Für die Bewegung
lieferten beide Exporte mit `--bewegung` je 360 Bilder in Beaumont-Hamel.
Die Stichproben zeigen dieselbe Schrittlänge und denselben Bodenkontakt.
Beim Anlegen ist die geänderte Neigung des Oberkörpers mit zugehörigem
Schatten in der Nahansicht erkennbar. Beim Laufen und im Liegen waren
in den geprüften Aufnahmen keine sichtbaren Abweichungen zu erkennen.

Der zusätzliche Bildtest im optionalen Fork verglich Gefecht, Auswahl,
eingeklappte Leisten, Pause und die Umgebungsverdeckung jeweils im selben
Prozess mit und ohne Rendereroptionen für Ausschnitt und SSAO.
Die mittlere absolute Abweichung im normalen Bild lag auf beiden Karten
unter 0,0025 je RGB-Kanal. In der SSAO-Ansicht unterschied sich ein Kanal
um höchstens eine Stufe. Die Prüfung aller vier Puffergrößen bestand.

# Oberfläche und Metal-Renderer · 17. Dezember 2026

Für [#98](https://github.com/dr-dimitri/redoubt/issues/98),
[#101](https://github.com/dr-dimitri/redoubt/issues/101) und
[#104](https://github.com/dr-dimitri/redoubt/issues/104) wurden drei
signierte macOS-Exporte in wechselnder Reihenfolge gestartet.

- **#105** ist die bisherige App aus `dd1f65b`.
- **HUD** ist die neue App mit dem offiziellen Godot 4.8 .NET. Sie bündelt
  die getrennten Flächen der Einheitenliste und der Baukarten. Die Liste
  verwendet dieselbe sortierte Truppenauswahl wie die Gruppentasten.
  Kompakte Truppensymbole, die vollständig unter den Leisten liegen,
  entfallen mit einer Reserve von 40 logischen Punkten.
- **Fork** verwendet denselben Spielcode mit dem [ARM64-Versuch](Renderer.md),
  begrenzt den opaken Farbdurchgang, setzt die Umgebungsverdeckung in der
  Auflösung ihrer vier Schichten zusammen und verbindet die drei Streifen
  geglätteter Linien.

Alle drei liefen auf dem Apple M2 Pro mit Metal 4 und Forward+ bei
3456 × 2168, 3D-Faktor 1, FXAA, SSAO und Sonnenschatten. Es blieben
46 Trupps zu Beginn, Zoom 10, Startwert 1916 und der klassische Gegner.
Auf 55 Bilder Vorlauf folgten 480 Messbilder mit 32 Schritten. Der Kampf
in Beaumont-Hamel lief an Graben B von Schritt 582 bis 614, in Pozières
an Graben C von 569 bis 601. Bei der Fahrt schwenkte die Kamera zweimal
um zwei Felder nach links und rechts. Die Obergrenze war 60 FPS.
Die Zeitläufe enthalten weder Profiler noch Bildaufnahmen.

## Vergleich mit dem 30-Prozent-Ziel

Die [Einzelmessungen](Renderer-97.csv) enthalten die Startreihenfolge,
die Bildabstände und den Speicher. Die CPU-Zeit zählt alle Threads,
die GPU-Zeit nur das Spielfenster. Beide sind in Millisekunden pro Bild
angegeben und überlappen sich. Das Ziel aus
[#97](https://github.com/dr-dimitri/redoubt/issues/97) ist jeweils
70 % des Medians der [Referenzläufe mit `1d3c453`](Gefecht-97.csv)
bei gleicher Kamerabewegung. Diese Referenz stammt aus der vorigen Serie
auf demselben Gerät. Der Vergleich mit den ursprünglich in #97 genannten
festen Grenzwerten 5,307 / 9,842 ms und 5,249 / 9,227 ms führt zum
gleichen Ergebnis.

**Das Ziel bleibt auf beiden Karten offen.** Die Tabellen zeigen pro
Stand und Szene den Median aus fünf Läufen. Negative Änderungen bedeuten
kürzere Zeiten. Die letzte Spalte gibt an, wie viel der Fork noch
einsparen müsste.

- Die erste Serie (`end` und `extra`, 60 Läufe) verglich #105, HUD und
  einen ersten Versuch mit sechs logischen Punkten Rand (`Alle 6 Pt`).
  Sie liefert die Werte für #105. Gegenüber #105 änderten sich die Mediane
  mit der neuen Oberfläche in dieser Serie um −1,0 bis +0,4 % auf der CPU
  und −0,1 bis +0,2 % auf der GPU.
- Die zweite Serie (`rand`, 40 Läufe) verglich die endgültigen Exporte
  HUD und Fork (`Alle`) unmittelbar nacheinander in wechselnder Reihenfolge.
  Sie liefert die Werte für HUD und Fork. Beide enthalten die Korrektur
  beim Laden der Geländenetze. Der Fork spart mit 21 physischen Pixeln
  Filterrand 24,7 % der Fläche des opaken Durchgangs aus.

| Szene | Zeit | #97 | #105 | HUD | Fork | HUD ggü. #97 | Fork ggü. #97 | Rest in ms |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Beaumont-Hamel fest | CPU | 7,490 | 7,459 | 7,536 | 7,474 | +0,6 % | −0,2 % | 2,231 |
| Beaumont-Hamel fest | GPU | 14,097 | 13,680 | 13,694 | 12,291 | −2,9 % | −12,8 % | 2,424 |
| Beaumont-Hamel Fahrt | CPU | 7,529 | 7,323 | 7,340 | 7,558 | −2,5 % | +0,4 % | 2,287 |
| Beaumont-Hamel Fahrt | GPU | 14,032 | 14,220 | 14,219 | 12,631 | +1,3 % | −10,0 % | 2,808 |
| Pozières fest | CPU | 7,395 | 7,518 | 7,585 | 7,737 | +2,6 % | +4,6 % | 2,560 |
| Pozières fest | GPU | 13,153 | 12,858 | 12,890 | 11,836 | −2,0 % | −10,0 % | 2,629 |
| Pozières Fahrt | CPU | 7,603 | 7,135 | 7,254 | 7,533 | −4,6 % | −0,9 % | 2,211 |
| Pozières Fahrt | GPU | 13,223 | 13,357 | 13,366 | 12,068 | +1,1 % | −8,7 % | 2,812 |

Im direkten Vergleich mit HUD sank die GPU-Zeit im endgültigen Fork
in allen 20 Paaren. Bei fester Kamera betrug die Ersparnis 10,2 % und
8,2 %, bei den Fahrten 11,2 % und 9,7 %. Die CPU-Zeit sank in neun
Paaren. Beim Schwenken stieg ihr Median in Beaumont-Hamel um 3,0 %
und in Pozières um 3,8 %. Im ersten Versuch mit sechs Punkten Rand
sank die GPU-Zeit gegenüber #105 ebenfalls in allen 20 Paaren. Wegen
der im Bildtest gefundenen Randabweichungen wurde dieser Ausschnitt
verworfen.

| Szene | CPU-Spannweite #105 → HUD → Fork | GPU-Spannweite #105 → HUD → Fork |
|---|---|---|
| Beaumont-Hamel fest | 4,510–7,679 → 4,972–8,425 → 5,547–8,323 | 13,658–13,846 → 13,662–13,974 → 12,136–12,341 |
| Beaumont-Hamel Fahrt | 6,848–7,417 → 7,100–7,550 → 6,293–7,692 | 14,156–14,546 → 14,135–14,537 → 12,585–12,665 |
| Pozières fest | 4,047–8,037 → 7,230–8,287 → 6,618–8,028 | 12,803–12,924 → 12,784–13,015 → 11,714–12,186 |
| Pozières Fahrt | 6,846–7,296 → 7,126–7,865 → 7,172–8,045 | 13,324–13,417 → 13,311–13,629 → 11,950–12,145 |

## Bildabstände und Speicher

Die 100 Hauptläufe erreichten durchschnittlich 59,97 bis 60,08 FPS. In 73 Fällen
war vor dem Vorlauf ein erneuter Vollbildwechsel nötig (`retry`).
Die Prüfung bestätigte bei allen Läufen durchgehend 3456 × 2168 während
des Gefechts. Die folgenden Werte stehen jeweils für **#105 → HUD → Fork**.
P95 und P99 beziehen sich auf die tatsächlichen Bildabstände in ms.
Der Schrittwert berücksichtigt nur die 32 Bilder mit Simulationsschritt.
Die Bytes zählen verwaltete Anfragen des Hauptthreads pro Bild. RSS ist
der residente Prozessspeicher am Ende des Messintervalls in MiB.

| Szene | P95 | P99 | P95 mit Schritt | Bytes pro Bild | RSS |
|---|---|---|---|---|---|
| Beaumont-Hamel fest | 17,35 → 17,27 → 17,33 | 17,61 → 20,74 → 18,56 | 17,29 → 21,40 → 20,68 | 13591 → 13116 → 13659 | 874 → 873 → 862 |
| Beaumont-Hamel Fahrt | 17,39 → 17,05 → 16,97 | 20,75 → 17,74 → 17,50 | 21,29 → 20,79 → 17,53 | 26451 → 25980 → 26518 | 877 → 877 → 865 |
| Pozières fest | 17,29 → 17,29 → 17,28 | 17,47 → 17,59 → 18,26 | 17,31 → 18,32 → 20,52 | 15133 → 14942 → 15485 | 864 → 867 → 854 |
| Pozières Fahrt | 16,89 → 17,38 → 17,36 | 17,56 → 19,54 → 17,59 | 17,64 → 20,00 → 17,68 | 25245 → 25065 → 25598 | 867 → 866 → 850 |

Trotz 60 FPS im Mittel überschritten einzelne Bilder das Budget von
16,67 ms. In Beaumont-Hamel bei fester Kamera lag P99 mit dem offiziellen
Export bei 20,74 ms gegenüber 17,61 ms in #105. In der ersten Serie waren
es 17,97 ms. Bei den Fahrten schnitt der Fork bei P99 besser ab als HUD.
Die schwankenden CPU-Werte und der Aufwand für den Eigenbau sprechen
gegen einen Wechsel des Standardexports. Die Spieländerungen sparen auf
allen vier Strecken verwaltete Speicheranforderungen. Der zusätzliche
Aufruf des Compositors im Versuch kostet rund 540 Bytes pro Bild.

## Zeichenlisten

Die [Canvas-Messungen](Canvas-104.csv) sind unabhängig vom Zeitvergleich.
Für die Diagnose vor der Bündelung lief der Spielstand aus #105 mit
ergänzten Zählern pro Modus und Karte zweimal in umgekehrter Reihenfolge.
Die Tabelle zeigt das Mittel der beiden Laufwerte. `drawCpu` umfasst
die C#-Zeichenfunktionen einschließlich synchroner Godot-Aufrufe.
Diese Zeit ist in Hauptthread und Prozess enthalten. Die letzten drei
Zeitspalten sind Millisekunden pro Bild.

| Karte | Zeichenliste | Aufrufe der C#-Ebenen in 480 Bildern | 2D pro Bild | 3D sichtbar | Zeichenfunktionen | Hauptthread | Prozess |
|---|---|---:|---:|---:|---:|---:|---:|
| Beaumont-Hamel | Immer neu | 5760 | 526,9 | 129,5 | 2,553 | 4,741 | 7,098 |
| Beaumont-Hamel | Regulär | 1192 | 526,9 | 129,5 | 0,656 | 3,049 | 5,043 |
| Beaumont-Hamel | Statisch | 0 | 550,0 | 129,5 | 0 | 3,421 | 5,774 |
| Beaumont-Hamel | Leer | 0 | 0 | 129,5 | 0 | 1,621 | 3,604 |
| Pozières | Immer neu | 5760 | 457,8 | 95,5 | 2,703 | 4,950 | 7,646 |
| Pozières | Regulär | 1192 | 457,8 | 95,5 | 0,608 | 3,611 | 6,238 |
| Pozières | Statisch | 0 | 409,0 | 95,5 | 0 | 3,022 | 5,519 |
| Pozières | Leer | 0 | 0 | 95,5 | 0 | 3,897 | 6,915 |

Die statische Liste hält den Inhalt am Ende des Vorlaufs fest.
Eine leere Liste entfernt auch die Sichtmaske. Beides dient allein
der Diagnose. Die sichtbare 3D-Arbeit blieb in allen vier Fällen gleich.
Das reguläre Wiederverwenden der Listen spart gegenüber dem kompletten
Neuaufbau rund zwei Millisekunden pro Bild in den Zeichenfunktionen.
Dieser Vorteil war bereits in #105 enthalten.

Die neuen Zeichenlisten reduzieren im offiziellen Export die 2D-Aufrufe
in Beaumont-Hamel von 526,9 auf 431,6 (−18,1 %) und in Pozières von
457,8 auf 388,4 (−15,2 %). Der Fork mit verbundenen Linien kommt auf
311,6 und 277,7. Die Zahl der sichtbaren 3D-Aufrufe bleibt gleich.
Ein Diagnoselauf mit neun unerwarteten Zeichenfunktionen bei eingefrorener
Liste wurde verworfen und wiederholt.

Die folgenden Werte stammen aus je einem separaten Lauf mit Zählern im
[Renderer](Renderer.md#vergleich-wiederholen). `frueh` zeigt den Stand vor
der Bündelung mit Ausschnitt und kompakter SSAO, `profil` den neuen Stand
ohne und mit allen drei Optionen. Die ersten drei Zahlenspalten zählen
die häufigsten Ursachen neuer Gruppen pro Bild. Hinzu kommen eine erste
Gruppe und ein Materialwechsel. Die letzten beiden Spalten sind verstrichene
Mikrosekunden in Godot pro Bild, einschließlich möglicher Wartezeiten.

| Karte | Stand | Polygon | Befehlstyp | Textur | Aufzeichnen | Ausgeben |
|---|---|---:|---:|---:|---:|---:|
| Beaumont-Hamel | Vorher | 260,7 | 144,3 | 119,9 | 157 | 160 |
| Beaumont-Hamel | HUD | 231,8 | 111,5 | 86,2 | 158 | 148 |
| Beaumont-Hamel | Alle | 111,9 | 111,5 | 86,2 | 157 | 129 |
| Pozières | Vorher | 214,7 | 120,5 | 120,6 | 151 | 155 |
| Pozières | HUD | 204,1 | 95,7 | 86,6 | 160 | 153 |
| Pozières | Alle | 93,4 | 95,7 | 86,6 | 135 | 98 |

Nach dem Verbinden der Linien bleiben höchstens 26,4 bzw. 21,0 direkt
benachbarte Polygone mit gleichem Grundzustand pro Bild übrig. Für eine
weitere Zusammenfassung über Befehlsgrenzen hinweg oder einen zusätzlichen
Texturspeicher ist der mögliche Gewinn zu klein. Die zwischen 0,23 und
0,31 ms gemessene Verarbeitung beider Schleifen erklärt allein keinen
großen Anteil der Prozesszeit. Auch die deutlich geringere Zahl von
Zeichenaufrufen brachte keinen belastbaren CPU-Gewinn.

## Einzelversuche und GPU-Profil

Je zwei weitere Läufe bei fester Kamera grenzen die Beiträge ein
(`single`). Alle enthalten dieselbe neue Oberfläche. Der unveränderte
Eigenbau und der Fork verwenden dieselben ARM64-Bauoptionen. Die zweite
Serie begann in umgekehrter Reihenfolge. Die Läufe mit korrigiertem
Ausschnitt wurden anschließend auf beiden Karten wiederholt. Angegeben
ist das Mittel der beiden Laufwerte je Karte in ms pro Bild, jeweils
**Beaumont-Hamel / Pozières**. Die kleine Stichprobe dient der Diagnose.
Für den Gesamtgewinn zählt die gemeinsame Messung oben.

| Eigenbau | CPU | GPU | P99 | RSS in MiB |
|---|---:|---:|---:|---:|
| Godot 4.8 unverändert | 8,134 / 7,939 | 13,681 / 12,768 | 19,22 / 17,49 | 857 / 849 |
| Fork, alles aus | 7,233 / 7,632 | 13,861 / 12,862 | 20,22 / 18,36 | 869 / 850 |
| Nur Ausschnitt | 5,845 / 7,364 | 12,727 / 12,060 | 19,77 / 17,95 | 871 / 851 |
| Nur kompakte SSAO | 7,758 / 7,766 | 13,290 / 12,472 | 18,79 / 17,45 | 864 / 859 |
| Nur verbundene Linien | 6,248 / 8,166 | 13,756 / 12,959 | 20,20 / 17,61 | 862 / 851 |

Das Aussparen der verdeckten Fläche im opaken Durchgang hatte den
größten Effekt. Die kompakte SSAO sparte in beiden Szenen ebenfalls
GPU-Zeit. Die Wirkung der Linien auf die CPU wechselte je nach Karte
das Vorzeichen.

Separate Profile mit `--gpu-profile -- --ssao-profile` trennen die
SSAO-Arbeit in drei Schritte. Die Tabelle zeigt den Median der letzten
fünf Profilausgaben eines Laufs in ms pro Bild. Die zusätzlichen
Zeitstempel und getrennten Befehlslisten kosten selbst Zeit.

| Karte | Fork | Gather | Blur | Interleave | Opak | Tiefenvorlauf |
|---|---|---:|---:|---:|---:|---:|
| Beaumont-Hamel | Aus | 0,703 | 0,102 | 0,336 | 7,419 | 1,589 |
| Beaumont-Hamel | Alle | 0,708 | 0,102 | 0,032 | 6,123 | 1,591 |
| Pozières | Aus | 0,707 | 0,102 | 0,335 | 6,835 | 1,775 |
| Pozières | Alle | 0,708 | 0,100 | 0,031 | 5,865 | 1,460 |

Bei 2880 × 1800 im Fenster (`fenster`, je ein Lauf) änderte sich die
GPU-Zeit vom offiziellen Export zum Fork in Beaumont-Hamel von 11,229
auf 10,195 ms, in Pozières von 11,179 auf 11,108 ms. Die CPU benötigte
7,049 → 6,140 und 7,060 → 6,394 ms. Wegen der Einzelmessung und der
kleinen GPU-Differenz in Pozières lässt sich der Gewinn bei nativer
Auflösung nicht auf alle Fenstergrößen übertragen.

## Bildvergleich und Bedienung

Für den [Bildtest](Renderer.md#vergleich-wiederholen) liefen beide Karten
in nativer Auflösung mit eingefrorener Spiel- und Shader-Zeit. Pro Karte
und Variante entstanden fünf Paare mit und ohne Kameraoptionen. Die
Linienoption blieb innerhalb eines Paares gleich.

- Mit sechs logischen Punkten Reserve unterschieden sich am Rand von
  Pozières noch 50 Pixel um mehr als eine Farbstufe. Die Ursache war die
  Suche von FXAA entlang langer Kanten. Mit 21 physischen Pixeln Reserve
  waren die zehn Paare für den Ausschnitt allein zunächst bytegleich.
  Im abschließenden Test nach der Änderung am Laden der Netze unterschieden
  sich neun Paare gar nicht und im Gefechtsbild von Beaumont-Hamel genau
  ein Pixel (366, 1646) um eine Stufe je Kanal. Geprüft wurden Gefecht,
  Auswahl, eingeklappte Leiste, Pause und SSAO-Ansicht. Einen Lauf mit
  verschobener Kamera hat der Test verworfen. Er wurde wiederholt.
- Mit zusätzlicher kompakter SSAO wich die SSAO-Ansicht höchstens um
  eine von 255 Stufen ab. Im fertigen Gefechtsbild betrug die mittlere
  absolute Abweichung je Farbkanal 0,00254 bzw. 0,00231 Stufen. Einzelne
  Kanten wichen um bis zu 73 bzw. 57 Stufen ab. Mehr als vier Stufen
  betrafen 0,00396 % bzw. 0,00386 % der Kanalwerte. Es waren keine Lücken
  oder versetzten Schatten erkennbar. Die Bilder sind nicht pixelgleich.
- Auf beiden Karten wechselte der SSAO-Puffer bei 2049 × 1201 Pixeln
  korrekt von 513 × 301 auf volle Größe, zurück und wieder auf volle
  Größe beim Wechsel von Low auf Medium, Low und Widerruf der Anforderung.
- Bei getrennten Starts können sich Wind, Wolken und Gewässer unterscheiden.
  Geprüft wurden Zoom 2, 5, 10 und Übersicht. Kopfzeile, Listenbereich und
  untere Leiste stimmten im Frontbild des offiziellen Exports mit #105
  pixelgenau überein. Pro Karte und Export erfasste `--zoomfahrt` je 17
  Bilder mit Zoom, Schwenk und Drehung an den Übergängen 3,8, 10 und 25.
  Die Bildänderung am Wechsel lag jeweils höchstens 2 % vom Median der
  zugehörigen Fahrt entfernt.

Bei der ersten Abnahme meldete Godot beim erneuten Auslesen von
`MeshInstance3D.Mesh` in `BuildRelief` einmal `Handle is not initialized`.
Die Eingabeprüfungen liefen trotzdem bis zum Ende. Die Geländeerstellung
reicht die Netze jetzt direkt an die Reliefdarstellung weiter. Beide
Exporte bestanden anschließend `--anzeigetest`, `--bedienung --klein`,
`--sommetest --klein` und `--abnahme --macbook --kompakt` ohne Fehler. Die
Kameratests für beide Seiten und Karten ergaben gleiche Maus-, Trackpad-
und Zoomwerte. Geprüft wurden auch die Treffpunkte nach F11, das
Randscrollen vor und nach Klick und Zoom, die taktische Karte, die
Schlachtfeldansicht und die Rückkehr aus dem Leerlauf.

Der reguläre Export bestand außerdem die Grabenprüfung und den
Leerlauftest. Die ruhende Kamera am Hauptquartier
erreichte auf beiden Karten 5,0 FPS bei 20 Schritten in fünf Sekunden.
In Beaumont-Hamel liefen Übersicht und Pause beim ersten Mal mit 12,0
und 14,4 FPS. Bei der Wiederholung waren es wie in Pozières 5,0 und
2,0 FPS. Die Ursache des einmalig höheren Werts blieb offen.
In der freien Übung mit bewegten Trupps erreichten die Übersichten
60,0 und 60,1 FPS, in der Pause jeweils 2,0 FPS ohne Simulationsschritt.

# Rechenzeit im laufenden Gefecht · 17. Dezember 2026

Für [#97](https://github.com/dr-dimitri/redoubt/issues/97) liefen der
Ausgangsstand `1d3c453` und der gemeinsame Stand von #100, #103 und #99
abwechselnd als signierte macOS-Exporte auf einem Apple M2 Pro. Für die
Referenz wurde nur der Fronttest um Kamerafahrt und Allokationsmessung
ergänzt. Beide verwenden Godot 4.8 .NET, Metal 4, Forward+,
3456 × 2168 Pixel, 3D-Faktor 1, FXAA, SSAO und Sonnenschatten.

## Gefecht bei fester Kamera

[Fronttest](Erweiterungen.md#bildzeiten-vergleichen) mit Startwert 1916,
klassischem Gegner, Zoom 10 und 46 Bodentrupps zu Beginn. Nach 55 Bildern
Vorlauf folgten jeweils 480 Bilder mit 32 Simulationsschritten. In
Beaumont-Hamel war Graben B umkämpft, Schritte 582 bis 614 mit bis zu
11 sichtbaren Trupps. In Pozières war es Graben C, Schritte 569 bis 601
mit bis zu 12 sichtbaren Trupps. Die Bildrate war auf 60 FPS begrenzt.

Jeder Lauf liefert eine mittlere Zeit in ms pro Bild. Die Tabelle zeigt
Median und Spannweite aus fünf Läufen je Stand und Karte. Für das Ziel
zählt pro Karte und Messgröße das 0,7-Fache des neu gemessenen Ausgangswerts.
Die Zeiten aller CPU-Threads und die von Godot gemessene GPU-Zeit des
Spielfensters überlappen sich. Sie geben keinen Verbrauch in Watt an.
Die [36 Einzelmessungen](Gefecht-97.csv)
enthalten auch Kamerafahrt und Fenster. Die Spalte `pan` kennzeichnet die Fahrt.

| Karte | Zeit | Vorher → nachher | Änderung | Ziel | Noch einzusparen | Spannweite vorher → nachher |
|---|---|---:|---:|---:|---:|---|
| Beaumont-Hamel | CPU | 7,490 → 7,286 | −2,7 % | 5,243 | 2,043 | 6,957–7,533 → 5,587–7,532 |
| Beaumont-Hamel | GPU | 14,097 → 13,729 | −2,6 % | 9,868 | 3,861 | 13,981–14,229 → 13,672–13,967 |
| Pozières | CPU | 7,395 → 7,139 | −3,5 % | 5,177 | 1,963 | 6,914–7,651 → 6,761–7,444 |
| Pozières | GPU | 13,153 → 12,828 | −2,5 % | 9,207 | 3,622 | 13,086–13,199 → 12,766–13,042 |

Die folgenden Perzentile beziehen sich auf die tatsächlichen Bildabstände.
Die letzte Zeitspalte berücksichtigt nur die 32 Bilder mit Simulationsschritt.
Die Bytes zählen die verwalteten Speicheranforderungen des Hauptthreads
pro Bild im gesamten Messintervall.

| Karte | P95 ms | P99 ms | P95 mit Schritt ms | Bytes je Bild | Änderung |
|---|---:|---:|---:|---:|---:|
| Beaumont-Hamel | 16,76 → 17,56 | 16,88 → 19,73 | 17,33 → 20,69 | 52928 → 13592 | −74,3 % |
| Pozières | 16,75 → 18,83 | 17,23 → 19,67 | 17,34 → 22,42 | 51501 → 15141 | −70,6 % |

Beide Karten erreichen im Median 60,0 FPS. Die GPU-Zeit sank in allen
zehn Messpaaren. Die CPU-Zeit sank in drei von fünf Paaren in
Beaumont-Hamel und vier von fünf in Pozières. Ihre Spannweiten überlappen
sich. Der Hauptthread fordert deutlich weniger Speicher an, während
die Prozesszeit nur wenig sinkt. Die längeren Bildabstände bei den
langsamsten Bildern, besonders bei Simulationsschritten, bleiben ein Nachteil.
Das Ziel von je 30 % ist auf beiden Karten offen.

## Kamerafahrt und Fenster

Bei der Kamerafahrt schwenkte die Kamera in derselben Szene zweimal um zwei Felder
nach links und rechts. Die GPU-Zeit stieg im Median, obwohl die CPU-Zeit
sank. Die Einsparung bei fester Kamera lässt sich deshalb nicht auf
andauerndes Schwenken übertragen. Die folgende Tabelle zeigt die Mediane aus
drei Läufen je Stand und Karte in ms pro Bild.

| Karte | CPU | Änderung | GPU | Änderung | P95 | P99 | P95 mit Schritt |
|---|---:|---:|---:|---:|---:|---:|---:|
| Beaumont-Hamel | 7,529 → 7,308 | −2,9 % | 14,032 → 14,214 | +1,3 % | 17,00 → 17,10 | 17,16 → 19,49 | 17,73 → 20,01 |
| Pozières | 7,603 → 7,062 | −7,1 % | 13,223 → 13,634 | +3,1 % | 16,75 → 17,05 | 17,21 → 17,75 | 17,79 → 17,31 |

In einer separaten Messkopie wurde bei identischer Kamerafahrt und
festgehaltenem Spielstand zwischen aktuellem und altem Bodenshader
gewechselt. Drei Abschnitte mit je 180 Bildern pro Variante ergaben im
Median 14,394 bzw. 14,008 ms GPU-Zeit in Beaumont-Hamel und 13,173 bzw.
13,289 ms in Pozières. Der Wechsel zum alten Shader brachte also nur
in Beaumont-Hamel einen Vorteil. Das Spiel behält einen gemeinsamen
Shader mit direkter Berechnung während des Schwenkens.

Im Fenster mit 2880 × 1800 bei fester Kamera ergab je ein Kontrollpaar
in Beaumont-Hamel 7,374 → 6,557 ms CPU und 11,392 → 11,352 ms GPU.
Für Pozières waren es 7,121 → 6,365 ms CPU und 10,751 → 10,679 ms GPU.

## Anzeige und Gelände

Der separate `--hudtest` zählt die Neuzeichnungen und die pro Ebene
in den C#-Zeichenaufrufen angeforderten Bytes über die gesamten 480 Bilder.
Die Anzahl der Aufrufe war auf beiden Karten gleich.

| Ebene | Aufrufe | Bytes Beaumont-Hamel | Bytes Pozières |
|---|---:|---:|---:|
| Aufteilung und Sichttextur | 32 | 21504 | 24200 |
| Stellungen | 32 | 103168 | 89088 |
| Trupps | 480 | 869696 | 742672 |
| Ziele | 32 | 221656 | 147920 |
| Effekte | 480 | 194176 | 195072 |
| Kopfzeile | 32 | 37280 | 39360 |
| Gruppen | 32 | 292944 | 306768 |
| Befehle, Minikartengrund und Dialoge | je 0 | 0 | 0 |
| Minikartenzeichen | 32 | 48640 | 48640 |
| Hinweise | 32 | 28160 | 28984 |
| Baukarten | 8 | 2688 | 2688 |

Das Sichtnetz blieb im gesamten Messintervall erhalten. Der Sichttest
vergleicht jedes Feld mit `BattleView.Visible`, auch bei leerer Karte,
Bunkerwechsel, Flugzeugstart und mehrfeldrigen Gebäuden am Kartenrand.

Der Boden verwendet bei ruhender Kamera eine zusätzliche Textur mit
rund 57 MiB Nutzdaten und vier zusätzliche Bytes je Geländepunkt.
Die Textur entsteht zur Laufzeit ohne zusätzliche Importdateien. Bewegung,
MSAA und überlappende Flächen mit abweichender Höhe verwenden die direkte
Berechnung. Wetter, Spuren, Einschläge und Wasser bleiben beweglich.

Mit `--gpu-profile` lag die Zeit im Tiefen- und Normalendurchgang in
Beaumont-Hamel bei 2,273 → 1,588 ms, in Pozières bei 2,082 → 1,443 ms.
Der Farbdurchgang für deckende Flächen stieg von 7,143 auf 7,362 ms bzw.
von 6,622 auf 6,831 ms. Das sind die Mediane der letzten sechs Ausgaben
je eines gesonderten Profillaufs. Die Einsparung eines einzelnen
Durchgangs lässt sich nicht auf das gesamte Bild übertragen.

## Bildvergleich und Tests

Die Vergleichsbilder entstanden mit `--fixed-fps 60 --disable-vsync`
außerhalb der Zeitmessungen. In den Frontbildern stimmen die obere und
untere Leiste einschließlich Minikarte pixelgenau überein. Die mittlere
absolute Abweichung im Gesamtbild beträgt je RGB-Kanal 0,60 in
Beaumont-Hamel und 0,30 in Pozières auf der Skala von 0 bis 255.
Die Bilder sind nicht identisch. Bei Zoom 2, 5, 10 und in der Übersicht
waren keine neuen Kachelnähte oder unschärferen Texturen erkennbar.
Geprüft wurden auch Grabenkanten, Geländeübergänge im Nebel, Spuren,
Pfützen und Schatten. Die Zoomfahrten über 3,8, 10 und 25 zeigten
auf beiden Karten keine auffälligen Sprünge. Der quadratische Mittelwert
der Pixeldifferenz beim Wechsel lag jeweils höchstens 2 % über dem
Median der benachbarten Bildpaare.

Bei einer Aufnahme in Pozières blieb der Vollbildwechsel zunächst
unvollständig. Die Wiederholung lieferte das erwartete Format. Alle
Zeitmessungen liefen ohne Bildaufnahmen.

Bestanden haben `./pruefen.sh`, die acht Tests für `docs/front.py`, Export
und Signaturprüfung, `--anzeigetest`, `--bedienung --klein`,
`--sommetest --klein` und `--abnahme --macbook --kompakt`. Die Tests
umfassen unter anderem F3, F11, taktische Karte, Minikartensprung,
Befehle, Ausbildung, Pause und Neustart. Die Geländetests liefen mit
und ohne `--graeben`. Im Leerlauf am HQ blieben beide Karten bei
5,0 FPS und 20 Schritten in fünf Sekunden. In der freien Übung mit
bewegten Trupps erreichten beide Übersichten 60,1 FPS, in der Pause
2,0 FPS und null Schritte.

# Rechenzeit im Leerlauf · 16. Dezember 2026

Der [Leerlauftest](Erweiterungen.md#leistung-im-leerlauf-messen) lief im
signierten macOS-Export auf einem Apple M2 Pro mit Godot 4.8 .NET, Metal 4
und Forward+. Das native Vollbild hatte 3456 × 2168 Pixel, 3D-Faktor 1
und FXAA. Verglichen wurden der Stand `bc9f848` mit der bisherigen
Bildsteuerung und der optimierte Export. Beide verwenden dieselbe Messung,
Startwert 1916 und die regulären Bildgrenzen des jeweiligen Spiels.

Jede Zelle zeigt den Median aus drei Läufen je Stand. Pro Ansicht folgten
auf eine Sekunde Vorlauf fünf Sekunden Messzeit. Die CPU-Spalte umfasst
alle Threads des Prozesses, die GPU-Spalte die von Godot für das
Spielfenster gemeldete Renderzeit. Die Einsparung bezieht sich jeweils
auf den bisherigen Median. Die Zeiten sind keine Messung der elektrischen
Leistungsaufnahme.

| Karte | Ansicht | Bilder/s | CPU ms/s | CPU gespart | GPU ms/s | GPU gespart |
|---|---|---:|---:|---:|---:|---:|
| Beaumont-Hamel | Menü | 30,0 → 2,0 | 235,9 → 27,2 | 88,5 % | 34,7 → 2,5 | 92,8 % |
| Beaumont-Hamel | HQ-Gefecht · Übersicht | 60,2 → 5,0 | 315,5 → 128,6 | 59,2 % | 716,4 → 81,2 | 88,7 % |
| Beaumont-Hamel | HQ-Gefecht · HQ | 60,0 → 5,0 | 320,3 → 101,1 | 68,4 % | 764,8 → 83,9 | 89,0 % |
| Beaumont-Hamel | HQ-Gefecht · Pause | 12,0 → 2,0 | 98,2 → 36,4 | 62,9 % | 196,5 → 35,8 | 81,8 % |
| Pozières | Menü | 30,0 → 1,8 | 217,1 → 25,7 | 88,2 % | 37,2 → 2,3 | 93,8 % |
| Pozières | HQ-Gefecht · Übersicht | 60,1 → 5,0 | 334,3 → 119,7 | 64,2 % | 723,3 → 78,4 | 89,2 % |
| Pozières | HQ-Gefecht · HQ | 60,0 → 5,0 | 321,9 → 105,6 | 67,2 % | 765,8 → 86,6 | 88,7 % |
| Pozières | HQ-Gefecht · Pause | 12,0 → 2,0 | 100,1 → 40,4 | 59,6 % | 205,4 → 35,5 | 82,7 % |
| Beaumont-Hamel | Freie Übung · Übersicht | 30,0 → 4,0 | 312,7 → 116,3 | 62,8 % | 362,3 → 72,6 | 80,0 % |
| Beaumont-Hamel | Freie Übung · HQ | 30,0 → 4,0 | 280,7 → 79,1 | 71,8 % | 384,9 → 70,5 | 81,7 % |
| Beaumont-Hamel | Freie Übung · Pause | 12,0 → 1,8 | 110,4 → 36,2 | 67,2 % | 205,8 → 36,1 | 82,5 % |
| Pozières | Freie Übung · Übersicht | 30,0 → 4,0 | 298,0 → 118,6 | 60,2 % | 366,3 → 66,3 | 81,9 % |
| Pozières | Freie Übung · HQ | 30,0 → 4,0 | 287,4 → 77,5 | 73,0 % | 390,6 → 71,3 | 81,7 % |
| Pozières | Freie Übung · Pause | 12,0 → 2,0 | 113,7 → 36,2 | 68,2 % | 193,0 → 36,3 | 81,2 % |

Im HQ-Gefecht läuft der Computergegner weiter. In der freien Übung stehen
drei Züge mit zusammen 33 Trupps je Seite. Die Übersicht hat Zoom 58,9
in Beaumont-Hamel und 57,5 in Pozières. HQ und Pause verwenden Zoom 10.
In allen 48 laufenden Messphasen machte die Spieluhr jeweils genau
20 Schritte, in allen 36 Menü- und Pausenmessungen keinen. Im Median
sank die CPU-Zeit je Szene um 59,2 bis 88,5 %, die GPU-Zeit um 80,0 bis
93,8 %. Im ersten optimierten Übungslauf am HQ in Beaumont-Hamel gab
es einen Ausreißer mit 25,2 Bildern/s, 160,4 ms/s CPU und 339,6 ms/s
GPU. Er ist in der Auswertung enthalten. Die beiden Wiederholungen
lieferten jeweils 4,0 Bilder/s.

Während der Aufstellung in der freien Übung erreichten beide Karten in
der Übersicht 60,1 Bilder/s. Bei Zoom 10 am HQ waren es in Beaumont-Hamel
4,8 und in Pozières 60,0 Bilder/s. Der Anzeigetest prüfte die sofortige
Rückkehr zur 60-FPS-Grenze bei Mausbewegung und Kamerasprung sowie die
Reaktion auf sichtbare Truppbewegung ohne Eingabe.

Der separate Fronttest mit `--vergleich` und 46 Trupps zu Beginn lief
ohne Bildgrenze. In jeweils 480 Bildern gab es 32 Simulationsschritte.
Der Median lag in Beaumont-Hamel bei 14,37 ms pro Bild und in Pozières
bei 13,43 ms. Die Aufnahmen bei Zoom 10 und 5 zeigten in beiden Szenen
die Geländeoberflächen, die Einheiten und ihre Markierungen.

# Randbewegung und Artillerieton · 16. Dezember 2026

Die macOS-App bestand `--abnahme` im Fenster mit 1024 × 640 und im
Vollbild mit 3456 × 2168. Auf beiden Seiten in Beaumont-Hamel und Pozières
verschoben die über den Viewport gesendeten Mausbewegungen die Karte
an allen vier Fensterrändern in einer Viertelsekunde um mehr als
60 Bildpunkte der Spieloberfläche. Der Test prüfte auch die diagonale
Bewegung an der unteren rechten Ecke und den Stopp über Minikarte und
Einheitenliste.

Der Bedienungstest `--bedienung --klein` bestand beim Start im Fenster
ohne Bildschirmaufnahmen und beim Start im Vollbild mit Aufnahmen.
Beim Wechsel zu „Nur Ziel 2“ und bei der Rückkehr zur Spielauswahl
wartet der Test, bis Godot die neuen Schaltflächen gezeichnet hat.

In der freien Übung blieb die Artillerie neben den Zugschildern auswählbar.
Bei einem Ziel außerhalb der Sicht spielte die App den Abschuss an der
eigenen Stellung und die Explosion am Einschlagort ab. Der Spielkern
lieferte dafür weder eine zusätzliche Treffermeldung noch sichtbaren Rauch.
Der Tontest prüfte zehn Spuren sowie die Überblendung der Musik.
Alle 58 Tondateien ließen sich aus 30 geprüften Quellen mit identischen
Audiodaten neu erzeugen.

# Befehlsbestätigungen und Bewegungsrufe · 16. Dezember 2026

Die fünf Bestätigungen entsprechen der um 30 Prozent beschleunigten Hörprobe.
„Los, los, los!“ und „Schnell!“ liegen in jeweils drei Aufnahmen mit
ursprünglichem Sprechtempo vor. Beim erneuten Schnitt aus 33 geprüften
Quelldateien stimmten die Audiodaten aller 64 Spielklänge mit den Dateien
im Projekt überein.

Die entpackte macOS-Universal-App bestand den Pakettest mit 16 Starts
sowie die Bedienungs- und Abnahmetests. Im [Tontest](../Game/AudioCheck.cs)
lösten ein direktes Bewegungsziel, Vorrücken und Patrouillieren einen
Bewegungsruf aus. „Stellung halten“ löste eine Bestätigung aus. Ein
ungültiges Ziel blieb stumm. Auch bei rasch folgenden Aufträgen sprach
nur eine Einheit zur selben Zeit. Die Wiedergabe startete am Ort der
Einheit mit dem Tonhöhenfaktor 1.

Das [Tonmenü](Spielhandbuch.md#ton-und-lautstärke) zeigte bei 1024 × 640
alle zwölf Spuren. Der Test prüfte das getrennte Abschalten und Speichern
der beiden Stimmenregler und die Übernahme eines stummgeschalteten
älteren Profils. Vier Durchläufe je Gruppe blieben ohne unmittelbare
Wiederholung derselben Aufnahme.

# Räumlicher Ton · 16. Dezember 2026

Die Messung verwendet den Stereoausgang der entpackten macOS-App auf
dem Apple M2 Pro. Der Test in [AudioCheck.cs](../Game/AudioCheck.cs)
spielte dieselbe Aufnahme an derselben Stelle auf der Karte ab und
maß pro Durchlauf rund 320 Millisekunden. Die Werte zeigen den Effektivwert
jedes Kanals bezogen auf die Vollaussteuerung.

| Lage im Bild | Links | Rechts |
| --- | ---: | ---: |
| Rechts | 0,0282 | 0,0729 |
| Nach 180 Grad Drehung links | 0,0699 | 0,0271 |

In der Draufsicht fiel der gemeinsame Pegel beim Herauszoomen von
0,0742 auf 0,0301. Beim Halbieren des Reglers blieb der Pegel innerhalb
der Prüftoleranz von 39 bis 61 Prozent des Ausgangswerts. Die Prüfung
erfasst den Spielton vor der Ausgabe am Gerät. Lautsprecher und
Raumakustik beeinflussen den persönlichen Höreindruck.

Die Prüfungen erfassten außerdem zwei gleichzeitige Quellen, getrennte
Schalter für Schritte und Ausrüstung, Stummschalten, Pause, Fortsetzen
und das Überblenden von Wind. Der damalige Test im Tonmenü prüfte elf Spuren
und die Übernahme älterer Einstellungen. Alle 57 Tondateien waren
verschieden. Vier vollständige Durchläufe je Aufnahmegruppe blieben
ohne direkte Wiederholung. Die [Aufnahmeanleitung](Erweiterungen.md#räumliche-wiedergabe)
beschreibt die optionale Stereo-Hörprobe.

# Die Somme, Wechselnde Front und Bedienung · 16. Dezember 2026

Der Test lief mit Godot 4.8 .NET, Metal und Forward+ auf einem Apple
M2 Pro. Die entpackte macOS-App enthält die Versionen für arm64 und
x86_64. Die Signaturprüfung war vor und nach dem Verpacken erfolgreich.
Die Spieltests liefen auf Apple Silicon.

| Prüfung | Beobachtung |
| --- | --- |
| `./pruefen.sh` | Der Spielkern schloss alle fünf Missionen auf beiden Seiten auf Leicht ab. Die Wegzeit stimmte auf beiden Gefechtskarten beim ersten Eintreffen mit der Vorschau überein. Bei einem Gleichstand blieb die Runde ohne Punkt. |
| `--pakettest` | Alle 16 Kombinationen aus Spielweise und Karte starteten aus dem entpackten ZIP. |
| `--sommetest` | Die automatisierte Bedienung im Spielfenster erreichte 13 von 15 Sternen. Freischalten, Weiterspielen und erneutes Laden des Fortschritts gelangen. |
| `--bedienung` und `--sommetest` | Klick, Umschalt-Klick und Doppelklick auf Zugschilder funktionierten. Der Kartensprung erhielt Auswahl und Zoom. Ohne Klick blieb der Ausschnitt unverändert. |
| `--abnahme` und `--spiele` | 24 Gefechte und 18 Übungsspiele bestanden die bisherigen Prüfungen. |

Der erste Tontest vor dem Einbau des Raumklangs prüfte die damals zehn
Schalter, ihre Regler, das Probehören, den Gesamtregler und das Speichern. Nach dem Schließen des
Tonfensters lief eine aktive Partie weiter und eine pausierte blieb
stehen. Der Durchlauf im Spiel nutzte den Ersatzton für Befehle.
Eine separate Probe mit `SoundBank` auf demselben Mac bestätigte den
Start und das Ende der deutschen Sprachausgabe bei 20 Prozent Pegel.
Bei abgeschalteter Befehlsbestätigung startete keine Ausgabe.

Die [Prüfbefehle](Erweiterungen.md) lassen sich mit einem neuen Export
wiederholen. Die Ergebnisse stammen aus automatisierten Partien. Wie
sich Schwierigkeit und Klangmischung für Spieler anfühlen, bleibt offen.

# Spielbuild und Tests · 15. Dezember 2026

Auf einem Apple M2 Pro mit zwölf CPU-Kernen unter macOS 27.2.1
und .NET SDK 10.0.405 dauerte der gewöhnliche Lauf mit
`./pruefen.sh` rund 4,5 Sekunden. Die Tabelle zeigt den Median aus
je drei Läufen in Sekunden.

| Ausgangslage | Bisher | Neu | Zeit gespart |
| --- | ---: | ---: | ---: |
| Ohne Änderung am Quellcode | 15,47 | 4,53 | 70,7 % |
| Nach `touch Core/Session.cs` | 17,95 | 5,94 | 66,9 % |
| Frisches Quellverzeichnis | 16,97 | 5,18 | 69,5 % |

Die Vergleichsmessung auf `126fdc3` erfasst die verstrichene Zeit
für `dotnet build Game/Redoubt.csproj` und danach drei Aufrufe von
`dotnet run -c Release --project Checks --` mit `1916`, `--uebungsheft`
und `--spiele`. Im frischen Verzeichnis fehlten alle lokalen
Build-Ergebnisse. SDK, Paketcache und Compiler-Dienst standen beiden
Fassungen zur Verfügung. Godot-Import und App-Export sind separat.

Der Standardlauf prüft das Übungsheft bereits. Der gemeinsame Lauf
spart die Wiederholung und führt unabhängige Partien parallel aus.
Die drei Einzelprotokolle stimmen bytegenau mit dem Ausgangsstand
überein. Das kombinierte Protokoll enthält den Übungsheftbericht
einmal und die Erfolgsmeldung nach den Übungsspielen.

# Klassische Zielwahl · 15. Dezember 2026

Der **Computergegner** gewann gegen die bisherige Planung 1.388 von
2.400 Partien. Das sind 188 zusätzliche Siege. Bei den **eigenen Trupps
auf Stufe 4** sank die Wechselrate in der Grabenherrschaft um 42,8 %.
Dabei erreichten im Mittel 16,12 statt 15,74 Trupps je Partie ihr Ziel.

| Untersuchte Seite | Partien je Fassung | Siegquote alt | Siegquote neu | Änderung in Prozentpunkten | 95-%-Intervall |
| --- | ---: | ---: | ---: | ---: | ---: |
| Gegner insgesamt | 2.400 | 50,00 % | 57,83 % | +7,83 | +6,63 bis +9,04 |
| Gegner in Beaumont-Hamel | 1.200 | 50,00 % | 61,75 % | +11,75 | +10,25 bis +13,25 |
| Gegner in Pozières | 1.200 | 50,00 % | 53,92 % | +3,92 | +2,17 bis +5,75 |
| Stufe 4 in der Grabenherrschaft | 1.200 | 38,83 % | 40,83 % | +2,00 | +0,58 bis +3,42 |

Der Gegner gewann in 16 von 24 Gruppen häufiger. Der größte Rückgang
im Abschlusstest betraf Blau in Pozières bei der Grabenherrschaft auf
Normal mit 70 statt 76 Siegen. Gold auf Leicht gewann dort sechs statt
elf Partien. Schon im ersten Vergleich waren es drei statt elf.
Die Wechselrate des Gegners sank insgesamt von 1,55 auf 1,12 je 1.000
freie Truppschritte. Im HQ-Gefecht stieg sie von 0,52 auf 0,61.

Auf Stufe 4 gewannen die eigenen Trupps in der Grabenherrschaft 490
statt 466 Partien. Die Wechselrate sank von 1,93 auf 1,10 je 1.000 freie
Truppschritte. Beide Fassungen hatten dort null Leerlauf.
Der größte Gewinn entfiel auf Blau in Pozières gegen Normal mit
33 statt zwei Siegen. Gold in Beaumont-Hamel gewann gegen Normal
40 statt 37 Partien, gegen Schwer aber nur zehn statt 19.
Alle 1.200 HQ-Verläufe blieben paarweise identisch. Bei zusammengefassten
Spielmodi verändern sich die Leerlaufquoten durch unterschiedliche
Partiedauern. Auf Gold steigen sie je Karte um weniger als 0,04
Prozentpunkte. Die Zahl der Leerlaufschritte bleibt gleich.

Die [Freigabegrenzen für die Netze](KI-Studie.md#zählweise-und-freigabe)
aus #84 werden auch mit diesen Regeln nicht durchgehend erreicht.
Unter anderem liegt die Siegquote des Gegners unter 60 %. Beide
Prüfmodelle bleiben außerhalb des Standardexports.

## Von der Modellbeobachtung zur Regel

Die beiden [Prüfmodelle aus #84](KI-84-Pruefstand.json) bewerteten
je 480 klassische Partien, ohne Befehle zu geben. Bei 1.972 von 2.276
[vermeidbaren Wechseln](KI-Studie.md#zählweise-und-freigabe) des Gegners
und 2.146 von 2.302 auf Stufe 4 bevorzugten sie den bisherigen Abschnitt.
War die bisherige Zone keine Option, wich das Gegnernetz in 2.423 Fällen
von der klassischen Zielzone ab. Davon entfielen 2.279 auf eine eigene
Zone. Auf Stufe 4 wählte das Netz bei allen 9.334 neuen Zuteilungen
dieselbe Zone wie die klassische KI.

Daraus entstanden zwei Regeln für freie Trupps. Sie verfolgen einen
erreichbaren Auftrag länger und dürfen bei ausbleibendem Fortschritt
oder dringendem Bedarf umplanen. Nur der Computergegner prüft bei
neuen Zuteilungen, ob eine eigene Zone schneller erreichbar ist.
Entscheidend ist der Weg zu einem verfügbaren Platz. Die Regeln gelten
auf beiden Karten und Seiten. Das Spiel benötigt dafür keine Gewichte.

Ein erster Vergleich ab 920018 ergab 1.375 statt 1.200 Siege für den
Gegner. Auf Stufe 4 fiel Gold in Beaumont-Hamel bei der Grabenherrschaft
gegen Normal von 40 auf 22 Siege je 100 Partien. Daraufhin verglichen
wir weitere Regeln auf 60 getrennten Validierungswerten ab 940016.
Am besten schnitt für eigene Trupps der Wechsel zu einem noch zu
erobernden Abschnitt ab, sobald der bisherige der eigenen Seite gehört.
Er brachte 292 statt 270 Siege in 720 Partien bei null Leerlauf.
Beim Gegner blieb die bereits geprüfte Variante mit 419 statt 358 Siegen.
In keiner der zwölf Gruppen sank ihre Zahl der Siege um mehr als drei
je 60 Partien.

## Prüfverfahren

Der [Prüflauf](Erweiterungen.md#abgrenzung-zum-ki-training) vergleicht
die Regeln auf 100 weiteren Startwerten von 960018, 960019 bis 960998,
960999. Pro Rolle gibt es 2.400 Paare aus zwei Karten, zwei Spielmodi,
drei Profilen und zwei Seiten. Nur die beobachtete Seite ändert ihre
Zielwahl. Die Gegenseite behält die ursprüngliche Zuteilung. Für die
eigenen Trupps gilt die feste Spieleröffnung auf Stufe 4.
192 Referenzpartien stimmten mit dem Spielkern von `a5295a1` in den
Verlaufsprüfsummen und den verglichenen Zählern überein. Bei erneuter
Ausführung der ersten 384 Partien waren die JSON-Zeilen bytegleich.
Alle 9.600 Partien endeten innerhalb der 14.400 erlaubten Schritte.
65 davon dauerten länger als 15 Spielminuten. Für die Liga gilt eine
eigene, kürzere Grenze.

Die [Tabelle](KI-Regelvergleich.csv) zeigt Siege und Remis je Variante.
Siegquote und Leerlauf sind Prozentwerte. Die Differenz der Siegquoten
und ihre 95-%-Grenzen stehen in Prozentpunkten. Die [Auswertung](../Training/rules.py)
zieht 10.000 gepaarte Stichproben über Startwerte mit Zufallsstart 426.
Alle zugehörigen Partien bleiben zusammen. Wechsel und vermeidbare Wechsel
zählen je 1.000 freie Truppschritte. Ankünfte erfassen je Partie jeden
Trupp, der mindestens einmal sein Ziel erreicht. Die Simulation enthält
keine menschlichen Vergleichspartien.

## Übungen und Schwierigkeit

In der Liga mit den Startwerten 1916–1940 endeten alle 600
Partien innerhalb von 15 Spielminuten. Das höhere Profil gewann in
jeder Paarung die Mehrheit. Im HQ-Gefecht verringert sich der Abstand
zu Leicht. Die alte Vergleichsreihe ließ eine HQ-Partie offen.

| Siege des höheren Profils je 100 | HQ alt | HQ neu | Graben alt | Graben neu |
| --- | ---: | ---: | ---: | ---: |
| Normal gegen Leicht | 88 | 79 | 100 | 100 |
| Schwer gegen Leicht | 93 | 74 | 100 | 100 |
| Schwer gegen Normal | 100 | 99 | 73 | 80 |

Wenn beide Rollen die neuen Regeln verwenden, gewinnt die feste
Spieleröffnung auf Stufe 4 in der Grabenherrschaft 80 von 80 Partien
gegen Leicht, 14 gegen Normal und eine gegen Schwer. Die entsprechende
alte Reihe ergab 80, sieben und vier Siege.

In allen vier Kombinationen aus alter und neuer Zielwahl beider Rollen
blieben die 48 Fälle der Übungsserien 10036–10039 und 11028–11031 lösbar.
Den Wettlauf 10036 gewinnt Blau mit 301 zu 293, Gold mit 300 zu 294.
In der reinen Simulationsvariante 11028 brauchte Gold für die Aufgabe
mit freien Trupps 296,5 statt 102 Sekunden. Allein der neue Gegner
erhöhte die Zeit auf 292,25 Sekunden. Allein die neue Stufe 4 blieb
bei 102 Sekunden.

Im Test der Spielerbefehle auf Stufe 4 bestätigte das Spiel 2.280 von
2.280 Aufträgen bei einzelnen Befehlen an jeden Trupp. Bei Eingriffen
alle 20 Sekunden waren es 1.078 von 1.107. In den übrigen Fällen war
kein Platz in der gewählten Zone frei. Kein bestätigter Auftrag wurde
von der KI überschrieben.

# Kompakte Bedienleisten · 15. Dezember 2026

Die linke Leiste ist jetzt 176 statt 216 Einheiten breit, die untere
130 statt 168 Einheiten hoch. Die Tabelle vergleicht die freie Kartenfläche
in logischen Bildpunkten bei ausgeklappter Liste und ohne Übungszeile.

| macOS-Ausgabe | Spielfeld vorher | Spielfeld jetzt | Flächengewinn | Sichtbare Zeilen vorher → jetzt |
| --- | ---: | ---: | ---: | ---: |
| Fenster 1024 × 640 | 1192 × 650 | 1232 × 688 | 9,4 % | 7 → 11 |
| Vollbild 3456 × 2168 | 1448 × 813 | 1488 × 851 | 7,6 % | 10 → 15 |

Im macOS-Export prüfte `--bedienung` die [35 Bilder](../Game/Workshop/Units.png),
die Klickflächen und den Wechsel mit F11. In beiden Größen bestand
`--abnahme` einschließlich Blättern, Gruppen und [Kaserne](screenshots/spiel/kaserne.png).
Alle 24 Gefechte endeten in beiden Größen mit denselben Ergebnissen.
Im kleinen Fenster bestanden außerdem alle 18 Übungsspiele.

Bei 2880 × 1800, Zoom 10 und anfangs 46 Trupps erreichte der M2 Pro
mit Metal und Forward+ in Beaumont-Hamel 77,2 Bilder/s und in Pozières
98,7 Bilder/s. Die Bildzeiten im 95. Perzentil lagen bei 13,56 und
10,95 ms. Pro Karte lief ein Durchgang mit 480 Bildern und aktiven Zügen.

# Getrennte Zielwahl nach 300.000 Trainingspartien · 15. Dezember 2026

**Beide Rollen bleiben klassisch.** Der [Computergegner](#computergegner-im-abschlusstest)
gewinnt mit der vorab gewählten Kombination 58,625 % der Partien statt
50 %. Er verfehlt die geforderten 60 % und verliert in einer Teilgruppe
sechs Prozentpunkte. Auf [Stufe 4](#freie-eigene-trupps-auf-stufe-4)
sinken die vermeidbaren Wechsel um 95,98 %. Der Leerlauf steigt jedoch
insgesamt und auf Blau auf beiden Karten. Gold verliert in Beaumont-Hamel
3,17 Prozentpunkte bei den Siegen. Kein Prüfmodell gehört zum
Standardexport.

## Training und Auswahl für #84

Der [vor dem Lauf festgelegte Plan](KI-Studie.md) teilt alle Phasen
gleichmäßig zwischen Gegner und freien eigenen Trupps auf. Je Rolle
liefen 5.000 Partien in den Vorversuchen, 25.000 Grundlagenpartien, je 50.000 zur
Spezialisierung und im Selbstspiel sowie 20.000 zur Feinabstimmung.
Die [Blockprüfung](../Training/exam.py) kontrollierte alle 9.406 Blöcke,
einschließlich der Übergänge zwischen Trainingsabschnitten, der
Gewichte, Optimierer, Rollen und Seitenpaare. Sieben Zeitüberschreitungen
im Gegnertraining führten zum Ausschluss von sieben vollständigen
Seitenpaaren. Sie sind in den 300.000 abgeschlossenen Trainingspartien
nicht enthalten.

| Messung | Gegner | Stufe 4 |
| --- | ---: | ---: |
| Trainingspartien | 150.000 | 150.000 |
| Davon Pozières / Grabenmodus / frühe Eröffnung | 74.916 / 74.950 / 75.004 | 74.904 / 74.942 / 75.000 |
| Klassische Gegenseite / Spiegel / Archiv / bisher bester Stand | 33.814 / 40.952 / 36.786 / 38.448 | 33.816 / 40.958 / 36.780 / 38.446 |
| Doppelt gewichtete Partien | 14.580 | 14.588 |
| Zusätzliche Trainingsübungen | 96 | 9.182 |
| Einzelentscheidungen im Training einschließlich Übungen | 78.621.017 | 347.385.930 |
| Validierung in vollständigen Partien | 22.656 | 5.856 |
| Zusätzliche Validierungsübungen | 744 | 744 |
| Blockzeit in Sekunden | 5.027,61 | 5.876,63 |
| Trainingspartien je Sekunde Blockzeit | 29,84 | 25,52 |

Auf dem M2 Pro mit 16 GiB unter macOS 27.2.1 dauerten Training und
reguläre Validierung offline 3 h 14 min 37 s. Während eines Teils
dieser Zeit lief die zusätzliche Gegenprobe parallel. Die Konfiguration
aus [#83](#durchsatz-des-ki-trainings) verwendete acht Arbeiter, 32
Partien je vollem Block und binäre Übergabe an PyTorch 2.6.0 auf der
CPU. Die getrennten Spitzenwerte betrugen 306,2 MiB beim Trainer und
124,7 MiB bei der Simulation. Die Serie belegte rund 1 GiB, die
Gegenprobe zusätzlich 35 MiB. Bei einem gesonderten Test mit 96
Partien unterbrach SIGINT den zweiten Block. Die Fortsetzung mit acht
statt einem Arbeiter verwarf den angefangenen Block. Entscheidungen,
Verläufe, Rückmeldungen, Gewichte und ONNX waren identisch mit dem
durchgehenden Lauf.

### Vergleich der Ansätze

Die [Validierungstabelle](KI-84-Validierung.csv) enthält die Ergebnisse
jedes Versuchs. Je Ansatz wurden 500 ganze Partien trainiert und 96
andere ausgewertet. Die Spalten für die drei Aufgaben zählen je acht
Validierungsversuche. Die vier Zusatzsignale und drei Übungsarten
wurden einzeln zum Netz mit 27 Eingaben und 16 Neuronen hinzugefügt.
Alle Ansätze verwendeten dieselben 250 Seitenpaare. Die Übungsansätze
enthalten jeweils 32 weitere Versuche. Die kleinen Stichproben erlauben
eine Vorauswahl. Kleine Unterschiede sind damit kaum belastbar.

| Ansatz | Gegner, Siege in % | Stufe 4, vermeidbar je 1.000 | Stufe 4, Leerlauf in % | Stufe 4, Ankünfte |
| --- | ---: | ---: | ---: | ---: |
| Schema 1 mit 16 Neuronen | 50,00 | 0,121 | 11,50 | 17,28 |
| Schema 2 mit 16 Neuronen | 53,13 | 0,040 | 11,46 | 17,34 |
| Schema 2 mit 64 und 32 Neuronen | 50,00 | 0,496 | 10,97 | 17,13 |
| Ankunft | 50,00 | 0,036 | 11,44 | 17,38 |
| Längerer Leerlauf | 47,92 | 0,036 | 11,45 | 17,39 |
| Vermeidbarer Wechsel | 51,04 | 0,015 | 11,42 | 17,40 |
| Erfolgloses Festhalten | 48,96 | 0,030 | 11,45 | 17,40 |
| Umweg | 50,00 | 0,015 | 11,43 | 17,43 |
| Wettlauf | 54,17 | 0,015 | 11,42 | 17,40 |
| Freie Trupps aus #58 | 46,88 | 0,015 | 11,42 | 17,40 |

Beim Gegner lagen das kleine Netz mit Verlauf und die Variante mit
Wettlauf nach Abzug der Teilgruppenverluste gleichauf. Der frühere
Versuch mit Verlauf gewann. Auf Stufe 4 gewann der Umweg. Die
Siegquote von Stufe 4 lag in allen zehn Vorversuchen bei 17,71 %.

Die [Rangfolge](KI-Studie.md#rangfolge-auf-der-validierung) erfasst
auch Fehlanreize. Im dritten Abschnitt der Spezialisierung wählte
Stufe 4 immer Abwarten, erreichte kein Ziel und gewann keine der 240
Validierungspartien. Im vierten Selbstspielabschnitt wechselte sie
3,04-mal je 1.000 freie Schritte gegenüber 0,77 klassisch. Beide
Stände schieden aus. Die zweite Feinabstimmung gewann mit 0,022
vermeidbaren Wechseln je 1.000 Schritte und 17,50 Ankünften pro Partie.
Beim Gegner gewann der dritte Selbstspielabschnitt mit 60,42 % Siegen
auf den 240 Validierungspartien.

Die [zusätzliche Validierung](KI-Studie.md#festgelegte-gegnerwahl-nach-der-gegenprobe)
legte für drei Gruppen die klassische Planung fest. In der Gegenprobe
erzielte diese Variante 31 Siege mehr als das reine Netz. Die
[Festlegung beider Kandidaten](KI-84-Pruefstand.json) enthält Kennungen,
Schemata und Prüfsummen vor dem Abschlusstest. Der Git-Stand dafür
ist `072155a`.

## Unabhängiger Abschlusstest für #84

Die 100 neuen Startwerte mit den Resten 18 und 19 zwischen 900018
und 900999 liefen jeweils auf beiden Karten, in beiden Modi, für
alle drei Profile und beide Seiten. Nur eine Seite wechselte die
Planung. Die jeweils andere Seite blieb für die ganze Vergleichsreihe
klassisch oder verwendete durchgehend Block 3.125 aus #30. Alle
28.800 Partien in zwölf Reihen wurden vollständig gespielt. Kein
Ersatzpaar rückte nach. Die Abschlussprüfung dauerte 19 min 43 s und
belegte mit den Einzelprotokollen 4,2 GiB. Bei der Wiederholung
der Auswertung blieben alle sechs CSV- und drei JSON-Dateien bytegleich.
Die 95-%-Intervalle beruhen auf 10.000 gepaarten Bootstrap-Stichproben
über Startwerte. Alle Partien beider Seiten mit demselben Startwert
bleiben in derselben Stichprobe.

Die Tabellen für [den kombinierten Gegner](KI-84-Gegner.csv),
[das reine Gegnernetz](KI-84-Gegnernetz.csv) und [Stufe 4](KI-84-Stufe4.csv)
zeigen alle Einzelgruppen. Die beiden Gegnerauswertungen teilen sich
die drei Kontrollreihen. `Bezug` bezeichnet den Vergleichsplaner.
Die Zeilen für den Kandidaten mit zwei Bezugsgrößen beruhen auf
denselben Partien. `S` und `U` zählen Siege und Unentschieden. `Eigen`
und `Gegen` bezeichnen die verbleibenden HQ-Lebenspunkte bzw. die
Siegpunkte. Daher fehlen sie bei Zusammenfassungen über beide Modi.
`SD` ist die Stichprobenstandardabweichung. `Delta`, `P025` und `P975`
geben Differenz und Intervallgrenzen an. Die Wechselraten beziehen
sich auf 1.000 freie Truppschritte. Abwarten und Festhalten sind
Prozentanteile aller Zielwahlen der untersuchten Seite.

### Computergegner im Abschlusstest

| Planung | Gegenseite | Siege | Unentschieden | Niederlagen | Sekunden ± SD |
| --- | --- | ---: | ---: | ---: | ---: |
| Klassisch | Klassisch | 1.200 | 0 | 1.200 | 333,20 ± 191,81 |
| #30 | Klassisch | 1.359 | 1 | 1.040 | 332,68 ± 189,96 |
| Reines Netz | Klassisch | 1.371 | 4 | 1.025 | 336,32 ± 197,10 |
| Kombiniert | Klassisch | 1.407 | 4 | 989 | 337,42 ± 197,14 |
| Klassisch | #30 | 1.040 | 1 | 1.359 | 332,68 ± 189,96 |
| Reines Netz | #30 | 1.218 | 0 | 1.182 | 309,72 ± 154,77 |
| Kombiniert | #30 | 1.190 | 1 | 1.209 | 310,96 ± 154,43 |

Gegen die klassische KI gewinnt die vorab gewählte Kombination **58,625 %**.
Der Zuwachs beträgt 8,625 Prozentpunkte mit einem 95-%-Intervall von
+7,375 bis +9,917. Gegenüber dem Einsatz des alten Netzes auf derselben
Seite sind es +2,000 Punkte (+0,667 bis +3,375). Das reine neue Netz
erreicht 57,125 % und verbessert die klassische Referenz um 7,125 Punkte
(+5,875 bis +8,375). Der Rückfall gewinnt hier 36 zusätzliche Partien
oder 1,500 Punkte (+0,916 bis +2,125).

Spielt die Gegenseite mit #30, verbessert die Kombination die klassische
Planung von 43,33 auf 49,58 % (+6,250 Punkte, +4,625 bis +7,875).
Das reine Netz erreicht in dieser Reihe 50,75 %. Der Rückfall kostet
hier 28 Siege oder 1,167 Punkte (−2,000 bis −0,292). Die Auswahl bleibt
für beide Vergleichsgegner unverändert.

| Pozières auf Blau, Siege je 100 gegen klassisch | Klassisch | #30 | Netz | Kombiniert |
| --- | ---: | ---: | ---: | ---: |
| HQ, Normal | 32 | 4 | 13 | 32 |
| Graben, Normal | 75 | 61 | 63 | 75 |
| Graben, Schwer | 94 | 88 | 89 | 94 |
| Graben, Leicht | 91 | 81 | 85 | 85 |

**Keine Freigabe.** Zur geforderten Siegquote von 60 % fehlen 33 Siege.
Die Kombination verliert in einer von 24 Teilgruppen mehr als fünf
Prozentpunkte, das reine Netz in drei. Der Rückgang auf Leicht beträgt
sechs Punkte (−15 bis +3). Das Intervall lässt die Richtung offen. Für
die vorab festgelegte Grenze zählt der beobachtete Wert. In der ersten
Validierungsreihe hatte diese Gruppe die Bedingung für den klassischen
Rückfall nicht erfüllt. Eine nachträgliche Änderung anhand der Testwerte
würde die Unabhängigkeit der Prüfung aufheben.

### Freie eigene Trupps auf Stufe 4

Alle Reihen verwenden dieselbe Spielereröffnung. Nur die Zielwahl
der freien eigenen Trupps ist ausgetauscht. Keine menschliche Eingabe
floss in das Training oder die Bewertung ein.

| Planung | Gegenseite | Siege | Unentschieden | Niederlagen | Sekunden ± SD |
| --- | --- | ---: | ---: | ---: | ---: |
| Klassisch | Klassisch | 457 | 0 | 1.943 | 302,71 ± 151,38 |
| #30 | Klassisch | 462 | 0 | 1.938 | 302,79 ± 138,06 |
| Stufe 4 aus #84 | Klassisch | 440 | 0 | 1.960 | 313,43 ± 150,56 |
| Klassisch | #30 | 481 | 0 | 1.919 | 304,27 ± 155,70 |
| Stufe 4 aus #84 | #30 | 472 | 1 | 1.927 | 307,67 ± 149,91 |

Gegen die klassische KI sinkt die Rate der vermeidbaren Wechsel von
0,527 auf 0,021 je 1.000 freie Truppschritte. Der Rückgang beträgt
**95,98 %** (95-%-Intervall 95,67 bis 96,29 %). Alle beobachteten
Zonenwechsel sinken von 0,809 auf 0,105. Auch die gesondert gezählten
Wechsel bei geänderter Lage gehen von 0,156 auf 0,011 zurück. Diese
Zählregel allein weist die Zweckmäßigkeit einer Entscheidung nicht
nach. Der Anteil erfolglosen Festhaltens sinkt von 4,80 auf 3,05 %
aller Entscheidungen. Der ausgewählte Stand wählt kein Abwarten.

| Gruppe | Vermeidbar je 1.000, klassisch → Modell | Leerlauf in %, klassisch → Modell | Ankünfte je Partie, klassisch → Modell | Siege, Änderung in Prozentpunkten |
| --- | ---: | ---: | ---: | ---: |
| Beaumont-Hamel, Blau | 0,513 → 0,015 | 11,73 → 12,71 | 16,19 → 17,09 | 0,00 |
| Beaumont-Hamel, Gold | 0,343 → 0,016 | 10,15 → 9,67 | 17,85 → 18,00 | −3,17 |
| Pozières, Blau | 0,967 → 0,050 | 9,71 → 10,94 | 16,99 → 17,56 | +0,33 |
| Pozières, Gold | 0,379 → 0,008 | 14,06 → 13,68 | 17,56 → 17,76 | 0,00 |
| Gesamt | 0,527 → 0,021 | 11,59 → 11,85 | 17,15 → 17,60 | −0,71 |

**Keine Freigabe.** Bei 0,452 zusätzlichen Ankünften pro Partie
(+0,400 bis +0,506) steigt der Leerlauf um 0,265 Prozentpunkte
(+0,102 bis +0,429). Auf Blau sind es in Beaumont-Hamel +0,984
(+0,638 bis +1,329), in Pozières +1,228 (+0,942 bis +1,517).
Die Siegquote sinkt insgesamt um 0,708 Punkte (−1,333 bis −0,125).
Auf Gold in Beaumont-Hamel geht sie von 25,50 auf 22,33 % zurück
(−5,50 bis −1,00 Punkte). Der beobachtete Verlust übersteigt
die zulässigen zwei Punkte.

Gegen dieselbe klassische Gegenseite liefert das Modell aus #84
gegenüber #30 pro 1.000 Schritten 0,014 weniger vermeidbare Wechsel
(−0,016 bis −0,011), aber 0,275 Punkte mehr Leerlauf (+0,111 bis
+0,447). Spielt #30 auf der Gegenseite, steigt der Leerlauf gegenüber
der klassischen eigenen Planung um 0,433 Punkte (+0,249 bis +0,615).
Die Siegquote ändert sich um −0,375 Punkte (−1,167 bis +0,417).

## Neue Übungen und Regression

Der [Übungsvergleich](KI-84-Uebungen.csv) umfasst 144 neue Versuche
und 144 Wiederholungen mit bekannten Varianten. Je Netz wurden beide
Versionen mit der klassischen Wahl und #30 verglichen. Jede Aufgabe
lief für vier Startwerte je Seite. Die Zeiten sind Mittelwerte der
jeweils gemeinsam gelösten Fälle. In Longueval gab es keinen Gegner,
in Serre spielte die klassische KI auf Normal.

| Version 2, 11028–11031 | Seite | Klassisch in s | Stufe 4 in s | Gegnernetz als Vergleich in s |
| --- | --- | ---: | ---: | ---: |
| Umweg | Blau | 10,125 | 10,125 | 10,125 |
| Umweg | Gold | 10,125 | 10,125 | 10,125 |
| Wettlauf | Blau | 17,00 | 17,00 | 17,00 |
| Wettlauf | Gold | 17,25 | 17,25 | 17,25 |
| Freie Trupps aus #58 | Blau | 101,19 | 102,06 | 99,81 |
| Freie Trupps aus #58 | Gold | 103,44 | 103,44 | 103,44 |

Die klassische Wahl und beide neuen Netze lösten in Version 2 alle
24 Aufgaben je Reihe. Der größte Anstieg der mittleren Dauer betrug
0,86 % bei den freien Trupps auf Blau. In Version 1 mit 10036–10039
lösten die klassische Planung und das Stufe-4-Netz alle 24 Fälle.
Beim Gegnernetz als Vergleich und bei #30 fehlte je eine Lösung im
Wettlauf auf beiden Seiten.

**Wettlauf 10036.** Klassisch wechselt Trupp 2 von B nach A bei
Schritt 52 auf Blau bzw. 56 auf Gold. Das Netz für Stufe 4 wählt
gleich B und bleibt dort. Es gewinnt wie klassisch mit 301 zu 293
bzw. 300 zu 294. #30 und das neue Gegnernetz wählen A und enden
jeweils bei 300 zu 300. Die neue Stufe 4 gewinnt den bekannten Fall
somit ohne den klassischen Wechsel. Ob sie in jeder Lage rechtzeitig
wechselt, bleibt offen. Die [Auswertung](../Training/exam.py) liest
die Aufträge aus den Protokollen in `v1-wettlauf` und hält sie in
`Race10036` fest. Keine dieser Varianten diente der Auswahl.

## Schutzfälle und Schwierigkeitsstufen

Die Ausgaben der 15 festen Reihen mit klassischer Planung und dem
Kandidaten aus #30 blieben bytegleich zum archivierten Vergleich.
`1916`, `--zielwahl`, `--uebungsheft` und `--spiele` bestanden. Die sechs
Schutzfälle aus #55, #56, #57, #61, #62 und #63 bestanden auch mit den
beiden neuen Netzen. Die Prüfungen meldeten weder eine unzulässige Wahl
noch einen übergangenen Auftrag oder einen Informationsvorteil. 192
zusätzlich wiederholte Validierungspartien mit dem zuletzt gebauten
Prüfprogramm ergaben dieselben Entscheidungen, Rückmeldungen, Verläufe
und komprimierten Protokolle wie die eingefrorene Simulation.

| Feste Reihe | Klassisch | #30 | Gegner #84 | Stufe 4 #84 |
| --- | ---: | ---: | ---: | ---: |
| Liga HQ, Siege Normal/Leicht, Schwer/Leicht, Schwer/Normal je 100 | 88, 93, 100 | 78, 89, 96 | 88, 88, 100 | 86, 94, 100 |
| Liga Graben in derselben Reihenfolge | 100, 100, 73 | 100, 100, 81 | 100, 100, 78 | 100, 100, 73 |
| Spiegel im Graben, Siege / Partien | 154 / 300 | 332 / 600 | 343 / 600 | 251 / 600 |
| Stufe 4, Siege gegen Leicht, Normal, Schwer je 80 | 80, 7, 4 | 80, 5, 1 | 80, 12, 1 | 80, 6, 4 |
| Eingriffe alle 20 s, bestätigt / versucht | 1.072 / 1.116 | 1.101 / 1.136 | 1.088 / 1.127 | 1.112 / 1.133 |
| Eingriffe alle 20 s, Siege | 54 | 50 | 48 | 45 |
| Eingriffe bei jedem Trupp, Siege | 52 | 49 | 48 | 49 |
| Wechsel, Eingaben / Schritte in 96 Läufen | 16.950 / 84.688 | 16.956 / 84.717 | 17.079 / 85.332 | 16.973 / 84.800 |

Bei Eingriffen an jedem Trupp wurden in allen Reihen 2.280 von 2.280
Aufträgen bestätigt. Die 720 Partien auf den Stufen 1 bis 3 verliefen
jeweils identisch. Der Spiegel zählt klassisch nur Blau, mit Modell
beide Seiten. Die Übertragung des Stufe-4-Netzes auf den Gegner und
des Gegnernetzes auf freie eigene Trupps dient nur der Gegenprobe. Die
Spielversion bindet beide Modelle an ihre jeweilige Rolle.

**Zeitgrenze der Liga.** Der gewählte Gegner entschied alle 600 Partien
innerhalb von 3.600 Schritten. Das jeweils höhere Profil gewann in jeder
Paarung die Mehrheit. Klassisch meldet `--liga 25` weiterhin den offenen
Fall 1931 in Beaumont-Hamel, HQ, Blau, Normal gegen Leicht. Der Gegner
aus #84 gewinnt dort nach 2.412 Schritten. Beim zusätzlichen Einsatz
des Stufe-4-Netzes als Computergegner blieben 1919 und 1931 offen.
Ein separater Lauf mit verlängerter Zeit entschied 1919 nach 3.932
Schritten für Blau und 1931 nach 3.713 für Gold, letzteres auch
klassisch. Die beiden ursprünglichen Ligafehler bleiben in der Wertung.

**Menschliche Versuche.** Für #41 und #58 sind jeweils keine menschlichen
Vergleichspaare dokumentiert. Die festen Abläufe prüfen den Vorrang
direkter Befehle. Eine Entlastung menschlicher Spieler ist damit
nicht belegt.

## Geräte, Modellwechsel und Auslieferung

Die beiden Prüfexporte verwenden die vorab festgehaltenen Manifeste
einschließlich der Gegnergruppen. CPU und Metal verglichen für jedes
Netz beide Ausgaben auf 32 Eingabezeilen. Die zulässige absolute
Abweichung betrug 0,00002. Die Tests schlossen Schema 1 mit 16 Neuronen
und Schema 2 mit 16 sowie mit 64 und 32 Neuronen ein.

| Ausgewählte Rolle | Größte Abweichung PyTorch zu ONNX auf CPU | Größte Abweichung CPU zu Metal |
| --- | ---: | ---: |
| Gegner | 7,15 × 10⁻⁷ | 9,54 × 10⁻⁷ |
| Stufe 4 | 2,38 × 10⁻⁷ | 7,15 × 10⁻⁷ |

Die [Sitzungsprüfungen](../InferenceChecks/Program.cs) bestätigten den
Rückfall bei nicht verfügbarer oder ausgefallener GPU auf die CPU und
bei ungültiger CPU-Antwort auf die klassische Planung. Beim Ausfall
einer Rolle blieb die andere aktiv. Ein Start mit ausgeschalteter KI
öffnete keine Modelle. Pause, F2, Halt, Wechsel der Übung, Deaktivierung
und Neustart während einer Berechnung verwarfen die veraltete Antwort.
Der gemeinsame Ausschalter trennte beide Rollen.

Godot 4.8 .NET exportierte vier universelle macOS-Pakete. Alle bestanden
`codesign --verify --deep --strict` und den automatisierten Spieltest mit
Forward+ und Metal auf dem M2 Pro. Die Bibliotheken beider Architekturen
enthielten jeweils genau die erwarteten Manifest- und Modellbytes. Der
Intel-Anteil wurde nur im Paket geprüft.

| Prüfexport | Modellbewertungen im ersten Spielschritt |
| --- | ---: |
| Standard ohne Modell | 0 |
| Nur Gegner | 3 |
| Nur Stufe 4 | 3 |
| Beide Rollen | 6 |

Die Simulation, der Lernlauf und die Spieltests liefen mit gesperrtem
Netzwerk. Beim Export durfte der Editor lokal mit dem .NET-Build
kommunizieren. Der Spieltest lief anschließend wieder ohne Netzwerk.
Die Release-Builds von `Checks`, `InferenceChecks` und dem Spiel liefen
ohne Warnungen. Alle 16 Python-Tests bestanden. Die [Aufrufe](KI-Studie.md#reproduktion-auf-macos)
trennen die lokale Prüfung von der Auslieferung.

# Durchsatz des KI-Trainings

**Für #84 empfehlen sich acht parallele Simulationen auf der CPU und
32 Partien pro Block.** Der C#-Prozess läuft durch, beginnt mit den
HQ-Partien und übergibt die Lernbeispiele binär. In 3.072 Partien erreichte der Trainer damit
**31,51 Partien/s**. Über den gesamten Aufruf einschließlich Start und
Export waren es 31,03 Partien/s, also 11,03 mehr als die obere Marke
des Richtwerts von 10 bis 20. Der Wert gilt für das bisherige Netz.

## Vergleich für #83 am 15. Dezember 2026

Der Vergleich lief unter Netzsperre auf einem Apple M2 Pro mit zwölf
CPU-Kernen und 16 GiB RAM unter macOS 27.2.1. Beide Release-Builds
verwendeten .NET SDK 10.0.405, Python 3.12.16 und PyTorch 2.6.0 auf
der CPU. [Aufrufe und Messgrößen](KI-Training.md#durchsatz-auf-dem-m2-pro)
sind für den Ausgangsstand `bc6aeb8` und die Änderungen aus #83 angegeben.
Das Modell und die Spielregeln bleiben unverändert.

### Dieselben 96 Partien mit Lernen

Jede Zeile umfasst drei Blöcke zu 32 Partien ab Startwert 20000,
Zufallsstart 426. Jede Kombination aus Karte, Modus, Rolle, Profil,
Seite und Eröffnung kommt genau einmal vor. Der Ausgangsstand behielt
die komprimierten Protokolle zum Vergleich. Der neue Stand verwendete
temporäre Binärdateien und begann mit den HQ-Partien.

| Stand | Parallel | Blockzeit gesamt in s | Partien/s | Mittel in ms | Median in ms | P95 in ms | Ganzer Aufruf in s |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Vorher | 1 | 31,82 | 3,02 | 296,5 | 204,3 | 843,5 | 33,10 |
| Vorher | 4 | 20,35 | 4,72 | 597,2 | 410,9 | 1.708,8 | 21,56 |
| Vorher | 8 | 17,71 | 5,42 | 938,2 | 673,5 | 2.339,3 | 18,98 |
| Vorher | 12 | 15,89 | 6,04 | 1.341,9 | 1.030,5 | 3.146,8 | 17,24 |
| Nachher | 1 | 14,90 | 6,44 | 152,0 | 88,5 | 369,7 | 16,12 |
| Nachher | 4 | 7,86 | 12,21 | 310,6 | 144,2 | 1.287,9 | 9,07 |
| Nachher | 8 | 7,12 | 13,48 | 545,3 | 314,2 | 1.738,9 | 8,33 |
| Nachher | 12 | 6,83 | 14,05 | 771,4 | 410,8 | 3.456,5 | 8,07 |

Die Rate bezieht sich auf die verstrichene Blockzeit einschließlich
Übergabe, Lernschritt und Sicherung. Die letzte Spalte misst mit
`/usr/bin/time -lp` auch Python-Start, Einrichtung, Bericht und ONNX-Export.
Mittel, Median und 95. Perzentil beziehen sich auf die einzelnen C#-Partien.
Bei zwölf Arbeitern stieg das P95 im Kurzlauf. Der erste Block
beanspruchte dort 4,68 der 6,66 Sekunden Simulationszeit.

Im separaten Einzelversuch mit Messzählern vor der Optimierung kosteten
893.140 Wegsuchen 17,64 von 29,09 Sekunden der summierten Partiedauer.
Nachher waren es 757.652 Suchen und 9,50 von 14,59 Sekunden. Der Kern
berechnet Nachbarindizes und Diagonalecken beim Kartenaufbau. Jede Suche
füllt die Belegung neu und verwendet den Speicher ihrer Arbeitswarteschlange
wieder. Die Zielplanung merkt sich höchstens 512 Wege pro Seite, solange
Karte, sichtbare feste Hindernisse und Grabendurchbrüche übereinstimmen.
Start, Ziel, Reichweite und Hausausgang gehören zum Schlüssel.
Die Verlaufskontrolle liest direkt die eigenen Einheiten und Punktestände.
Die Zahl der vollständigen Seitenansichten sank von 434.789 auf 304.747,
der insgesamt angeforderte verwaltete Speicher pro Partie von 123,4 auf
64,2 MiB.

### Prozess, Startreihenfolge und Übergabe

| Acht Arbeiter, 96 Partien | Startzeit C# in s | Spielen in s | Einlesen in s | Partien/s |
| --- | ---: | ---: | ---: | ---: |
| Neustart je Block, Planreihenfolge, binär | 0,166 | 9,759 | 0,039 | 9,39 |
| Neustart je Block, HQ zuerst, binär | 0,167 | 10,166 | 0,039 | 9,02 |
| Durchgehend, Planreihenfolge, binär | 0,053 | 6,842 | 0,038 | 13,44 |
| Durchgehend, HQ zuerst, binär | 0,051 | 6,828 | 0,037 | 13,48 |
| Durchgehend, HQ zuerst, JSON mit Gzip | 0,054 | 6,398 | 3,151 | 9,79 |

Die Startzeit reicht bis zur ersten Antwort des Prozesses. Die
Laufzeitoptimierung von C# während der Partien fällt in die Spielzeit.
Die Startreihenfolge allein zeigte in diesen Einzelläufen keinen
belastbaren Vorteil. Die Binärübergabe sparte vor allem beim Aufbau der
Lerngruppen Zeit. Dafür stieg die temporäre Plattenspitze von 8,67 auf
35,20 MiB. Beide Läufe entfernten die Dateien nach dem Lernschritt.
Mit aufbewahrten JSON-Protokollen erreichte die neue Fassung 9,73 Partien/s.

Der [Abgleich](../Training/throughput.py) ergab in allen Kurzläufen
identische 196.105 Entscheidungen, 173.968 Lernbeispiele, Verlaufshashes,
Endstände und Gewichte in jeder Generation. Die SHA-256 der JSON-Protokolle
stimmten mit dem neuen Diagnoselauf überein. Dessen Entscheidungshashes
stimmten mit allen binären Läufen überein. Die SHA-256 der exportierten
ONNX-Datei war jeweils
`40a49f98cf179196db5e2c09c774c879092c265d31d72201443268f5700bb1ab`.

### Bestätigung mit je 3.072 Trainingspartien

| Parallel | Blockzeit gesamt in s | Partien/s | Mittel in ms | Median in ms | P95 in ms | Ganzer Aufruf in s |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 8 | 97,50 | 31,51 | 209,5 | 120,6 | 576,0 | 99,00 |
| 12 | 96,85 | 31,72 | 282,1 | 158,7 | 740,5 | 98,45 |

Zwölf Arbeiter erzielten im Einzelvergleich den höchsten Durchsatz.
Für die zusätzlichen 0,7 % stieg die mittlere Partiedauer um 35 %.
Bei acht Arbeitern dauerte eine HQ-Partie im Mittel 341,9 ms, eine
Grabenpartie 77,1 ms. Die ersten 3.072 Partien des ursprünglichen
Langlaufs aus #30 mit vier Arbeitern hatten 828,61 s Blockzeit benötigt.

Beide Läufe spielten jede der 96 Kombinationen 32-mal. Sie ergaben
je 5.582.719 Entscheidungen und 4.635.329 Lernbeispiele. Alle
Entscheidungshashes stimmten zwischen den Läufen überein. Sämtliche
Verlaufshashes, Endstände, Eingangsversionen und 96 Gewichtedateien
stimmten auch mit den gespeicherten Blöcken aus #30 überein.
Es gab kein Ersatzpaar. Die Modell-ID von Block 96 lautet
`99d146e4b134ed5e65cd98ea7e33c00132f03ddd96d6bd0b83256bcf15b730a0`.

Mit acht Arbeitern benötigte der Prozessstart 0,053 s, das parallele
Spielen 91,64 s, die Koordination samt Datenaustausch 1,39 s, das
Einlesen 1,05 s, der Lernschritt 2,96 s und die Sicherung 0,125 s.
Außerhalb der Blockzeit benötigte der Bericht 0,062 s, der Export 0,139 s.
Die einzelnen Partien summierten sich auf 643,68 s. Davon entfielen
619,01 s auf die Simulation, 6,80 s auf die Modellabfragen, 12,28 s
auf die Protokolle und 5,59 s auf die Verlaufskontrolle.
Der größte verbleibende Aufwand liegt mit 461,66 s bei der Wegsuche.
Die Seitenansichten beanspruchten 27,22 s und die gemeinsame Sichtprüfung
im Gefecht 6,53 s. Diese drei Zeiten sind in der Simulation enthalten.

| Parallel | Spitze C# in MiB | Spitze Python während der Blöcke in MiB | Python einschließlich Export in MiB | Plattenspitze in MiB | Verbleibend in MiB |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 8 | 115,39 | 253,05 | 293,25 | 36,64 | 8,83 |
| 12 | 119,33 | 252,61 | 293,02 | 36,64 | 8,83 |

Die Speicherwerte sind getrennte Prozesshöchststände. Vor dem Export
endet der C#-Prozess. Die temporären Binärdateien summierten sich über
96 Blöcke auf 2.283,16 MiB je Lauf und entfielen jeweils nach dem Lernen.

Ein weiterer 96er-Lauf begann mit einem Arbeiter. Nach `SIGINT` im
zweiten Block verwarf der Neustart mit acht Arbeitern nur `.partial`
und setzte nach Block 1 fort. Die 48 vollständigen Seitenpaare,
Entscheidungen, Verläufe, Gewichte und der Export stimmten mit dem
ununterbrochenen Lauf überein. Alle zehn Python-Tests bestanden,
darunter die Trennung der Datenmengen, Zeitgrenzen mit Ersatzpaaren,
Übungsläufe und der Vergleich beider Formate mit Wechselkosten.

### Gesonderte Prüfungen ohne Lernen

Der kurze `collect`-Lauf mit acht Arbeitern und Block 3.125 aus #30
spielte 96 Partien mit festem Modell und klassischem Gegenpart in
6,74 s Blockzeit (14,24 Partien/s, 6,80 s für den ganzen Aufruf).
Die gesonderten [Regelprüfungen aus #30](KI-Training.md#abschlussprüfung-wiederholen)
lieferten in allen 15 Aufrufen bytegleiche Standardausgaben.
Das umfasst `1916`, Zielwahl und Übungsheft sowie jeweils klassisch
und mit Modell die Spiele, Wechsel, Autonomie, Spiegelpartien,
Ligapartien und Eingriffe. Die CPU- und Metal-Prüfung bestand mit
maximal 0,000001431 Abweichung bei 32 Eingaben.

**Bekannter Ligafall 1931.** Der klassische Aufruf `--liga 25` endet
weiterhin mit Fehlercode 134. In Beaumont-Hamel, HQ, Blau, Normal
gegen Leicht bleibt genau diese Partie nach 3.600 Schritten offen.
Mit Modell gewinnt Blau nach 2.591 Schritten. Die übrigen 14 Aufrufe
enden erfolgreich. Die erneute Einzelprüfung des Wettlaufs 10036
und des Zeitlimits 21722 reproduzierte alle sechs Ergebnisse und
Verlaufshashes. Beim Zeitlimit entfiel wie bisher das ganze Paar.

# Auswertung von 100.000 Trainingspartien · 15. Dezember 2026

**Für beide Rollen bleibt die klassische Planung aktiv.** Block 3.125
gewinnt als Computergegner insgesamt 7,25 Prozentpunkte hinzu. In fünf
von 24 Teilgruppen überschreitet der Verlust jedoch die zulässigen fünf
Prozentpunkte. Auf Stufe 4 wechseln eigene Trupps 89,75 % seltener die
Zone. Gegen die Freigabe sprechen der zusätzliche Leerlauf der blauen
Seite in Beaumont-Hamel und die zwei verfehlten Aufgaben im Wettlauf.
Der Standardexport enthält weiterhin kein Modell.

## Langlauf und Prüfstand für #30

Die [vorab festgelegten Kriterien](KI-Training.md#vorab-festgelegte-prüfung-für-30)
und der [Probelauf](#probelauf-für-30) blieben unverändert. Trainiert
wurde offline unter Netzsperre auf einem Apple M2 Pro mit 12 CPU-Kernen
und 16 GiB RAM unter macOS 27.2.1, mit .NET 10 und PyTorch 2.6.0.
Alle 3.125 Blöcke zu 32 Partien verwendeten vier Arbeiter und die CPU.
Der [Trainingsaufruf](KI-Training.md#eine-serie-planen-und-fortsetzen)
verwendete Stand `2c4b3bf`, Zufallsstart 426, Spielwerte 20000–99999
mit Rest 0–15 bei Division durch 20 und alle drei Profile.

| Ort | HQ-Gefecht | Grabenherrschaft |
| --- | ---: | ---: |
| Beaumont-Hamel | 25.006 | 25.002 |
| Pozières | 24.996 | 24.996 |

Die Prüfung aller Zwischenstände ergab 50.000 verschiedene Seitenpaare,
50.002 Partien als Computergegner und 49.998 mit delegierten Trupps.
Keine Übung oder Prüfpartie floss ins Training ein. Beim Wiederanlauf
nach Block 2 wurde der unfertige dritte Block verworfen. In Block 2.068
erreichte Gold bei 21722 in Beaumont-Hamel (HQ, Schwer, Selbstspiel)
die Grenze von 7.200 Schritten. Auch Blau mit regulärem Ende nach
1.769 Schritten wurde ausgeschlossen. Ein Ersatzpaar rückte nach.
Die Wiederholung mit den Gewichten aus Block 2.067, den beiden
`Skipped`-Aufträgen und einem Arbeiter ergab dieselben Verlaufshashes.

Von 01:31:00 bis 09:01:22 MEZ vergingen 7 h 30 min 22 s einschließlich
Wiederanlauf. Die abgeschlossenen Blöcke benötigten 27.001,88 s bei
3,70 Partien/s. Die Simulation beanspruchte 24.308,70 s, Lesen 1.776,80 s,
Lernen aus 145.971.534 Beispielen 903,01 s und Sichern 4,55 s.
Die summierten 359,43 s für Modellabfragen und 3.493,42 s für das
Schreiben der Protokolle liegen innerhalb der parallelen Simulation.
Der Bericht benötigte 2,47 s, der Export mit Gegenprüfung 0,25 s.
Spitzenwerte waren 95,44 MiB für die Simulation und 256,59 MiB für
den Trainer. Über den Lauf entstanden 13,99 GiB komprimierte
Einzelprotokolle, die jeweils nach dem Lernschritt entfielen. Der
verbleibende Datenbestand umfasste 239,58 MiB, auf dem Volume 256 MiB.

Vor der ersten Prüfpartie standen folgende Kennungen fest. Die
Auswertung verwendet den eingefrorenen Simulationsstand des Trainings.
Die Testwerte dienten weder dem Lernen noch der Auswahl eines Blocks.

| Datei oder Stand | Kennung |
| --- | --- |
| Modell-ID nach 50.016 Partien, Block 1.563 | `4a278566600538e158c8c72b0d92f3a4c11ee7450ba104d4373750225497a246` |
| Modell-ID nach 100.000 Partien, Block 3.125 | `55b7a4d148c403e26cf543798f1bb796ea6854b4931d40d2e40bf1a2651a620f` |
| SHA-256 von `candidate.onnx` | `396938cf59d3ca5ccc2e9112453a88fef6dd03b4185f047739f5b60e0d3a2b6f` |
| SHA-256 von `weights.json` in Block 3.125 | `a06acd6a04fe6bc5019b8e7ea09f1845be330a43b691f36ee35f03fa94917bfd` |

## Vier Prüfserien

Die 100 Prüfwerte sind 20018, 20019, 20038, 20039 bis 20998, 20999.
Jede Kombination aus Ort, Modus, Profil und Rolle spielt alle Werte
mit vertauschten Seiten. Die Eröffnung bleibt innerhalb eines Paares
gleich. Mit acht Arbeitern liefen die **19.200 Prüfpartien** unter
Netzsperre in 20 min 24 s ohne Ausfälle oder Ersatzpaare. Jede
Modellpartie enthielt mindestens eine Entscheidung der untersuchten
Seite. Die [vollständige Tabelle](KI-Vergleich.csv) enthält auch
Spieldauer, Endstände, Streuung und gepaarte 95-%-Intervalle.
Die [Auswertung](KI-Training.md#abschlussprüfung-wiederholen) zieht
10.000 Bootstrap-Stichproben über Startwerte und lässt Seitenpaare
zusammen. Die Intervalle gelten je Vergleich ohne Korrektur für
Mehrfachvergleiche.

| Rolle und Planer der beobachteten Seite | Gegenseite | Siege | Unentschieden | Niederlagen | Dauer in s, Mittel ± SD |
| --- | --- | ---: | ---: | ---: | ---: |
| Gegner klassisch | Klassisch | 1.200 | 0 | 1.200 | 335,65 ± 194,68 |
| Gegner Block 1.563 | Klassisch | 1.190 | 1 | 1.209 | 336,82 ± 192,52 |
| Gegner Block 3.125 | Klassisch | 1.374 | 4 | 1.022 | 331,78 ± 187,98 |
| Gegner Block 3.125 | Block 1.563 | 1.378 | 3 | 1.019 | 325,17 ± 178,40 |
| Stufe 4 klassisch | Klassisch | 446 | 0 | 1.954 | 304,29 ± 152,13 |
| Stufe 4 Block 1.563 | Klassisch | 435 | 0 | 1.965 | 305,74 ± 147,85 |
| Stufe 4 Block 3.125 | Klassisch | 463 | 0 | 1.937 | 302,33 ± 137,04 |
| Stufe 4 Block 3.125 | Block 1.563 | 475 | 0 | 1.925 | 301,38 ± 135,11 |

Im direkten Duell der Computergegner hat Block 3.125 einen Vorsprung
von 14,96 Prozentpunkten [12,21 bis 17,67] gegenüber Block 1.563.
Bei Stufe 4 spielt eine feste Spielereröffnung gegen die vollständige
Computerplanung. Für die Wirkung auf die eigenen Trupps sind die
Zeilen mit derselben klassischen Gegenseite maßgeblich.

## Computergegner

Gegen die klassische KI gewinnt der Kandidat 1.374 von 2.400 Partien
(57,25 %, vier Unentschieden). Die klassische Referenz gewinnt 1.200
(50,00 %). Der Zuwachs von 7,25 Prozentpunkten hat ein 95-%-Intervall
von +5,71 bis +8,79. Die geforderten drei Punkte und die positive
Untergrenze sind erreicht. Der größte Gewinn liegt bei Blau in
Beaumont-Hamel im leichten HQ-Gefecht mit 83 statt 35 Siegen.
Folgende fünf Teilgruppen verfehlen die Verlustgrenze.

| Ort und Modus | Profil und Seite | Siege klassisch → Modell je 100 | Differenz in Prozentpunkten [95 %] |
| --- | --- | ---: | ---: |
| Pozières, HQ | Normal, Blau | 32 → 9 | −23 [−33, −12] |
| Pozières, Graben | Schwer, Blau | 97 → 80 | −17 [−26, −9] |
| Pozières, Graben | Normal, Blau | 72 → 59 | −13 [−25, −1] |
| Pozières, Graben | Leicht, Gold | 18 → 7 | −11 [−20, −2] |
| Beaumont-Hamel, HQ | Schwer, Gold | 91 → 85 | −6 [−15, +3] |

**Wiederholung.** In Pozières bei 20079 gewinnt Blau klassisch nach
1.398 Schritten mit 552 verbleibenden HQ-Lebenspunkten. Mit Modell
verliert Blau nach 1.415 Schritten. In Beaumont-Hamel bei 20018
(HQ, Leicht, Blau) wird eine Niederlage zum Sieg. Beide Beispiele
ergaben auch mit der aktuellen Prüfausgabe und einem einzelnen Arbeiter
dieselben vier Verlaufshashes. Für den ersten Fall folgenden Aufruf
einmal ohne Modell und einmal mit eigenem Zielordner und
`--model build/langlauf/block-0003125/weights.json` wiederholen.

```sh
python Training/run.py collect build/klassisch-20079 --games 1 --block 1 --workers 1 \
  --seed 20079 --last-seed 20079 --subset Test --maps Pozieres --profiles Normal \
  --side Blue --modes HQ --roles opponent
```

## Eigene Trupps auf Stufe 4

Bei identischer Spielereröffnung gegen den klassischen Computer sinkt
die Wechselrate von 0,794 auf 0,081 je 1.000 freie Truppschritte. Die
relative Abnahme von 89,75 % [89,31 bis 90,18 %] übertrifft die geforderten
10 %. Das Protokoll zählt alle beobachteten Zonenwechsel, auch sinnvolle.
Von 17.921 bzw. 1.876 Wechseln zu unterscheiden sind die Entscheidungen
für eine andere Zone, obwohl die bisherige erreichbar blieb. Diese Zahl
sinkt von 17.361 auf 1.553. Das Beispiel aus Serre zeigt, wie ein sinnvoller
Wechsel dabei entfallen kann.

| Je 600 Spiele, klassisch → Modell | Wechsel je 1.000 | Leerlauf | Ankünfte je Partie | Siege |
| --- | ---: | ---: | ---: | ---: |
| Beaumont-Hamel, Blau | 0,700 → 0,057 | 11,72 → 13,21 % | 16,36 → 16,37 | 100 → 103 |
| Beaumont-Hamel, Gold | 0,632 → 0,108 | 10,00 → 9,29 % | 17,79 → 17,86 | 145 → 139 |
| Pozières, Blau | 1,352 → 0,123 | 10,14 → 10,93 % | 17,05 → 17,62 | 100 → 120 |
| Pozières, Gold | 0,605 → 0,044 | 14,12 → 12,63 % | 17,56 → 17,68 | 101 → 101 |

Der Leerlauf der blauen Seite in Beaumont-Hamel steigt um **1,49 Prozentpunkte**
[+1,09 bis +1,90]. Erlaubt ist höchstens ein Prozentpunkt. Über alle 2.400 Partien
sinkt der Leerlauf leicht von 11,64 % auf 11,56 % (Differenz −0,08
Prozentpunkte [−0,27 bis +0,11]). Pro Partie erreichen 17,38 statt 17,19
Trupps mindestens einmal ihren Abschnitt. Die Siegquote steigt von
18,58 % auf 19,29 % (+0,71 Prozentpunkte [0,00 bis +1,42]).
Die Grenzen für Ankünfte und Siege werden auch pro Karte und Seite
eingehalten. Nach der Eröffnung gibt es hier keine manuellen Befehle.

## Getrennte Übungen und Eingriffe

Alle drei Aufgaben aus #51 liefen in Version 1, Herausforderung, mit
10036–10039 auf beiden Seiten. Nur die eigene Seite wechselt den Planer.
Für den Weg in Longueval gibt es keinen Gegner, in Serre spielt die
Gegenseite klassisch auf Normal. Die 48 Versuche zählen gesondert.
Die Zeit ist das Mittel der gemeinsam gelösten Varianten. Leerlauf und
Zonenwechsel berücksichtigen alle vier Varianten pro Seite.

| Aufgabe, klassisch → Modell | Seite | Gelöst | Sekunden | Leerlauf | Wechsel gesamt |
| --- | --- | ---: | ---: | ---: | ---: |
| #60 `umweg` | Blau | 4 → 4 | 10,25 → 10,25 | 0 → 0 % | 0 → 0 |
| #60 `umweg` | Gold | 4 → 4 | 10,25 → 10,25 | 0 → 0 % | 0 → 0 |
| #59 `wettlauf` | Blau | 4 → 3 | 13,00 → 13,33 | 0 → 0 % | 2 → 0 |
| #59 `wettlauf` | Gold | 4 → 3 | 13,00 → 13,33 | 0 → 0 % | 2 → 0 |
| #58 `infanteriemassenangriff`, frei | Blau | 4 → 4 | 98,81 → 93,88 | 25,80 → 26,55 % | 5 → 1 |
| #58 `infanteriemassenangriff`, frei | Gold | 4 → 4 | 99,94 → 99,94 | 26,86 → 26,86 % | 3 → 0 |

Beim Wettlauf 10036 weist der Kandidat Trupp 2 sofort A zu.
Klassisch geht er zuerst nach B und wechselt bei Schritt 52 auf Blau
bzw. 56 auf Gold nach A. Klassisch gewinnt Blau mit 301 zu 293 und
Gold mit 300 zu 294. Mit Modell enden beide Partien 300 zu 300. Die
Einzelprotokolle unter `wettlauf-{klassisch,kandidat}/block-0000001/part-0`
(`0000.jsonl.gz` und `0001.jsonl.gz`) blieben bei Wiederholung mit
einem Arbeiter bytegleich. Bei 10038 benötigen beide Seiten jeweils
17 statt 16 Sekunden. Der Anstieg von 6,25 % überschreitet im Einzelfall
die 5-%-Grenze, im Mittel der drei gemeinsamen Lösungen beträgt er 2,56 %.
Vier Varianten je Seite erlauben nur Aussagen über diese Fälle.

**Feste Prüfungen.** `--spiele` bestand mit und ohne Modell auf beiden
Seiten. #55 und #56 schützten die laufenden Aufträge, #57 ergab mit und
ohne verborgenen Trupp dieselben Eingaben und Entscheidungen. #61, #62
und #63 schützten Zugbindung, direkte Aufträge und Sanitätsdienst.
Alle sechs Fälle sind vorhanden. `1916`, `--zielwahl` und `--uebungsheft`
bestanden. Die klassischen Ausgaben aller Reihen blieben bytegleich
zur Gegenprobe vor der Erweiterung der Prüfprogramme.

| Feste Reihe | Klassisch | Mit Kandidat |
| --- | --- | --- |
| `--liga 25`, Siege des höheren Profils bei HQ, je 100 | Normal/Leicht 88, Schwer/Leicht 93, Schwer/Normal 100 | 78, 89, 96 |
| `--liga 25`, gleiche Reihenfolge im Graben | 100, 100, 73 | 100, 100, 81 |
| `--spiegel 50`, Graben | 300 Spiele aus Sicht von Blau, 154 Siege | 600 Spiele mit Seitenwechsel, 332 Siege der Modellseite |
| `--autonomie 20`, Siege der eigenen Trupps gegen Leicht, Normal, Schwer je 80 | 80, 7, 4 | 80, 5, 1 |
| `--eingriffe 10`, Stufe 4, alle 20 s | 1.072 von 1.116 bestätigt, 54 Siege | 1.101 von 1.136 bestätigt, 50 Siege |
| `--eingriffe 10`, Stufe 4, jeder Trupp | 2.280 von 2.280 bestätigt, 52 Siege | 2.280 von 2.280 bestätigt, 49 Siege |
| `--wechsel 12`, 96 Läufe | 16.950 Eingaben, 84.688 Schritte | 16.956 Eingaben, 84.717 Schritte |

Die klassische Liga endet weiterhin mit einem Fehler. Bei 1931 in
Beaumont-Hamel, HQ, Blau, Normal gegen Leicht steht nach 3.600 Schritten
kein Sieger fest. Der Modelllauf entscheidet diesen Fall nach 2.591
Schritten für Blau und beendet alle 600 Partien innerhalb des Limits.
Das höhere Profil gewinnt in jeder Paarung die Mehrheit. Beim Spiegel
entsprechen die 300 klassischen Verläufe aus beiden Perspektiven 300
Siegen in 600 Wertungen. Die zusätzlichen Reihen haben eigene Startwerte
und zählen getrennt von der Abschlussprüfung.

Von den 960 Eingriffspartien je Durchgang blieben die 720 auf Stufe 1–3
identisch. Fehlte ein freier Platz, blieb der bestehende Auftrag erhalten.
Kein bestätigter direkter Befehl wurde übergangen. Die Prüfungen meldeten
keine unzulässige Wahl und keinen Informationsvorteil.

**Menschliche Versuche.** Für #41 und #58 sind keine menschlichen
Vergleichspaare dokumentiert. Die festen Befehlsfolgen messen, ob die
Trupps Eingaben befolgen. Ob Menschen seltener eingreifen müssen, bleibt
offen.

## macOS und Rückkehr zur klassischen Planung

Auf Grundlage von `defe9e0` entstanden zwei signierte Universal-Exporte
mit Godot 4.8 .NET, Metal 4 und Forward+. Die strenge Signaturprüfung
bestand bei beiden. Der Testexport enthält in arm64 und x86_64 jeweils
genau einmal die geprüfte ONNX-Datei samt Manifest. Die Standardausgabe
enthält beide Dateien in keiner Architektur. Ausgeführt wurde auf dem
M2 Pro. Ein Intel-Mac wurde nicht getestet.

Die [Geräte- und Fehlerprüfungen](../InferenceChecks/Program.cs) bestanden
auf CPU und Metal. Die größte absolute Abweichung der beiden Ausgaben
bei 32 Eingaben betrug 0,00000143, zulässig sind 0,00002. Bei Ausfall
der GPU übernahm die CPU. Fehlendes Modell, unpassende Prüfsumme,
Schemafehler, fehlende Bibliothek, ungültige Zahlen und Ausfall der
CPU-Auswertung führten zur klassischen Planung. In zwölf vollständigen
Vergleichsverläufen mit ausgeschaltetem Modell gab es keinen Modellzugriff.
Pause, F2, Halt, Aus/Ein, Neustart und Variantenwechsel verwarfen
überholte Antworten.

Unter Netzsperre meldete `--ki-test --modell` bei 1024 × 640 zunächst
drei CPU-Bewertungen für `55b7a4d1`. Das Abschalten in der Pause
erhielt Auswahl, Halt, Uhr und Punkte. Nach dem Fortsetzen kamen keine
Bewertungen hinzu. Anschließend bestand `--ki-test` im Standardexport
mit „Kein Modell enthalten“ und null Bewertungen. Damit ist der Rückweg
zur letzten freigegebenen Planung erprobt. Es gibt keine freigegebene
Gewichtsversion. Der Kandidat bleibt mit `Release=false` lokal.

**Bildzeiten.** Das [Messskript](../InferenceChecks/measure.py) führte
nach Abschluss der Simulation 30 Durchläufe unter Netzsperre aus.
Jeder Lauf umfasste 480 Bilder und 32 Simulationsschritte bei
2880 × 1800 und Zoom 10. Die Referenz verwendet bei aktiver Auswertung
weiterhin die klassische Wahl, damit der Verlauf gleich bleibt.
Die beiden Referenzzeilen zeigen je Spalte den Median aus drei
Durchläufen mit wechselnder Gerätereihenfolge. Alle weiteren Zeilen
beruhen auf einem Durchlauf je Einstellung.

| Szene | Modellabfragen je aktivem Gerät | Gesamte Auswertungszeit CPU / Metal in ms | Bildzeit P99 Aus / CPU / Metal in ms |
| --- | ---: | ---: | ---: |
| Beaumont-Hamel, Referenz | 261 | 2,41 / 45,77 | 11,77 / 11,59 / 14,43 |
| Pozières, Referenz | 324 | 2,87 / 59,28 | 10,97 / 11,74 / 18,76 |
| Serre, gebunden | 0 | 0 / 0 | 17,47 / 23,16 / 23,42 |
| Serre, frei | 168 | 2,41 / 32,26 | 19,13 / 18,73 / 17,05 |
| Beaumont-Hamel, aktive Zielwahl | 255 | 2,29 / 45,89 | 17,02 / 17,43 / 20,76 |
| Pozières, aktive Zielwahl | 324 | 2,61 / 57,72 | 11,75 / 19,96 / 16,48 |

Die Automatik verwendet weiterhin die CPU. In der Pozières-Referenz
entfielen von 59,28 ms Auswertungszeit auf Metal nur 6,90 ms auf die
GPU-Rechnung selbst. Bei aktiver Zielwahl können sich die Spielverläufe
ändern. Aus einzelnen Bildzeitspitzen lässt sich deshalb kein
Geschwindigkeitsvorteil für den Spielbetrieb ableiten.

# Einstieg und Befehle im macOS-Export · 15. Dezember 2026

Grundlage war `2c4b3bf`. Die signierte App lief offline auf dem M2 Pro
mit Godot 4.8 .NET, Metal 4 und Forward+. Die [Prüfbefehle](Erweiterungen.md#prüfen-auf-macos)
verwenden denselben Eingabeweg und dieselbe Spieluhr wie die App.
Die Prüfpartien liefen getrennt vom damaligen KI-Training. Die 24 Endstände
aus je zwölf HQ- und Grabengefechten waren im kleinen Fenster und im
Vollbild identisch. Die Kernprüfungen `1916`, `--spiele`, `--uebungsheft`
und `--zuege` bestanden ebenfalls.

## Erster Auftrag und Hilfen

Der automatische Durchlauf `--bedienung` beginnt im sichtbaren Hauptmenü.
Er öffnet **Steuerung lernen**, wartet auf **Losspielen**, klickt links
die erste Truppzeile an und beauftragt B per Rechtsklick. Die Zeit endet
nach dem Zeichnen von „Graben B · 1 von 1 bestätigt“. Die Prüfung liest
auch den Auftrag im Spielkern und die Zahl der Eingaben aus.

| Automatischer Erstversuch | Einstieg | Bis zur Bestätigung einschließlich Laden | Falsche Menüwechsel |
| --- | --- | ---: | ---: |
| Fenster 1024 × 640 | Maus | 1,13 s | 0 |
| Vollbild 3456 × 1922 | ↑ und Eingabe, dann Maus | 1,17 s | 0 |
| Randloses Fenster 3456 × 2168 | ↑ und Eingabe, dann Maus | 1,19 s | 0 |

**Menschliche Erstversuche** stehen noch aus. Der automatisierte Ablauf
kennt den richtigen Weg. Eine [eigene Erhebung](Spieltest.md#erster-einstieg-ohne-einweisung)
ist für die Beurteilung der Auffindbarkeit vorgesehen.

Auf beiden Startseiten blieb die Uhr in der Einweisung bei null. Der
zweite Trupp erhielt A fünf Spielsekunden nach dem Auftrag für B. Die
Anleitung erkannte A beim Zielwechsel und die Aufgabe endete nach genau
zwei Aufträgen. Zeitlupe schloss eine Bestzeit aus. Geprüft wurden auch
Halt, Wiederholung, „Nur Ziel 2“, F3 und die selbstständige Variante.
Nach der Rückkehr blieben Ort, Seite, Gegner, Spielweise und Autonomie
der regulären Partie erhalten.

F1, Tab, Klick und Esc wechselten zwischen Kurzhilfe, vollständiger Liste
und Spiel. Während der Zielwahl blieben Vorschau, Auswahl, Auftrag und
Uhr erhalten. Aus der Pause führte F1 in die Pause zurück. Die vollständige
Liste und der Druck nutzen weiterhin `Game/Tasten.txt`.

## Befehlsleiste und Neustart

Beide Bilder zeigen dieselbe Auswahl in Beaumont-Hamel bei 1024 × 640.
Die Infanterie hat den Auftrag für A, die beiden anderen Trupps sind
automatisch unterwegs. Das aufgeklappte Menü beginnt jetzt sechs
logische Einheiten rechts von der Leiste. Vorher überdeckte es 92.

| Vorher | Nachher |
| --- | --- |
| ![Teilweise verdeckte Truppzeilen](Infanterie-vorher.png) | ![Alle drei Zeilen und die zehn Befehle sichtbar](Infanterie-nachher.png) |

Die Prüfung umfasst beide Gefechtsarten und die höhere Kopfzeile im Heft.
Nach dem Falten und nach F11 wurden die sichtbaren Schaltflächen, der
Hinweis zum Ziel und der erteilte Auftrag geprüft. Die letzte Zeile
startet die Zielwahl, Esc beendet sie. Ein Rechtsklick im Menü löste
keinen Auftrag auf der Karte aus.

M, D und V verwenden denselben Ausführungspfad wie die Direktknöpfe.
In der gemischten Gruppe behielt die Artillerie ihren Auftrag. In „Halt
und Freigabe“ lösten Knopf und J jeweils zwei Bindungen. Der dritte Trupp
setzte seinen Marsch fort. In Serre ließ ein abgebrochenes Vorrücken den
gesamten Zug unverändert.

Bei R und „Neu starten“ blieben Zeit, Auswahl, Gruppen, Kamera und
Aufträge bis zur Bestätigung erhalten. Erneutes R, F1 sowie Kombinationen
mit ⌘, Ctrl, ⌥ und Umschalt bestätigten nichts. Esc, Eingabe auf dem
Anfangsfokus und Klick auf „Abbrechen“ kehrten zum vorherigen Zustand
zurück. Die Bestätigung im laufenden HQ-Gefecht erfolgte per Tastatur,
im pausierten Grabengefecht per Maus. Im getrennten Protokollordner
jedes Bedienlaufs entstand genau ein Neustart bei Schritt 4.

## Rauten und Einnahme

Rechtsklick und Ctrl-Klick an Kopfzeile, Spielfeld und Minikarte
ergaben je eine Eingabe. Bei ruhendem Zeiger war die Korrektur nach
2,75 Sekunden noch sichtbar. Nach drei Sekunden erschien wieder der
Hinweis zum Zentrieren. Der nächste Auftrag ersetzte die Meldung direkt.
Ein Sanitäter allein erhielt eine Korrektur. Mit einem Infanterietrupp
zusammen erschien „1 von 2 bestätigt“. Nur der Infanterietrupp hatte
den Auftrag.

In Pozières zeigten die Vergleichsbilder in Farbe und Graustufen
gleichzeitig „Gegner 10 s“ bei A und „Du 6 s“ bei C. In der Nahansicht
stimmten Ring, Kopfzeile und [Detailtext](Grabenherrschaft.png) überein.
Punkt und Kreuz blieben dem bisherigen Besitzer zugeordnet. Leere und
umkämpfte Abschnitte hatten keine Restzeit. Der Kerntest unterbricht
die Einnahme nach 39 von 40 Schritten und prüft den vollständigen
Neubeginn sowie die spätere Rückeroberung. Im HQ-Gefecht blieb die
Zeitanzeige leer.

Der automatische Spieltest verglich beide Orte, beide Seiten und drei
Stufen. In zwölf beendeten Grabengefechten je Größe stimmten alle 43
Besitzmeldungen einschließlich sieben Übernahmen mit Abschnitt
und Seite in `Captures` überein. Bei Abtastung einmal pro Spielsekunde
lag die Erkennung null bis drei Schritte hinter dem protokollierten
Wechsel. `docs/spieltest.py --abnahme` prüfte die Punktestände.
Zur Wahrnehmung durch Menschen gibt es keine Messung.

## Drei Züge in Serre

Die damalige Übersicht zeigte je elf Mitglieder einschließlich
Offizier. Eine Teilauswahl zeigt einen Bruch auf dunklem Hintergrund,
ein vollständiger Zug ein helles Schild. Rahmenwahl, gespeicherte Gruppe,
Truppzeile und Zugzeile wurden auf beiden Seiten geprüft. Beim Wechsel
zu Zoom 10 verschwanden die Sammelmarken. Ohne Zugbindung blieben alle
33 Einzeltrupps erhalten. Die freie Übung prüfte den Sichtwechsel per F3.

Der Lauf `--spiele` startet jede Messung mit frischen Formationen.
Je 20 Bilder Vorlauf und 120 Messbilder mit 1/60 Spielsekunde je Bild,
35 aktive Einheiten, keine Modellentscheidungen. Nebenher liefen bis zu
vier Trainingspartien parallel auf der CPU. Angaben in Millisekunden.

| Modus | Seite | Übersicht Zoom 29 Median | P95 | Zoom 10 Median | P95 |
| --- | --- | ---: | ---: | ---: | ---: |
| 1024 × 640 | Alliierte | 8,62 | 9,29 | 8,32 | 9,39 |
| 1024 × 640 | Deutsches Reich | 8,49 | 8,99 | 8,50 | 8,87 |
| 3456 × 1922 | Alliierte | 14,16 | 14,92 | 12,66 | 13,62 |
| 3456 × 1922 | Deutsches Reich | 14,13 | 14,91 | 12,64 | 14,90 |

Bei Zoom 10 waren im kleinen Fenster während der Bewegung 32 bis 33
Trupps im Bild, sonst alle 33. Der Bildschirm war gesperrt. macOS
meldete nach F11 den Moduswechsel bei gleichbleibenden 1024 × 640.
Der separate Vollbildstart mit `--resolution 3456x2168 --fullscreen`
lieferte 3456 × 1922. Der zusätzliche Bedienlauf bei 3456 × 2168
fand in einem randlosen Fenster statt. Die reguläre macOS-Animation
in die native Vollbildfläche ließ sich in dieser Sitzung nicht prüfen.

# Gelernte KI im macOS-Export · 15. Dezember 2026

**Automatisch verwendet die CPU.** Der kleine Prüfkandidat benötigte in
Pozières auf der CPU zusammen 2,48 ms für 324 Bewertungen, mit Metal
59,25 ms. Der GPU-Pfad überschritt beim 99. Perzentil mit 18,49 ms das
Budget von 16,67 ms bei 60 FPS. Eine höhere Bildrate oder bessere
Spielstärke ist damit nicht belegt. Der Standardexport enthält bis zur
[Freigabe](KI-Training.md#vorab-festgelegte-prüfung-für-30) kein Modell.

## Lokale Prüfung und Gerätewechsel

Ausgangspunkt war `589ba7f`. Im [Testexport](KI-Training.md#modell-im-spiel-prüfen)
lief der unten beschriebene Versuch mit Übungen, Generation 8, Modell
`e258fba0`, ONNX SHA-256 `4167d656eba849189f43f276333a6242277e140ca98545edcec16d0b6bc91e47`.
Beide Universal-Exporte bestanden die strenge Signaturprüfung einschließlich
der eingebetteten Bibliotheken. Für ONNX Runtime 1.23.2 wurde je ein
arm64- und x86_64-Binary geprüft, für die Metal-Brücke beide Architekturen.
Ausgeführt wurde die App auf dem M2 Pro. Ein Intel-Mac wurde nicht getestet.

Mit Netzsperre bestand `--ki-test` bei 1024 × 640 in beiden Apps.
Ohne Modell meldete der Schalter nach Aktivierung den Grund und null
Bewertungen. Mit Modell liefen im ersten Schritt drei CPU-Bewertungen.
Abschalten, Fortsetzen, Auswahl, Halt, Wertung, Uhr, Neustart, Menü,
gespeicherte Wahl und Kartenwechsel bestanden. Der C#-Lauf verglich
auf beiden Seiten zwölf vollständige Verläufe bei ausgeschaltetem Modell
über alle Profile, Stufen und individuelle Ausnahmen. Auch nach den drei
Heftvarianten und der freien Übung mit Seitenwechsel blieben die Zähler
für Modellzugriff, Sitzung, GPU-Start und Bewertung auf null.

Die [Gegenproben](../InferenceChecks/Program.cs) unterbrachen die Auswertung
durch Pause, F2, Halt, Neustart, Variantenwechsel und Aus/Ein. Alte Vorschläge
wurden verworfen. Die Freigabe in La Boisselle ließ den laufenden Auftrag
unverändert. Geprüft wurden auch fehlende Datei und Bibliothek, falsche
Prüfsumme, Schemafehler, NaN, Geräte- und Laufzeitausfall. Die 32 festen
Eingaben ergaben maximal 3,58 × 10⁻⁷ absolute Abweichung zwischen CPU
und Metal bei stabiler erster Wahl im Gleichstand.

`--spiele`, `--uebungsheft`, `--zielwahl`, `--eingriffe 10` und fünf
Trainingstests bestanden. Die Ausgaben von `1916`, `--wechsel 12`,
`--spiegel 50`, `--autonomie 20` und `--liga 25` blieben bytegleich.
Die Liga meldet weiterhin den unten dokumentierten offenen Fall 1931.

## Bildzeiten, Modellzeit und Speicher

Godot 4.8 .NET, Metal 4, Forward+, Apple M2 Pro, macOS 27.2.1, signierter
Export ohne Netz. [Messskript](../InferenceChecks/measure.py) mit
2880 × 1800, Zoom 10, 480 Bildern und 32 Simulationsschritten je Lauf.
Beaumont-Hamel und Pozières starteten mit 46 Bodentrupps. Die ersten
sechs Zeilen zeigen pro Spalte den Median aus drei Läufen mit wechselnder
Gerätereihenfolge. Für diese und die gebundenen Serre-Züge blieb der
Verlauf klassisch, auch wenn das Netz rechnete. Die weiteren Zeilen
sind Einzelmessungen. Bei der freien Variante und den beiden letzten
Kartenvergleichen gelten die tatsächlichen Entscheidungen des gewählten
Planers. Andere lokale Prozesse und kurze Läufe begrenzen die Aussagekraft.

Aktiv/sichtbar zählt zu Messbeginn aktive und maximal im Bild sichtbare
Bodentrupps. Alle Zeiten in ms. Schritt ist P95 der Bilder mit Spielschritt.
Bewertung umfasst alle Modellaufrufe der Messphase einschließlich Übergabe
und Warten. Metal misst darin ausschließlich GPU-Zeit des Zielwahl-Kernels
über `GPUStartTime` und `GPUEndTime` erfolgreich abgeschlossener
Metal-Befehlspuffer. Die Zahl der GPU-Aufträge stimmte dort mit den
Aufrufen überein. Sicht, Wegwahl, Eingaben, Ansteuerung und Auswahl
verblieben auf der CPU. Laden umfasst die Sitzung und gegebenenfalls den
Metal-Selbsttest. RSS bezeichnet den gesamten Prozess am Ende der Messung.

| Karte | Wahl | Aktiv/sichtbar | Aufrufe | Median | P95 | P99 | Schritt | Bewertung | Metal | Laden | RSS MiB |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | Aus | 44/11 | 0 | 10,54 | 10,97 | 11,40 | 11,61 | 0,00 | 0,00 | 0,00 | 853 |
| Beaumont-Hamel | CPU | 44/11 | 261 | 10,52 | 10,96 | 11,41 | 13,65 | 2,43 | 0,00 | 31,72 | 878 |
| Beaumont-Hamel | GPU | 44/11 | 261 | 10,57 | 11,04 | 15,14 | 18,65 | 44,63 | 5,95 | 35,51 | 875 |
| Pozières | Aus | 46/12 | 0 | 9,83 | 10,16 | 10,68 | 10,68 | 0,00 | 0,00 | 0,00 | 829 |
| Pozières | CPU | 46/12 | 324 | 9,85 | 10,28 | 11,06 | 12,72 | 2,48 | 0,00 | 31,41 | 853 |
| Pozières | GPU | 46/12 | 324 | 9,84 | 10,31 | 18,49 | 19,98 | 59,25 | 6,99 | 35,66 | 850 |
| Serre | Aus | 33/28 | 0 | 10,41 | 10,85 | 12,00 | 14,48 | 0,00 | 0,00 | 0,00 | 877 |
| Serre | CPU | 33/28 | 0 | 10,39 | 10,89 | 12,21 | 13,73 | 0,00 | 0,00 | 31,91 | 894 |
| Serre | GPU | 33/28 | 0 | 10,40 | 10,78 | 11,90 | 12,12 | 0,00 | 0,00 | 35,31 | 895 |
| Serre frei | Aus | 33/15 | 0 | 10,33 | 10,90 | 11,68 | 12,98 | 0,00 | 0,00 | 0,00 | 884 |
| Serre frei | CPU | 33/15 | 167 | 10,40 | 10,77 | 11,10 | 11,43 | 1,75 | 0,00 | 31,82 | 906 |
| Serre frei | GPU | 33/15 | 167 | 10,39 | 10,87 | 13,43 | 14,95 | 27,79 | 4,97 | 37,60 | 762 |
| Beaumont-Hamel mit Zielwahl | Aus | 44/11 | 0 | 10,59 | 11,02 | 11,40 | 12,65 | 0,00 | 0,00 | 0,00 | 791 |
| Beaumont-Hamel mit Zielwahl | CPU | 44/10 | 240 | 10,41 | 11,22 | 11,95 | 12,13 | 2,32 | 0,00 | 75,96 | 882 |
| Beaumont-Hamel mit Zielwahl | GPU | 44/10 | 240 | 10,50 | 11,16 | 13,06 | 21,94 | 41,10 | 5,69 | 36,88 | 874 |
| Pozières mit Zielwahl | Aus | 46/12 | 0 | 9,87 | 10,28 | 10,86 | 12,99 | 0,00 | 0,00 | 0,00 | 837 |
| Pozières mit Zielwahl | CPU | 46/11 | 329 | 9,80 | 10,37 | 11,38 | 17,62 | 2,48 | 0,00 | 31,85 | 853 |
| Pozières mit Zielwahl | GPU | 46/11 | 329 | 9,80 | 10,31 | 19,17 | 21,00 | 60,15 | 7,19 | 35,70 | 853 |

Bei den 33 Trupps in drei Zügen in Serre gab es keine freien Teilnehmer.
Diese Zeilen messen ausschließlich den Spiel- und Darstellungsaufwand.
Auf Stufe 4 ohne Zugbindung liefen 167 Bewertungen je aktivem Modell.

## Probelauf für #30

Die [Kriterien und Aufteilung](KI-Training.md#vorab-festgelegte-prüfung-für-30)
stehen vor dem Langlauf fest. Ein eigenständiger CPU-Block mit vier
Arbeitern und allen drei Profilen lieferte 32 abgeschlossene Trainingsspiele
in 8,02 s ohne Zeitüberschreitung. Davon entfielen 7,00 s auf die Simulation
einschließlich der Protokolle, 0,589 s auf Lesen, 0,419 s auf Lernen mit
50.976 Entscheidungen und 0,002 s auf die Sicherung. Summiert über die
parallelen Partien dauerten die Modellabfragen 131 ms und das Schreiben
1.393 ms. Beides ist bereits in der Simulationszeit enthalten. Der Bericht
benötigte 0,8 ms, der ONNX-Export mit Ausgabevergleich 78 ms. Die Spitzen
lagen bei 89 MiB für die Simulation und 250 MiB für den Trainer.
Die Hochrechnung aus einem Block ergibt rund sieben Stunden. Sie sagt
wenig über spätere Gewichte, Auslastung und Zeitüberschreitungen aus.

# Lokales KI-Training · 15. Dezember 2026

**Die klassische KI bleibt im Spiel aktiv.** Das neue Entwicklungswerkzeug
für #24–#26 verändert durch Selbstspiel die Zielwahl. In der kleinen
Validierung gewann kein Kandidat häufiger als die Referenz. Die nachfolgende
Voruntersuchung belegt noch keine Freigabe für #30.
Alle folgenden Zahlen stammen aus automatischen Partien. Sie erlauben
keine Aussage über die Entlastung menschlicher Spieler.

## Prüfung des Spielkerns und der Fortsetzung

Ausgangspunkt war `1cdf0ea`. Die vollständigen Standardausgaben von
`1916`, `--wechsel 12`, `--liga 25`, `--spiegel 50` und `--autonomie 20`
waren vor und nach dem Umbau bytegleich. **`--liga 25` meldet auf beiden
Ständen einen Fehler.** In einer von 600 Partien blieb beim Diagnoselimit
von 3.600 Schritten das Ergebnis offen (Beaumont-Hamel, HQ, Startwert 1931,
Blue Normal gegen Leicht, Differenz −172). Das Zeitlimit blieb unverändert.
Die anderen vier Aufrufe bestanden. `--eingriffe 10`, `--spiele`,
`--uebungsheft`, `--spielserie 10008` und `--uebungslauf 10008 Normal`
liefen ebenfalls durch. Der Godot-4.8-.NET-Export für macOS bestand
`codesign --verify --deep --strict` ohne Modell oder Trainingsumgebung im Paket.

`--zielwahl` vergleicht bei beiden Eröffnungen und Seiten jeden Schritt
mit einem Bewerter, der die klassische Wahl zurückgibt. Eine erste Fassung
behandelte Sonderaufgaben beim Zuschalten anders. Jetzt bleibt die
Reihenfolge der Teilnehmer gleich und nur freie Trupps erreichen das
Netz. Die Prüfungen umfassen einen festen Umweg, Longueval, verändertes
Punktetempo in Serre, verdeckte Trupps, geheime Aufträge, gebundene
Einheiten, ungültige Antworten und einen Halt während der Auswertung.

[Die fünf Integrationstests](../Training/test_series.py) prüfen unter
anderem die **Planung** von 50.000 eindeutigen Paaren, die Trennung der
Startwerte, den Ersatz eines Paares nach Zeitüberschreitung und die
Wiederaufnahme mit anderer Parallelität. Einzel-, Parallel- und
fortgesetzte Läufe lieferten bei vollständigen Partien, Wettlauf und
Umweg identische Protokolle. Zusätzlich wurde der CPU-Trainer im zweiten
Block mit SIGINT unterbrochen. Nach Wiederaufnahme stimmten die Prüfsummen
aller 24 Protokolle und die ONNX-Datei mit dem durchgehenden Lauf überein.

## CPU und Metal im Entwicklungswerkzeug

Apple Silicon, macOS 27.2.1, Python 3.12.16, PyTorch 2.6.0, vier parallele
Partien, Blockgröße vier, Lernschritte mit bis zu 1.024 Beispielen.
Die [kurzen Aufrufe](KI-Training.md#einrichtung-auf-macos) verwendeten je
zwölf vollständige Partien und zwölf Übungen aus Umweg und Wettlauf.
Für den Metal-Lauf sperrte `sandbox-exec` mit `(deny network*)` den
Netzzugriff einschließlich der C#-Kindprozesse. Bei ausgeblendeter GPU
meldete das Werkzeug die fehlende Verfügbarkeit und wählte die CPU.

| Tatsächliches Gerät | Simulation inkl. Protokoll | Lesen | Lernen | Stand sichern | Blockzeit gesamt | Spitzenwerte Simulation / Trainer |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| CPU nach Rückfall | 7,33 s | 0,32 s | 0,14 s | 0,005 s | 7,80 s | 84 / 248 MiB |
| Metal `mps:0` | 6,91 s | 0,33 s | 0,90 s | 0,021 s | 8,21 s | 83 / 456 MiB |

Die maximal gemeldete Metal-Treiberbelegung betrug 31,4 MiB. Beide
Läufe verarbeiteten 22.876 Entscheidungen. Die drei Updates änderten
die bevorzugte Aktion bei 7, 46 und 0 der jeweils 1.024 ersten identischen
Beobachtungen vor und nach dem Schritt. Die 24 Verläufe stimmten über
beide Geräte überein. Die Gewichte unterschieden sich numerisch.
Die maximale absolute Abweichung zwischen C# und PyTorch betrug 1,79 × 10⁻⁷,
zwischen PyTorch und ONNX Runtime 2,68 × 10⁻⁷ bei einer Grenze von
2 × 10⁻⁵. Parallele Prüfläufe, kurze Messdauer und Initialisierung
begrenzen die Aussagekraft des Zeitvergleichs.

## Wirkung zusätzlicher Übungen und Wechselkosten

Die drei CPU-Reihen nutzten dieselbe Initialisierung (426), Normal, beide
Orte, Siegmodi und Seiten sowie beide Eröffnungen (20000 und 20001).
Jede Reihe trainierte acht Generationen mit je vier vollständigen
Partien. Zwölf Partien waren Selbstspiel, zehn gegen die Referenz und
zehn gegen frühere Stände. Mit Übungen kamen 48 gesonderte Versuche
in den drei freigegebenen Aufgaben hinzu (Version 1, 10008–10015).
Jeder Versuch enthielt Modellentscheidungen zwischen erreichbaren Zonen.
In der dritten Reihe kam zum Spielergebnis ein Abzug von 0,05
für einen Wechsel hinzu. Er bleibt standardmäßig deaktiviert.

```sh
python Training/run.py train build/basis --games 32
python Training/run.py train build/uebungen --games 32 --exercises umweg wettlauf infanteriemassenangriff
python Training/run.py train build/wechsel --games 32 --switch-cost 0.05
python Training/run.py collect build/klassisch --subset Validation --games 32 --block 16
for lauf in basis uebungen wechsel; do
  python Training/run.py collect "build/vergleich-$lauf" --subset Validation --games 32 --block 16 \
    --model "build/$lauf/block-0000008/weights.json"
done
python Training/compare.py build/klassisch build/vergleich-basis build/vergleich-uebungen build/vergleich-wechsel
```

Die Basisreihe brauchte für 53.894 Lernbeispiele 14,06 s, davon
13,01 s für die Simulation und 0,37 s für das Lernen. Die einzelnen
Partien meldeten zusammen 170 ms Modellabfrage und 1.521 ms Schreiben
der Entscheidungszeilen. Diese Zeiten überlappen sich bei vier parallelen Partien.
Es entstanden 6,43 MiB komprimierte Protokolle vor dem Löschen.
Die lineare Schätzung für 100.000 Partien unter denselben Bedingungen
beträgt 12,2 Stunden und rund 958 MiB bleibende Dateien. Der dokumentierte
[Befehl für 100.000 Spiele](KI-Training.md#eine-serie-planen-und-fortsetzen)
verwendet größere Blöcke und alle drei Profile. Als Funktionsprüfung
lief mit `--stop-after 1` nur der erste Block mit 32 Partien in 6,58 s
ohne Zeitüberschreitung. Der vollständige Langlauf und die abschließende
Prüfung stehen aus.

Die Validierung setzte jeweils nur auf der betrachteten Seite die letzte
Generation ein. Für jeden Lauf galten dieselben 32 Partien mit 20016
und 20017. Der klassische Gegenpart blieb unverändert. Leerlauf ist der
Anteil der freien Truppschritte ohne Ziel oder Aufgabe. Ankünfte zählen
je Trupp nur einmal. Die letzte Spalte zählt gegenüber der klassischen
Referenz geänderte Verläufe. `--detail` schlüsselt nach Karte, Modus,
Profil und Seite auf.

| Rolle | Reihe | Siege / 16 | Wechsel | Leerlauf | Ankünfte | Andere Verläufe |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Gegner | Klassisch | 8 | 125 | 0,45 % | 251 | 0 |
| Gegner | Basis | 8 | 125 | 0,45 % | 251 | 1 |
| Gegner | Mit Übungen | 7 | 49 | 0,43 % | 258 | 13 |
| Gegner | Mit Wechselkosten | 7 | 129 | 0,43 % | 259 | 7 |
| Stufe 4 | Klassisch | 1 | 142 | 11,73 % | 268 | 0 |
| Stufe 4 | Basis | 1 | 142 | 11,73 % | 268 | 0 |
| Stufe 4 | Mit Übungen | 1 | 34 | 12,14 % | 280 | 16 |
| Stufe 4 | Mit Wechselkosten | 1 | 126 | 11,65 % | 259 | 12 |

Bei Wechselkosten erzielte der Gegner außerdem ein Unentschieden.
Kein Kandidat wählte in der Validierung ausdrücklich Abwarten. Trotzdem
stieg bei der Reihe mit Übungen der Leerlauf auf Stufe 4. In der
Grabenherrschaft gewann dieser Gegner in Beaumont-Hamel drei von vier
Partien gegenüber zwei der Referenz, in Pozières keine gegenüber zwei.
Für belastbare Aussagen zur Spielstärke sind zwei Startwerte zu wenig.

Zusätzlich liefen die zurückgehaltenen Übungen 10032–10035 je Seite
einmal klassisch und einmal mit dem Übungsmodell. Pro Aufgabe dient
`collect --subset Validation --games 8 --block 8 --lesson <Kennung>`
mit und ohne `--model build/uebungen/block-0000008/weights.json` als
Gegenprobe. Alle Modellversuche enthielten mehrere erreichbare Zonen.

| Aufgabe | Gelöst klassisch / Modell | Mittlere Spielzeit Blue klassisch / Modell | Mittlere Spielzeit Gold klassisch / Modell |
| --- | ---: | ---: | ---: |
| Wettlauf | 8 / 4 | 14,50 / 14,00 s | 14,50 / 13,25 s |
| Umweg | 8 / 8 | 10,00 / 10,00 s | 10,00 / 10,00 s |
| Massenangriff mit freien Trupps | 8 / 8 | 79,50 / 87,50 s | 100,38 / 101,81 s |

Damit genügt die seltenere Neuzuweisung allein nicht für eine Freigabe.
Der Wettlauf verschlechterte sich auf beiden Seiten. Die endgültigen
Testwerte bleiben zurückgehalten. Kein Kandidat wird ausgeliefert.

# Übungsspiele, Longueval und Serre · 15. Dezember 2026

Die neun Aufgaben #55 bis #63 verwenden das Heft aus #51 und die
Karten #52 bis #54. In beiden Durchläufen der [Bedienprüfung](../Game/ExerciseBookCheck.cs)
startete jede Aufgabe über das Übungsheft auf beiden Seiten. Die Tests
nutzen die normalen Menüs, Maus- und Tastatureingaben, prüfen das
Ergebnis und starten dieselbe Lage erneut. Für die automatisierten
Versuche verwendet das Heft eine eigene Bestzeitdatei.

## Reproduktion

Nach dem [macOS-Build](Erweiterungen.md#prüfen-auf-macos) im Projektstamm
folgende Prüfungen ausführen. Für das kleine Fenster nach dem
Trenner `--` jeweils `--klein` ergänzen. Für die Eingabeprüfung bei einem
ausbleibenden Vollbildwechsel gibt es zusätzlich `--windowed` vor
und `--fensterstart --klein` hinter dem Trenner. Die normale
Vollbildprüfung verlangt weiterhin die native Zeichenfläche.
Während der Entwicklung blieb der Vollbildwechsel anfangs mehrfach
bei 1280 × 800 hängen. Die abschließenden Prüfungen beider Karten
und des Hefts erreichten 3456 × 2168 mit dem normalen Start.
Der zusätzliche Fensterstart bestand die Prüfung für La Boisselle.
Auch die bisherige Abnahme mit der ersten Heftaufgabe, freier
Übung und allen 24 regulären Gefechten bestand bei 1024 × 640.

```sh
dotnet run -c Release --project Checks -- --spiele
dotnet run -c Release --project Checks -- --spielserie 10008
dotnet run -c Release --project Checks -- --uebungsheft
dotnet run -c Release --project Checks -- --la-boisselle
dotnet run -c Release --project Checks -- 1916
codesign --verify --deep --strict build/Redoubt.app
app="$PWD/build/Redoubt.app/Contents/MacOS/Redoubt"
mkdir -p build/spiele-pruefung
"$app" --fullscreen --disable-vsync -- --spiele --aufnahme="$PWD/build/spiele-pruefung"
"$app" --fullscreen --disable-vsync -- --uebungskarten --aufnahme="$PWD/build/spiele-pruefung"
"$app" --fullscreen -- --abnahme --klein
```

## Kern und Übungsziele

[Checks/Exercises.cs](../Checks/Exercises.cs) prüft 54 Kombinationen
aus Aufgabe, Übungsart und Seite mit Erfolg, gezieltem Fehler und
Wiederholung. Die 40 Startwerte der Herausforderung ergeben außerdem
720 geprüfte Startaufstellungen. Diese Startprüfung kontrolliert die
Gültigkeit der jeweiligen Aufstellung. Sie spielt die 720 Varianten
nicht vollständig bis zum Ergebnis durch.

| Aufgabe | Geprüfte Beobachtung |
| --- | --- |
| #55 Trommelfeuer | Beide Seiten erkennen eine Linie aus 36 Feldern, auch mit Einbruch. Vorschau, falscher Modus, verfrühter Halt, fremder Auftrag und gemeinsamer Stopp werden unterschieden. Im Export erscheint das Signal nach fünf Spielsekunden. |
| #56 Sperrfeuer | Die Referenz umfasst 21 Felder, davon acht angenommen und 13 ausgelassen. Die Gegenrichtung zählt. Im Export bleiben nach ungültigem Endpunkt und zweiter Vorschau mit Esc bzw. Rechtsklick die bestätigten Felder erhalten. |
| #57 Hinterhalt | Trichter und stehendes Haus durchlaufen die Zustandsanzeige. Prognose vor F3, Vergleich mit der wirklichen Gegensicht, Rückkehr und Halt. Mit allen drei Gegnerprofilen bleibt F3 gesperrt. |
| #58 Infanteriemassenangriff | Drei Offiziere mit je zehn Mitgliedern. B muss 120 Schritte ohne Verlust gehalten werden. Verlust und erneute Einnahme starten die Frist neu. Erst danach zählt der Eintritt in C. Der Vergleich nutzt dieselben 33 Einheiten. |
| #59 Wettlauf um 300 | Aus 288 zu 280 wird nach zehn Wertungen 298 zu 300. Die Prognose bleibt bei abweichendem Verlauf erhalten. Eine Übernahme zählt ab Schritt 40, ein Gleichstand nach gleichzeitiger Wertung bleibt unentschieden. |
| #60 Der längere Weg | Ab (38,18) liegen beide Zielmitten 9,22 Felder entfernt. In beiden Perspektiven dauern A und B bei geschlossenem Norddurchgang 52 und 27 Schritte, nach Tausch 27 und 66. Die Vorschau zeigt Wegfelder. Diagonalen und Straßenzeiten gehen in die tatsächliche Bewegung ein. Bei blockiertem A bleibt der Auftrag für B erhalten. |
| #61 Führungswechsel | Zuweisung und Übernahme sind getrennt. Kaserne mit freiem Ausgang, Doppelbestellung, Storno, Neubestellung und Auflösung geprüft. Persönlicher Halt und gespeicherter Zugauftrag bleiben bei der Übergabe erhalten. |
| #62 Halt und Freigabe | Halt und Stellung enden gemeinsam, der dritte Auftrag bleibt erhalten. Der Sonderfall prüft Stufenwechsel, Rückkehr zur Vorgabe und den abgelehnten Gegenbefehl. |
| #63 Sanitätsdienst | Drei Verwundete, Vergleich der Stufen 1 und 3 und zweiter Sanitäter mit anfänglich blockiertem Zugang. Der erste Gesundheitszuwachs bestimmt die Wartezeit. Eine gleichzeitige doppelte Zuweisung würde die Prüfung abbrechen. |

## Trennung der KI-Versuche

[Checks/ExerciseDecisions.cs](../Checks/ExerciseDecisions.cs) prüft
die freien Alternativen im Sichtvergleich, die feste Änderung bei
den Linienaufgaben und den Ausschluss gebundener Trupps. Bei gleichem
Verlauf bleiben die erlaubten Alternativen und die klassische Wahl
mit und ohne verborgenen Trupp gleich. Für die Linienaufgaben sinkt
die Zahl der freien Trupp-Ziel-Paare mit dem Ereignis von vier auf
zwei. Auf beiden Seiten wechselt der freie Trupp sein Ziel und
erreicht eine Zone.

Für 10008, 10032 und 10036 entstanden je sechs Ausgaben der
klassischen Referenz in den getrennten Teilmengen. Der zweite Lauf
mit 10008 war bytegleich. Die Prüfung kontrolliert die Trennung,
ohne ein Modell zu trainieren oder auszuwählen. Die [Aufteilung](Erweiterungen.md#abgrenzung-zum-ki-training)
bleibt unabhängig von menschlichen Versuchen. Die 96 Befehlswechsel
aus `--wechsel 12` und die 1.680 Partien aus `--liga 10`,
`--spiegel 40`, `--autonomie 20` und `--eingriffe 10` blieben
gegenüber #52 (a14459d) bytegleich.

## Karten und Bildzeiten

Godot 4.8 .NET mit Metal 4 und Forward+ auf dem Apple M2 Pro.
Beide Karten bestanden im signierten Export die [Kartenprüfung](../Game/LaBoisselleCheck.cs)
in beiden Größen und Perspektiven. Auf Longueval stimmten 13.680
Feldmitten und 2.340 Bauecken, auf Serre 16.800 Feldmitten und
2.800 Bauecken in den geprüften Kamerastellungen. Alle Minikartenfelder
ließen sich zurückübersetzen. Spielfeld und Minikarte lieferten
denselben Weg wie der C#-Kern. Die Detailwechsel bei 3,8 und 10
wurden in beiden Richtungen geprüft. In Longueval sind stehende
Gebäude und Ruinen zwischen den Schneisen unterscheidbar. Auf Serre
geben die vier kleinen Baumgruppen und die beiden Grabenlinien
Orientierung. Vorhandene Gebäude der Seiten behalten ihre gemeinsame
Flagge. Die neuen Gehölze sind neutral.

Die folgenden Angaben sind Median / 95. Perzentil der Bildabstände in
Millisekunden. Pro Messung liefen 20 Bilder zum Aufwärmen und 120
Messbilder ohne VSync und ohne Bildratenlimit. Natives Vollbild mit
FXAA, kleines Fenster mit zweifacher MSAA. In der freien Übung sind
68 Einheiten aktiv, davon 34 eigene einschließlich HQ. Je nach Seite
und Karte waren bei Zoom 2 ein oder zwei, bei Zoom 10 elf bis dreizehn
und in der Übersicht alle 34 eigenen Einheiten im Bild.

| Karte und Seite | Auflösung | Zoom 2 | Zoom 10 | Übersicht |
| --- | --- | --- | --- | --- |
| Longueval britisch | 3456 × 2168 | 11,77 / 11,93 | 13,76 / 13,87 | 13,41 / 13,52 |
| Longueval deutsch | 3456 × 2168 | 14,02 / 14,80 | 14,12 / 14,38 | 13,41 / 13,47 |
| Serre britisch | 3456 × 2168 | 13,29 / 13,45 | 13,87 / 14,01 | 14,68 / 16,18 |
| Serre deutsch | 3456 × 2168 | 12,82 / 13,06 | 14,07 / 14,22 | 13,60 / 13,69 |
| Longueval britisch | 1024 × 640 | 8,20 / 14,84 | 4,01 / 11,20 | 6,40 / 8,18 |
| Longueval deutsch | 1024 × 640 | 3,58 / 13,07 | 4,56 / 13,79 | 6,93 / 11,24 |
| Serre britisch | 1024 × 640 | 7,54 / 12,54 | 3,98 / 12,87 | 7,39 / 10,56 |
| Serre deutsch | 1024 × 640 | 3,85 / 14,88 | 4,02 / 12,57 | 7,54 / 10,42 |

### Großgefecht auf Serre

`--spiele` startet die geführte Lage 1916 mit drei Zügen, Stufe 3
und ohne Computergegner. Die Kamera blickt bei Zoom 10 ohne Drehung
auf den mittleren Zug. Alle drei Zugzeilen sind sichtbar, die Auswahl
per Zeile umfasst jeweils elf Einheiten. Beide Hauptquartiere und die
33 Bodeneinheiten ergeben 35 aktive Einheiten. Die Formation bewegt
sich während der Messung. Die sichtbare Anzahl zählt die Positionen
der Truppmarken im Spielfeld. Im kleinen Fenster verlässt zeitweise
eine Marke den sichtbaren Bereich.

| Seite | Auflösung | Sichtbare Trupps | Median / P95 in ms |
| --- | --- | --- | --- |
| Britisch | 3456 × 2168 | 33 | 13,95 / 14,72 |
| Deutsch | 3456 × 2168 | 33 | 13,89 / 14,02 |
| Britisch | 1024 × 640 | 32–33 | 8,34 / 12,71 |
| Deutsch | 1024 × 640 | 32–33 | 5,25 / 12,28 |

Die Messung ergänzt #29 mit **null Modellentscheidungen**. Der
anschließende Vergleichslauf löst die Aufgabe ohne Zugbindung.
Das [Prüfziel für #41](Spieltest.md#vergleich-mit-und-ohne-zugführung-für-41)
erfordert weiterhin menschliche Vergleichspaare.

# Übungskarte La Boisselle · 14. Dezember 2026

Für [#52](https://github.com/dr-dimitri/redoubt/issues/52) wurden beide
Startseiten im [C#-Kern](../Checks/LaBoisselle.cs) und im
[signierten macOS-Export](../Game/LaBoisselleCheck.cs) geprüft.
Nach dem [Bauen](Erweiterungen.md#prüfen-auf-macos) im Projektstamm
lassen sich die Prüfungen wie folgt wiederholen.

```sh
dotnet run -c Release --project Checks -- --la-boisselle
codesign --verify --deep --strict build/Redoubt.app
app="$PWD/build/Redoubt.app/Contents/MacOS/Redoubt"
mkdir -p build/bois build/bois-klein
"$app" --fullscreen --disable-vsync -- --la-boisselle --aufnahme="$PWD/build/bois"
"$app" --fullscreen --disable-vsync -- --la-boisselle --klein --aufnahme="$PWD/build/bois-klein"
"$app" --fullscreen -- --abnahme --klein
```

## Kartenmerkmale für die Folgeübungen

| Aufgabe | Geprüfte Voraussetzung auf beiden Seiten |
| --- | --- |
| #55 Trommelfeuer | Jede der beiden Linien hat 36 Felder und mehrere Ausstiege. Von jedem Feld derselben Linie liefert `TrenchSection` dieselbe Feldmenge. Zu Beginn gibt es keine eingebrochenen Abschnitte. |
| #56 Sperrfeuer | Die freie Strecke von (24,30) bis (44,30) umfasst in beiden Richtungen dieselben 21 Felder. Die Testaufstellung ergibt eine zusammenhängende Teilmenge mit ausgelassenen Feldern. |
| #62 Halt und Freigabe | Drei freie Trupps erreichen beide Zonen bei belegten Startplätzen. Beim Wechsel auf Stufe 4 und gemeinsamer Freigabe entfallen zwei Bindungen. Der dritte Trupp erreicht sein Bewegungsziel. |

Die Beispielaufstellungen verwenden `Lesson` mit `RunSource.Check` aus
#51. In der Mulde wird kein Bodentrupp als Start akzeptiert und am
Kraterrand kein Bau. Die Tests erzeugen weder Heftaufgaben noch
Trainingsdaten. Der vollständige Kernlauf `1916` bestand. Die Protokolle
von `--wechsel 12` (96 Wechsel) und den 1.680 Partien aus `--liga 10`,
`--spiegel 40`, `--autonomie 20` und `--eingriffe 10` blieben gegenüber
dem Stand mit #51 bytegleich.
Die bestehende Exportabnahme bei 1024 × 640 bestand für das
Übungsheft, die freie Übung auf den bisherigen Karten und alle
24 regulären Gefechte.

## Bild und Eingabe

Godot 4.8 .NET, Metal 4 und Forward+ auf dem Apple M2 Pro. Die freie
Übung startete je Seite mit einem HQ und drei Zügen zu je elf Einheiten.
Geprüft wurden der Wechsel zum Heft und zurück, Start, F3 und die
Rückkehr zur regulären Auswahl. Je Seite und Fenstergröße stimmten
13.680 Feldmitten in fünf Kameraeinstellungen, 2.340 Bauecken und
alle 2.736 Minikartenfelder mit dem Raster überein. Nach getrennten
Rechtsklicks auf Spielfeld und Minikarte entsprach der gezeichnete
Weg der Route im Kern. Beide Wege verliefen über den Rand um die Mulde.

Die Aufnahmen zeigen die neutralen Hausreste, den kleinteiligen
Trichtergürtel, die zusammenhängenden Gräben und den breiten
Kreidering. Der Ring bleibt auch in der Übersicht und auf der
Minikarte zu erkennen. Die Modellprüfung kontrolliert die drei
Blender-Netze und den Wechsel beim Überqueren von Zoom 3,8 und 10
in beiden Richtungen. Die [Vorschau](../Game/LaBoisselle.png) stammt
aus der Spielansicht ohne Bedienoberfläche bei Zoom 17.

**Bildzeiten in Millisekunden, Median / 95. Perzentil.** Je 20 Bilder
Vorlauf und 120 gemessene Abstände zwischen gerenderten Bildern.
Die Simulation erhält pro Bild 1/60 s. VSync und das übliche
Bildratenlimit der freien Übung sind für diesen Vergleich aus.
Gemessen wurden Nahansicht am Trupp, Krater bei Zoom 10 und Übersicht
(Zoom 59,5 im Vollbild, 61 im Fenster). Der 3D-Faktor war jeweils 1.

| Auflösung und Glättung | Startseite | Zoom 2 | Zoom 10 | Übersicht |
| --- | --- | ---: | ---: | ---: |
| 3456 × 2168, FXAA | Alliierte | 11,93 / 12,12 | 13,01 / 13,14 | 12,95 / 13,03 |
| 3456 × 2168, FXAA | Deutsches Reich | 14,04 / 14,78 | 13,21 / 13,48 | 12,95 / 13,04 |
| 1024 × 640, MSAA 2× | Alliierte | 6,57 / 12,68 | 8,09 / 16,50 | 7,53 / 12,85 |
| 1024 × 640, MSAA 2× | Deutsches Reich | 8,25 / 13,28 | 4,36 / 12,23 | 6,15 / 7,96 |

Die Werte gelten für die Startbelegung der freien Übung. Die
späteren Abläufe der drei Aufgaben benötigen eigene Messungen.

# Gemeinsames Szenariosystem und Übungsheft · 14. Dezember 2026

Die Aufgabe „Zwei Abschnitte“ auf der Grabenkarte von Beaumont-Hamel
prüft das [Szenarioformat](Erweiterungen.md#eine-aufgabe-ins-übungsheft-aufnehmen).
Nach dem [macOS-Export](Erweiterungen.md#prüfen-auf-macos) lassen sich
die Läufe im Projektstamm wiederholen.

```sh
dotnet run -c Release --project Checks -- --uebungsheft
dotnet run -c Release --project Checks -- --uebungslauf 10008 Normal
codesign --verify --deep --strict build/Redoubt.app
app="$PWD/build/Redoubt.app/Contents/MacOS/Redoubt"
"$app" --fullscreen -- --abnahme --klein
"$app" --fullscreen -- --abnahme --bestzeit-pruefen
```

Bei Startwert 1916 mit „Unterstützt“ wählt die
[Exportprüfung](../Game/LessonCheck.cs) in der Spielansicht einen
Trupp und gibt per Rechtsklick das Ziel B vor. Nach 120 Schritten
ist B gesichert. Der zweite Trupp erhält dann das Ziel A. Eine
zweite Sitzung verarbeitet dieselben Aufträge direkt im C#-Kern.
Nach jedem Abschnitt vergleicht der Test Einheiten, Besitz,
Punkte und das vollständige Übungsergebnis.

| Startseite im Export | Übungsart | Schritte | Spielzeit | Ziele | Punkte | Eingriffe |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Alliierte | Geführt | 187 | 46,75 s | 2 von 2 | 29 | 2 |
| Deutsches Reich | Selbstständig | 185 | 46,25 s | 2 von 2 | 29 | 2 |

Die [Kernprüfung](../Checks/Lessons.cs) spielt beide Übungsarten mit
beiden Startseiten. Sie lädt die 40 Startwerte aus dem Menü jeweils
als Gesamt- und Teilaufgabe und prüft versperrte Wege, widersprüchliche
Aufträge, Zeitablauf mit und ohne Teilerfolg, Abbruch, Neustart sowie
Sieg und Gleichstand bei vorbereiteten 299 Punkten. Ein verdeckter
gegnerischer Auftrag lässt die eigene Zielauswahl unverändert. Die
Startwerte 10008 und 10009 ergeben je zwei Trainingsläufe mit
unterschiedlichen Eröffnungen, 10032 ein Validierungspaar und 10036
ein Testpaar. `--uebungslauf 1916 Normal` weist die feste Lage mit
Rückgabewert 2 zurück. Es wurden keine Modellgewichte erzeugt.

Der signierte Export bestand die Abnahme mit Godot 4.8 .NET, Metal 4
und Forward+ auf dem M2 Pro bei 1024 × 640 und im Vollbild mit
3456 × 2168 Pixeln. In beiden Läufen stimmten die Ergebnisse im Heft
und in allen 24 regulären Gefechten überein. Auch die freie Übung
bestand auf beiden Karten. Die Prüfung umfasst F1, Änderungen über F2, F3,
Zeitlupe, Pause, Neustart, Teilwiederholung und Rückkehr ins Heft.
In der Herausforderung prüft sie die Lage ohne Gegner und mit allen
drei Gegnerprofilen. Der zweite App-Start liest vor dem ersten Versuch
die gespeicherte Bestzeit von 187 Schritten. Die Abnahme verwendet
dafür `user://uebungsheft-test.cfg`. Die persönlichen Zeiten bleiben
in `user://uebungsheft.cfg`. Mit `--nur-heft` endet die Abnahme vor der
freien Übung und den 24 regulären Gefechten.

Die Standardprüfung `1916` und `--wechsel 12` bestanden. Die Protokolle
der 96 Wechseltests und 1.680 Partien aus `--liga 10`, `--spiegel 40`,
`--autonomie 20` und `--eingriffe 10` blieben beim erneuten Lauf nach
der Anpassung der Zielauswahl bytegleich.

# Produktion, mobile Geschütze und Baulinien · 14. Dezember 2026

Die [Produktionsprüfung](../Checks/Production.cs) prüft auf beiden Karten
für beide Seiten und Siegmodi die vier Baufelder, die Produktionsfolge
und die Verteilung der drei Klassen hinter dem eigenen Graben.
Weitere Fälle prüfen blockierte Ausfahrten, halbes Bewegungstempo,
unpassierbare Gräben und Trichter, Bauradius und Feuerpause während
der Fahrt, Wiederaufbau auf einer Teilfläche und den Verlust des
Heimatflugplatzes im Flug. Die [Flugprüfung](../Checks/Airfields.cs)
prüft auch das Warten auf den ersten Auftrag und die Rückkehr bei
zwei eigenen Flugplätzen. Die Baulinien warten bei Nachschubmangel
und überspringen später belegte oder verlorene Felder.

Die Serien `--liga 10`, `--spiegel 40`, `--autonomie 20` und
`--eingriffe 10` endeten in allen 1.680 Partien innerhalb des Zeitlimits.
Die 96 Durchläufe von `--wechsel 12` umfassten 16.950 Eingaben und 84.688
Schritte. Die Ausgänge der Kasernen blieben an 962 Standorten für beide
Bestellmengen nutzbar. Die bekannten Unterschiede zwischen den Seiten
blieben in der Grabenherrschaft bestehen. Bei gleichen KI-Profilen
gewannen die Alliierten in Beaumont-Hamel auf Leicht, Normal und Schwer
20, 0 und 3 von jeweils 40 Partien, in Pozières 30, 33 und 35.

Der signierte macOS-Export bestand die Abnahme auf dem M2 Pro mit Metal
und Forward+ bei 1024 × 640, 2880 × 1800 und im Vollbild mit 3456 × 2168.
Jeder Durchlauf umfasste 24 Gefechte und die Übung. Die Eingabetests
prüften unter anderem alle vier Felder der Fabrik, Rechtsklick und Halt,
den Startauftrag am Flugplatz sowie das Ziehen und Anklicken von Baulinien.

Die Prüfung `--produktion` zeichnete beide Ausfahrten in 156 Bildern
auf. Die Modellprüfung erfasste beide Seiten, Flaggen, Detailstufen
und Schadenszustände bis zur Ruine. Die Messung
`--front --vergleich --zuege` lief mit 46 Trupps bei Zoom 10 und
2880 × 1800 Pixeln über je 480 Bilder.

| Karte | Bilder pro Sekunde | Median | 95. Perzentil |
| --- | ---: | ---: | ---: |
| Beaumont-Hamel | 96,4 | 10,15 ms | 11,50 ms |
| Pozières | 99,2 | 9,77 ms | 11,91 ms |

# Hinterhalt beim Computergegner · 14. Dezember 2026

Die [Planungsprüfung](../Checks/AmbushPlanner.cs) spielt 48 Aufstellungen
mit beiden Seiten, Karten, Siegmodi und Eröffnungen auf allen drei Stufen.
In jeder Aufstellung erreichte ein Infanterietrupp das Versteck,
tarnte sich und löste den Hinterhalt aus.
In sechs regulären Eröffnungen der Grabenherrschaft in Beaumont-Hamel
stellte der Computer auf jeder Stufe und Seite selbst einen Hinterhalt
auf. Die Spielerseite gab dabei keine Befehle.

Die Gegenproben betreffen fehlende Reserven, Aufträge an anderen Zonen,
Zugmitglieder, reservierte Felder, blockierte Wege und Sichtgrenzen.
Ein unsichtbarer Ballon änderte die Zielwahl nicht. Verhinderte er die
Tarnung, beendete der Computer den Versuch nach zwölf Spielsekunden.
Die Prüfung erfasst auch die Rückkehr zur normalen Planung nach Zeitablauf,
Verlust der Zone oder Gefahr für das HQ.

Die Serien `--liga 10`, `--spiegel 40`, `--autonomie 20` und
`--eingriffe 10` endeten in allen 1.680 Partien innerhalb des Zeitlimits.
Die 96 Durchläufe von `--wechsel 12` umfassten 16.720 Eingaben und 83.533
Schritte. Die bekannten Seitenunterschiede blieben bestehen. Bei gleichen
Profilen gewannen die Alliierten in der Grabenherrschaft in Beaumont-Hamel
auf Leicht, Normal und Schwer 17, 0 und 0 von jeweils 40 Partien, in
Pozières 31, 37 und 22.

Ein zusätzlicher Durchlauf der 240 Ligapartien erfasste nach jedem
Simulationsschritt auf beiden Seiten den Übergang zu `AfterAmbush`.
Von 26 Auslösungen entfielen 19 auf Trichter und sieben auf Häuser.
Auf Normal waren es sechs, auf Schwer 20. Leicht löste in dieser Serie
keinen Hinterhalt aus. Die Zahl der Auslösungen sagt nichts über die
Trefferquote aus.

Der signierte macOS-Export bestand die Abnahme bei 1024 × 640 mit
Metal und Forward+ auf dem M2 Pro. Die 24 Gefechte umfassten beide
Karten, Seiten und Siegmodi auf allen drei Stufen. Die Übung mit
Seitenwechsel und manuellem Hinterhalt bestand auf beiden Karten.

# Hinterhalt · 14. Dezember 2026

[Die Kernprüfung](../Checks/Ambush.cs) prüft beide Seiten auf beiden
Karten mit und ohne Zielgräben. Sie deckt die Auswahl des nächsten
erreichbaren Infanterietrupps, ungültige Ziele, den Vorrang vor
Zugaufträgen, unterbrochene Vorbereitung, Tarnung, Aufdeckung,
Flächenschaden und Hauseinsturz ab. In 500 Fällen mit einem geschützten
Ziel ergab der einmalige Schuss 448 vollständige Truppverluste und
52 Fehlschüsse. Die Wiederholung lieferte dieselbe Folge.

Der Wechseltest mit `--wechsel 12` umfasste 96 Durchläufe, 16.656
Eingaben und 83.212 Schritte. Die jeweils 240 Partien von `--liga 10`
und `--autonomie 20` endeten innerhalb des Testzeitraums. In dieser
ersten Fassung erteilte nur der Spieler den neuen Befehl.

Die macOS-Abnahme mit Godot 4.8 .NET lief bei 1024 × 640, 2880 × 1800
und 3456 × 2168 mit jeweils 24 Gefechten und der beidseitigen Übung.
[Der Eingabetest](../Game/ExerciseCheck.cs) prüft Umschalt + H,
Infanteriemenü, Esc, F2, F3, Halt und das erneute Erteilen. In
Beaumont-Hamel löste der Test den Hinterhalt in einem Granattrichter
aus, in Pozières in einem beschädigten Haus. Die Aufnahmen der Gegenseite
zeigen das einsehbare Feld ohne Markierung des verborgenen Trupps.

Die Standardmessung mit `--front --vergleich --zuege` auf dem M2 Pro
verwendete Metal und Forward+ bei 2880 × 1800, Kameragröße 10 und
46 Trupps. Pro Karte waren bis zu fünf gleichzeitig sichtbar. Die
480 Bilder je Karte liefen ohne Bildratenbegrenzung und ohne aktive
Zielvorschau.

| Karte | Bilder pro Sekunde | Median | P95 | P99 |
| --- | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | 101,3 | 9,53 ms | 11,18 ms | 13,25 ms |
| Pozières | 100,3 | 9,70 ms | 11,42 ms | 13,43 ms |

# Staffelung, Sperrfeuer und Flugbahn · 14. Dezember 2026

[FireOrders.cs](../Checks/FireOrders.cs) prüft drei schwere Stellungen bei
Dauerfeuer, Trommelfeuer und Sperrfeuer. Die ersten sieben Schüsse fielen
in den Schritten 1, 41, 81, 121, 161, 201 und 241. Bei sieben Stellungen
wechselten die Abstände zwischen 17 und 18 Schritten. Eine Gruppe mit
einem Geschütz jeder Klasse kam in 120 Schritten auf 37 verschiedene
Schusszeitpunkte. Eine dichtere Gruppe mit drei
leichten und drei Feldartilleriestellungen erreichte 27 verschiedene
Zeitpunkte in 30 Schritten.

Geprüft sind auch Zielwechsel, Rückbau, Teilstopp, Stopp je Seite,
Teilreichweite, eigene Hausbesatzung, gesperrte HQ-Felder und ungültige
Gegenbefehle. Die zufällige Feldfolge ließ sich mit demselben Startwert
wiederholen. Beim Wechsel des Startwerts änderte sie sich.

Die macOS-Abnahme mit Godot 4.8 .NET lief bei 1024 × 640, 2880 × 1800 und
3456 × 2168. Alle drei Durchläufe prüften jeweils 24 Gefechte und die
Übung mit drei schweren Geschützen. Die Eingaben umfassten das Ziehen
auf der Karte, zwei Klicks auf der Minikarte, die Taste I, Esc und die
getrennte Steuerung von Bodentrupps und Artillerie. Der Wechseltest mit
`--wechsel 12` umfasste 96 Durchläufe, 16.711 Eingaben und 83.498 Schritte.
Die Vergleichsreihen mit `--liga 10`, `--spiegel 40`, `--autonomie 20`
und `--eingriffe 10` umfassten 1.680 Partien.

Blender 5.3.1 und Cycles renderten die 44 Modelle aus `Effects.glb`.
Bei den 43 bisherigen Modellen blieben die Geometrie und die
Vertexattribute unverändert. Die [Aufnahme](#kaserne-flächenschaden-und-rauch)
zeigt das Fluglicht in allen 36 Bildern vor dem Einschlag. Der Spielkern
prüft, dass es bei Pausen stehen bleibt, nach Rückbau weiterfliegt und
am tatsächlichen Einschlag endet. Außerhalb der Sicht wird der
gegnerische Flug ausgeblendet.

Die Frontmessung mit Metal und Forward+ auf dem M2 Pro verwendete
`--benchmark --macbook --kompakt --front --vergleich --zuege`, für
Pozières zusätzlich `--pozieres`. Bei 2880 × 1800, Kameragröße 10 und
46 Trupps einschließlich zweier voller Züge waren bis zu fünf gleichzeitig
im Bild. Pro Karte wurden 480 Bilder ohne Bildratenbegrenzung gemessen.

| Karte | Bilder pro Sekunde | Median | P95 | P99 |
| --- | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | 100,8 | 9,63 ms | 11,23 ms | 13,48 ms |
| Pozières | 100,5 | 9,70 ms | 11,22 ms | 13,36 ms |

# Sichtbares Bajonett und Explosionen aus Blender · 14. Dezember 2026

Blender 5.3.1 und Cycles haben alle 43 Modelle aus `Effects.glb`
gerendert. Der macOS-Export prüfte in Beaumont-Hamel und Pozières
bei 2880 × 1800 die Infanterie beider Seiten. Bei Kameragröße 0,92,
6 und 12 wechselte die Figur ohne Simulationsschritt zwischen beiden
Zuständen. Im Graben erschien automatisch dasselbe Modell wie bei
manueller Aktivierung. Die Tests im Spielkern prüfen zusätzlich den
sichtbaren Zustand für die Gegenseite beim Grabenangriff und nach dem Abbruch.

Für Handgranaten, leichte Artillerie, Feldartillerie, schwere Artillerie
und Flammenwerfer prüft `--benchmark --effekte` je vier Formen bei
Kameragröße 4,2 und 13,5. Alle haben fünf Bewegungsschichten. Die
Modellradien in Feldern betragen in dieser Reihenfolge 0,52, 1, 1,5,
2 und 0,88. Im Spielkern erschienen über 32 Startwerte alle vier
Varianten. Bei gleichem Startwert und bei beiden Seiten stimmten sie
überein. Für die [Einzelaufnahme](#kaserne-flächenschaden-und-rauch)
wählt der Test einen freien Bauplatz außerhalb der HQ-Fläche.

Die Messung mit Metal und Forward+ auf dem M2 Pro lief bei 2880 × 1800
mit `--benchmark --macbook --kompakt --front --vergleich --zuege`
und für Pozières zusätzlich mit `--pozieres`. Bei Zoom 10 waren von
46 Trupps einschließlich zweier voller Züge bis zu fünf gleichzeitig
im Bild. Gemessen wurden je 480 Bilder ohne Begrenzung der Bildrate.

| Karte | Bilder pro Sekunde | Median | P95 | P99 |
| --- | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | 103,4 | 9,60 ms | 10,10 ms | 10,51 ms |
| Pozières | 103,6 | 9,52 ms | 10,23 ms | 11,21 ms |

# Beidseitige Übung und Bajonett · 14. Dezember 2026

Der signierte macOS-Export bestand die Prüfung mit Metal und Forward+
bei 1024 × 640. Die Übung startete in Beaumont-Hamel auf alliierter und
in Pozières auf deutscher Seite. Geprüft wurden beide Richtungen des
Seitenwechsels per F3 und Schaltfläche, Aufträge beider Seiten, Neustart,
die vier Infanterietrupps im ausgewählten Zug und die Automatik beim
Grabenangriff. Auch alle 24 Partien im HQ-Gefecht und in der
Grabenherrschaft liefen bis zum Ende. Auf „Leicht“ prüft die App in
beiden Spielweisen zusätzlich X und die Schaltfläche sowie die Sperre
des Seitenwechsels.

Auf dem M2 Pro erreichte die Übung bei 2880 × 1800 mit ruhender Kamera
auf beiden Karten 30,1 Bilder pro Sekunde in der Übersicht und bei
Zoom 10 am HQ. Das Spiel begrenzt diese Ansichten auf 30 Bilder pro
Sekunde. Gemessen wurde mit `--benchmark --uebung --macbook --kompakt`,
für Pozières zusätzlich mit `--pozieres`.

Die Kernprüfung in `Checks/Initiative.cs` ermittelte bei jeweils 500
Startwerten pro Seite 49 Fehlschüsse ohne Deckung. Sie prüft auch
Eintritt und Austritt am Graben, manuelle Wahl, Auftragsabbruch,
gegnerische Sicht, den Angriff auf ein besetztes Grabenfeld und
gleichzeitige Verluste an einer diagonalen Grabenverbindung.

Die Vergleichsreihen umfassten 1.680 Partien mit `--liga 10`,
`--spiegel 40`, `--autonomie 20` und `--eingriffe 10`. Die bekannten
Seitenunterschiede in der Grabenherrschaft bleiben deutlich. Bei gleichen
KI-Stufen gewannen die Alliierten in Beaumont-Hamel auf Leicht, Normal
und Schwer jeweils 17, 0 und 0 von 40 Partien. In Pozières waren es
32, 37 und 20 von 40.

# Gebietsverteidigung und Ausbildung beim Offizier · 14. Dezember 2026

**Gebiet A in Beaumont-Hamel.** Der Test in der macOS-App bildet einen
Zug mit zehn Mitgliedern plus Offizier. Ein Teil der Trupps kommt per
Bestellung, zwei vorhandene Trupps per Umschalt und Rechtsklick auf die
Zugzeile und auf den Offizier auf der Karte. Nach dem Marsch nach A und
dem Befehl **Gebiet verteidigen** belegt der Zug sieben der neun Trichter
im Radius von sechs Feldern. Die beiden übrigen liegen unmittelbar neben
besetzten Trichtern. Alle elf Einheiten stehen getrennt und A bleibt
unter eigener Kontrolle. Die gegnerischen Übungszüge bleiben an ihrer Linie.
Die Aufnahmen heißen `Offiziersauftrag`, `Verteidigung` und `Verteidigung-A`.

**Stellungen am südlichen Kartenrand.** Nach dem Marsch von A zum Feld
(37, 29) und dem erneuten Verteidigungsbefehl besetzt der Zug alle vier
Trichter im Kreis. Die macOS-Abnahme prüft in jedem der folgenden 80
Schritte (20 Spielsekunden), dass alle elf Einheiten ihren Platz halten.
Die Aufnahme heißt `Verteidigung-Kartenrand`.

`--zuege` prüft drei Startaufstellungen am Kartenrand und einen Fall mit
zwei Trupps und nur einem freien Trichter. Ein Trupp bezieht den Trichter,
der andere kniet an Ort und Stelle. Erst als der erste Trupp auf
Einzelbefehl abzieht, übernimmt der zweite den Platz. Eine zusätzliche
Stichprobe ohne Gegner umfasste 1.000 Aufstellungen am Kartenrand und
1.500 an wechselnden Punkten auf beiden Karten. Vom 101. bis zum 160.
Schritt wechselte kein Trupp seinen Standort oder sein Ziel.

**Simulation.** `1916` und `--zuege` prüfen zusätzlich den Abstand auch
diagonal, die Rückkehr eines Sanitäters nach der Behandlung, manuelle
und automatische Hausbesetzung, die Abrechnung von Ersatzplätzen und
Stornos. Je 100 Startwerte pro Fall und Seite prüfen die Trefferregel
hinter einem Baum, von der Seite, im Haus, im Trichter und im intakten
Graben. In 25 weiteren Fällen blieb der Flächenschaden im Nachbartrichter
erhalten. Am eingestürzten Graben entfiel der Schutz.

`--wechsel 12` bestand in 96 Durchläufen mit 16.923 Eingaben und 84.568
Schritten. `--kasernen` prüfte 962 Standorte mit je fünf und zehn Trupps.
`--eingriffe 10` absolvierte 960 Partien mit 13.895 Eingaben. Bei elf
Eingaben war kein Platz an der Kontrollzone frei. Der bisherige Befehl
blieb jeweils bestehen. Auch die sechs Python-Tests für die Messauswertung
bestanden.

**Vergleich mit `d69b8f2`.** Alle 1.140 Partien der Liga, Spiegelspiele
und Autonomievergleiche endeten im Zeitlimit. Bei `--liga 25` gewann
Schwer gegen Normal 99 statt 97 von 100 HQ-Gefechten und 81 statt 78
Partien in der Grabenherrschaft. In `--autonomie 20` gewannen Leicht,
Normal und Schwer gegen Stufe 4 jeweils 0, 62 und 72 von 80 Partien.
Die Referenzwerte waren 0, 56 und 79.

Die Seitenunterschiede bleiben deutlich. Die Tabelle zeigt alliierte
Siege in der Grabenherrschaft bei `--spiegel 50` je 50 Partien vor und
nach der Änderung.

| Karte | Leicht | Normal | Schwer |
| --- | ---: | ---: | ---: |
| Beaumont-Hamel | 7 → 14 | 4 → 4 | 17 → 9 |
| Pozières | 28 → 26 | 38 → 42 | 29 → 23 |

**macOS.** Der Universal-Export bestand die Signaturprüfung und die
automatisierte Bedienprüfung bei 1024 × 640 sowie 2880 × 1800 Pixeln
auf dem M2 Pro mit Metal und Forward+. Beide Durchläufe meldeten sieben
besetzte Trichter in A. Die gedruckte Tastenübersicht passt auf eine
A4-Seite. Die Bildzeiten wurden bei 2880 × 1800 mit 46 Bodeneinheiten
einschließlich zweier voller Züge über je 480 Bilder gemessen.

| Karte | Maximal im Bild | FPS | Median | P95 | P99 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | 10 | 95,6 | 10,28 ms | 11,55 ms | 13,76 ms |
| Pozières | 5 | 100,4 | 9,66 ms | 11,10 ms | 12,37 ms |

Die automatisierten Prüfungen messen weiterhin keine Bedienzeit von
Spielern. Der [Vergleich mit Testpersonen](Spieltest.md#vergleich-mit-und-ohne-zugführung-für-41)
für #41 steht noch aus.

# Offiziere, Züge und Sanitäter · 14. Dezember 2026

**Stand für #35 bis #41.** Die klassische Simulation und die Bedienung
laufen ohne gelerntes Modell. Als Referenz diente der vorangehende
`main`-Stand `30d70d3`. Für den Vergleich wurden die damaligen Projekte
`Core` und `Checks` unverändert mit .NET 10 neu gebaut. Beide Serien
beginnen mit Startwert 1916 und wechseln die Eröffnung nach dem Startwert.
Die Ergebnisse messen die jeweilige gesamte Spielversion.

## Befehle und Versorgung

- `1916` und der separat aufrufbare Test `--zuege` bestanden. Volle Züge
  mit zehn Mitgliedern plus Offizier erreichten A auf beiden Karten, in
  beiden Siegvarianten, für beide Seiten und auf jeder der vier Stufen.
  Diese 32 Wege wurden in der Simulation ohne Gegenseite geprüft.
- Weitere Fälle prüfen Abstand, Patrouille, Rückzug, Einzelauftrag, Pause,
  Freigabe und Neustart. Bei einer sichtbaren Gefahr im Weg wartet der
  getrennte Trupp oder läuft außen herum. Ein vollständig verdeckter
  Kontakt änderte die ersten Schritte nicht. Bei Verlust des Offiziers
  blieben Zugnummer, Mitglieder und letzter Auftrag erhalten. Ein
  vorhandener Ersatz übernahm erst vor Ort. Geprüft wurden auch Storno,
  blockierte Tür, Gebäudeverlust und Auflösung während der Ausbildung.
- Zwei Patienten erhielten trotz dreier Sanitäter jeweils sechs Punkte
  in einer Spielsekunde. Die Versuche prüfen auch einen Patienten,
  der den Suchbereich verlässt, Sichtverlust, beide Kontaktentscheidungen, die ursprüngliche
  Frontlinie, die Zonenwertung und Flächenschaden auf beiden Seiten.
- `--wechsel 12` bestand in 96 Durchläufen mit 16.870 Eingaben und 84.293
  Schritten. `--kasernen` prüfte 962 Standorte mit je fünf und zehn Trupps.
  `--eingriffe 10` absolvierte 960 Partien mit festem Eingabeplan.

## Vergleich der Gegnerprofile

Alle 1.140 Partien aus Liga, Spiegel und Autonomie endeten innerhalb der
15 Minuten des Tests. Die Liga zeigt Siege des zuerst genannten Profils
aus jeweils 100 Partien. Links steht der Referenzwert, rechts der neue Wert.

| `--liga 25` | HQ-Gefecht | Grabenherrschaft |
| --- | ---: | ---: |
| Normal gegen Leicht | 93 → 93 | 100 → 100 |
| Schwer gegen Leicht | 100 → 97 | 100 → 100 |
| Schwer gegen Normal | 100 → 97 | 75 → 78 |

In `--spiegel 50` spielen gleiche Profile gegeneinander. Angegeben sind
alliierte Siege je 50 Partien in der Grabenherrschaft.

| Ort | Leicht | Normal | Schwer |
| --- | ---: | ---: | ---: |
| Beaumont-Hamel | 2 → 7 | 3 → 4 | 15 → 17 |
| Pozières | 24 → 28 | 30 → 38 | 29 → 29 |

Die Startseite beeinflusst den Ausgang weiterhin stark. In einer
Zwischenfassung mit Unterstützung ab Sekunde 40 gewannen die Alliierten
auf Normal in Pozières alle 50 Partien. In der Grabenherrschaft bestellt
der Computergegner die neuen Rollen deshalb frühestens ab Sekunde 90.
Im HQ-Gefecht bleibt es bei 40 Sekunden. Bei `--autonomie 20` gegen die
feste Eröffnung auf Stufe 4 blieben die Siege der Computerprofile in
beiden Versionen bei 0, 56 und 79 von jeweils 80.

## macOS und offene Abnahme

Godot 4.8 .NET, Metal 4.0, Forward+ auf Apple M2 Pro. Die Signatur des
Universal-Exports für arm64 und x86_64 wurde mit
`codesign --verify --deep --strict` geprüft. Die App lief auf Apple Silicon. Im Fenster mit
1024 × 640 prüfte `--abnahme --klein` die Übung, Hilfe, Kasernen,
Zugbildung, Einnahmeauftrag, Auflösung, Neustart und 24 Gefechte.
`--benchmark --ausstattung` prüfte beide Seiten an beiden Orten mit den
drei Dienstgraden und dem Sanitäter bei Zoom 10, 5 und 2.

Bei `--front --vergleich --zuege` starteten insgesamt 46 Bodeneinheiten,
davon zwei volle Züge. Das Fenster maß 2880 × 1800 Pixel. Gemessen wurden
je 480 Bilder mit 32 Simulationsschritten bei ausgeschalteter Bildbegrenzung.

| Karte | Maximal im Bild | FPS | Median | P95 | P99 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | 10 | 96,9 | 10,15 ms | 11,49 ms | 12,37 ms |
| Pozières | 5 | 101,5 | 9,58 ms | 10,69 ms | 11,77 ms |

In einem Durchlauf von `--abnahme --klein` erschien einmal die Meldung
`Handle is not initialized` in `Godot.Bridge.ScriptManagerBridge.SetGodotObjectPtr`.
Alle Eingabeprüfungen liefen bis zum Ende. Zwei unmittelbar wiederholte
Durchläufe desselben Exports mit Bildschirmaufnahmen endeten jeweils mit
`ZUGMENÜ OK` und `ABNAHME OK` ohne Warnung oder Fehler. Die Ursache der
einzelnen Meldung ist offen.

**Offen in [#41](https://github.com/dr-dimitri/redoubt/issues/41).**
Die [paarweisen Spieltests mit Personen](Spieltest.md#vergleich-mit-und-ohne-zugführung-für-41)
stehen aus. Aus den automatischen Befehlsfolgen lässt sich die angestrebte
Einsparung von mindestens 40 Prozent der manuellen Einzelbefehle bei
vergleichbarer Aufgabenerfüllung nicht ableiten.

# Blender-Ausbau · 14. Dezember 2026

Im laufenden Gefecht erreicht das Spiel auf dem Apple M2 Pro
**66,2 FPS in Beaumont-Hamel** und **72,4 FPS in Pozières**.
Bei den Hauptquartieren sind vor allem die vergrößerte Grundfläche und
die [Flaggen des Jahres 1916](Somme-1916.md#flaggen-der-hauptquartiere)
zu sehen. Die Dorfhäuser haben neue Fenster und Dächer. Bei der Infanterie
sind die Helme von vorn und das Gepäck von hinten am besten zu vergleichen.

Die FPS in der Tabelle öffnen das jeweilige Bild. Die
[Galerie mit Schieberegler](Blendervergleich.html) lässt sich lokal im
Browser öffnen. Die [CSV](screenshots/ausbau/werte.csv) enthält alle
172 Einzelmessungen einschließlich der Bildzeiten.

| Motiv | Zoom | Vorher (FPS) | Nachher (FPS) | Differenz (FPS) |
| --- | ---: | ---: | ---: | ---: |
| Gefecht · Beaumont-Hamel | 10 | [66,8](screenshots/ausbau/beaumont-vorher.jpg) | [66,2](screenshots/ausbau/beaumont-nachher.jpg) | −0,6 |
| Gefecht · Pozières | 10 | [72,5](screenshots/ausbau/pozieres-vorher.jpg) | [72,4](screenshots/ausbau/pozieres-nachher.jpg) | −0,1 |
| HQ · Beaumont-Hamel | 2,18 | [103,5](screenshots/ausbau/hauptquartier-vorher.jpg) | [103,4](screenshots/ausbau/hauptquartier-nachher.jpg) | −0,1 |
| HQ · Deutsches Reich | 2,18 | [106,3](screenshots/ausbau/stab-vorher.jpg) | [105,5](screenshots/ausbau/stab-nachher.jpg) | −0,8 |
| HQ · Pozières | 2,18 | [103,6](screenshots/ausbau/australien-vorher.jpg) | [98,1](screenshots/ausbau/australien-nachher.jpg) | −5,5 |
| Dorf | 3,22 | [96,9](screenshots/ausbau/dorf-vorher.jpg) | [96,6](screenshots/ausbau/dorf-nachher.jpg) | −0,3 |
| Wohnhaus | 1,25 | [102,7](screenshots/ausbau/dorfhaus-vorher.jpg) | [100,0](screenshots/ausbau/dorfhaus-nachher.jpg) | −2,7 |
| Flugplatz | 1,04 | [107,9](screenshots/ausbau/flugplatz-vorher.jpg) | [108,8](screenshots/ausbau/flugplatz-nachher.jpg) | +1,0 |
| Doppeldecker · Alliiert | 1,68 | [110,3](screenshots/ausbau/doppeldecker-vorher.jpg) | [92,5](screenshots/ausbau/doppeldecker-nachher.jpg) | −17,8 |
| Doppeldecker · Deutsch | 1,68 | [109,5](screenshots/ausbau/flieger-vorher.jpg) | [90,2](screenshots/ausbau/flieger-nachher.jpg) | −19,4 |
| Leichte Artillerie | 1,06 | [111,3](screenshots/ausbau/leicht-vorher.jpg) | [92,0](screenshots/ausbau/leicht-nachher.jpg) | −19,4 |
| Feldartillerie | 1,1 | [109,9](screenshots/ausbau/feld-vorher.jpg) | [91,7](screenshots/ausbau/feld-nachher.jpg) | −18,2 |
| Schwere Artillerie | 1,22 | [108,9](screenshots/ausbau/schwer-vorher.jpg) | [90,0](screenshots/ausbau/schwer-nachher.jpg) | −18,9 |
| MG-Nest | 1,09 | [110,6](screenshots/ausbau/nest-vorher.jpg) | [91,1](screenshots/ausbau/nest-nachher.jpg) | −19,6 |
| Unterstand | 1,37 | [121,1](screenshots/ausbau/unterstand-vorher.jpg) | [98,2](screenshots/ausbau/unterstand-nachher.jpg) | −22,9 |
| Infanterie · Khaki | 0,75 | [107,2](screenshots/ausbau/infanterie-vorher.jpg) | [88,4](screenshots/ausbau/infanterie-nachher.jpg) | −18,9 |
| Infanterie · Feldgrau | 0,75 | [110,4](screenshots/ausbau/feldgrau-vorher.jpg) | [91,5](screenshots/ausbau/feldgrau-nachher.jpg) | −18,9 |
| Gepäck | 0,76 | [110,7](screenshots/ausbau/gepaeck-vorher.jpg) | [94,4](screenshots/ausbau/gepaeck-nachher.jpg) | −16,3 |

## Vergleichsbedingungen

Der [Vergleichsstand](https://github.com/dr-dimitri/redoubt/commit/ba6f769709038177dbc00cd3daa2b65edb758b32768ad589219c770bc0eb9274)
enthält die Grafik des ersten Prototyps und die erweiterte Messroutine.
Beide macOS-Exporte verwenden Godot 4.8 .NET, Forward+, Metal 4.0, FXAA
und volle 3D-Auflösung. Die [Testaufrufe](Erweiterungen.md#modelle-und-texturen-aus-blender-erneuern)
schalten die Bildbegrenzung aus. Ein reguläres Gefecht im Vordergrund ist
auf 60 FPS begrenzt. Angegeben ist der Median der gemessenen Durchsätze.
Die Differenz entsteht vor dem Runden.

* **Gefecht im Vollbild mit 3456 × 2168 Pixeln.** Drei Läufe je Karte und
  Fassung mit je 46 Bodentrupps zu Beginn, 480 Bildern und 32 Schritten
  in acht Spielsekunden. Gemessen wird ab dem ersten umkämpften Graben.
  In Beaumont-Hamel beginnt die Messung an A in Schritt 911 bzw. 905
  mit bis zu 13 bzw. 15 gleichzeitig sichtbaren Trupps. In Pozières an C
  in Schritt 902 bzw. 893 sind es jeweils bis zu 12. Das höchste P99 der
  neuen Fassung liegt bei 15,95 bzw. 14,93 ms. Durch die kürzeren
  Karten ändern sich Gefechtsverlauf, Geländeausschnitt und Auslastung.
  Die Differenzen beschreiben den gesamten Umbau.
* **Nahaufnahmen mit 2880 × 1800 Pixeln.** Je Fassung und Motiv gab es
  fünf Läufe mit jeweils 60 Bildern Vorlauf und 240 gemessenen Bildern.
  Für die Modelle sind Kamerawinkel, Zoom und Pose vorgegeben.
  Bewegungen laufen mit festem Zeitschritt, die Messung verwendet die
  tatsächlich verstrichene Zeit. Die kontrollierten Aufbauten stehen in
  Beaumont-Hamel, nur die australische Flagge wird in Pozières gezeigt.
  Der geänderte Kartenmaßstab verschiebt Geländedetails im Hintergrund.
* **Streuung.** Die Aufnahmen stammen aus dem ersten vollständigen Lauf
  für jedes Motiv. Die zusätzlichen zwei Nahmessungen je Fassung liefen
  mit wechselnder Reihenfolge. Bei wiederholten Starts schwankt die Bildrate auch
  bei gleicher Kamera. Die einzelnen Werte in der CSV erlauben einen
  Vergleich der Streuung. Bei der Infanterie in Khaki reicht die neue
  Fassung von 82,5 bis 108,9 FPS. Im Median sinkt der Durchsatz hier um
  rund 18 Prozent. Bei Flugzeugen und Artillerie ist der Rückgang in
  der Nahansicht ähnlich. Die Messung trennt die Kosten einzelner
  Modelle und die wechselnde Last auf dem Mac nicht voneinander.
  Der erste Vollbildstart für Pozières im neuen
  Stand erreichte die Zeitgrenze, bevor eine vollständige Messung vorlag.
  Der Ersatzlauf bestätigte die Zielauflösung.

## Prüfung des Ausbaus

Godot prüft 141 Blender-Meshes auf gültige Geometrie,
Farbwerte und Materialkanäle sowie die drei Detailstufen. Für beide HQs
und alle Dorfgebäude gibt es je ein intaktes Modell, drei Stufen mit
Schäden und eine Ruine.
Der Exporttest wählt das HQ auf allen vier Feldern aus und prüft Baugrenzen
und Trümmer. Die Regeltests decken die gemeinsame Lebensleiste,
Bauplätze, den HQ-Schutz und die unterschiedlichen Flaggen in beiden
Spielarten ab. Der Wechseltest deckte in Pozières einen verlorenen
Patrouillenauftrag beim Hauseinsturz auf. Der [Regressionstest](../Checks/Garrison.cs)
prüft den Befehl und die Fortsetzung der Patrouille nach dem Einsturz.

Der geprüfte macOS-Export spielte bei 1024 × 640, 2880 × 1800 und
3456 × 2168 Pixeln je 24 Partien zu Ende. Die 72 automatisierten
Partien decken beide Karten, Spielarten und Seiten sowie alle drei
Schwierigkeitsgrade ab. Auch der Flugtest, die Hausbesetzung, die
Zoomfahrten beider Karten und alle 96 Durchläufe des Wechseltests
bestanden. Die Prüfung der Kasernenausgänge umfasste 962 Standorte
mit jeweils fünf und zehn Trupps.

# Blender-Prototyp · 14. Dezember 2026

Die Bildrate im Vollbild erreichte mit dem Prototyp **66,8 FPS
in Beaumont-Hamel** und **72,4 FPS in Pozières**. In der näheren
Spielansicht bei Zoom 5 sank der Durchsatz um 4,6 Prozent.
Am sichtbarsten sind die Fenster und das Blechdach der Kaserne sowie
die Bohlen und Sandsäcke im Graben. Bei den Figuren fallen vor allem die
zusätzlichen Taschen auf. Das HQ hat sein bisheriges Modell behalten.

Die verlinkten FPS öffnen das zugehörige Bild. Für den direkten Vergleich
mit Schieberegler die [Galerie](Blendervergleich.html?reihe=prototyp) lokal im Browser öffnen.
Die [CSV](screenshots/blender/werte.csv) enthält alle 72 Einzelmessungen.

| Szene | Zoom | Vorher (FPS) | Nachher (FPS) | Differenz (FPS) |
| --- | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | 10 | [67,8](screenshots/blender/beaumont-vorher.jpg) | [66,8](screenshots/blender/beaumont-nachher.jpg) | -1,1 |
| Pozières | 10 | [73,6](screenshots/blender/pozieres-vorher.jpg) | [72,4](screenshots/blender/pozieres-nachher.jpg) | -1,2 |
| Kaserne | 1,08 | [110,2](screenshots/blender/kaserne-vorher.jpg) | [118,5](screenshots/blender/kaserne-nachher.jpg) | +8,4 |
| Schützengraben | 2,45 | [109,6](screenshots/blender/graben-vorher.jpg) | [110,5](screenshots/blender/graben-nachher.jpg) | +0,8 |
| Infanterie | 0,74 | [109,8](screenshots/blender/infanterie-vorher.jpg) | [108,6](screenshots/blender/infanterie-nachher.jpg) | -1,2 |
| Gepäck | 0,73 | [118,1](screenshots/blender/gepaeck-vorher.jpg) | [116,7](screenshots/blender/gepaeck-nachher.jpg) | -1,4 |
| Boden | 2,55 | [111,0](screenshots/blender/boden-vorher.jpg) | [109,6](screenshots/blender/boden-nachher.jpg) | -1,3 |
| Spielansicht | 5 | [102,6](screenshots/blender/spielansicht-vorher.jpg) | [97,9](screenshots/blender/spielansicht-nachher.jpg) | -4,7 |

## Messung auf dem M2 Pro

Beide Fassungen liefen als macOS-Release in Godot 4.8 .NET mit Metal 4.0,
Forward+, FXAA und voller 3D-Auflösung. Der [Vergleichsstand](https://github.com/dr-dimitri/redoubt/commit/b616968eb18be53c6d557fd523a46a40135977b5590ffd9cb6e8f6b475196818)
ergänzt die Messung am bisherigen Renderer. Die
[Startbefehle](Erweiterungen.md#modelle-und-texturen-aus-blender-erneuern)
schalten die Bildbegrenzung für den Test aus. Ein reguläres laufendes
Gefecht im Vordergrund ist auf 60 FPS begrenzt.

* **Vollbild mit 3456 × 2168 Pixeln.** Die ersten beiden Zeilen zeigen
  den ersten umkämpften Graben in der Grabenherrschaft. In beiden
  Fassungen starteten 46 Bodentrupps. In Beaumont-Hamel waren bis zu 13
  gleichzeitig im Bild, in Pozières bis zu 12. Je Lauf wurden über
  acht Spielsekunden 480 Bilder mit 32 Simulationsschritten gemessen.
  Das höchste P99 der drei Läufe mit der neuen Grafik lag bei
  16,02 bzw. 14,78 ms.
* **Fenster mit 2880 × 1800 Pixeln.** Die übrigen sechs Zeilen zeigen
  feste Kameras in Beaumont-Hamel mit drei Infanterietrupps, einer
  Kaserne und ausgeblendeter Bedienleiste. Die Figuren sind animiert.
  Die Schlachtsimulation steht. Jede Ansicht hat 60 Bilder Vorlauf
  und 240 gemessene Bilder.
* **Auswertung.** Die reale Zeit zwischen fertigen Bildern bestimmt
  den Durchsatz. Die Tabelle zeigt je Motiv den Median der jeweils gemessenen
  Durchsätze. Die Differenzen sind vor dem Runden berechnet.
  Die beiden Fassungen liefen abwechselnd zuerst. Die Gefechte wurden
  dreimal pro Fassung gemessen, die kleineren Ansichten fünfmal.
  Die verkleinerten Aufnahmen stammen aus dem ersten Durchgang.
  Speichern und Verkleinern der Bilder fließen nicht in die Messung ein.
  Andere Kamerapositionen und Last auf dem Mac können die Werte ändern.

Im dritten Durchlauf fielen mehrere Werte der neuen Fassung ab. Die
Spielansicht bei Zoom 5 erreichte einmal nur 80,9 FPS. Deshalb liefen
für alle sechs festen Ansichten zwei zusätzliche Vergleiche je Fassung.
Die Spielansicht erreichte dabei 97,8 und 98,3 FPS. Die Ursache des
Einbruchs ist offen. Der Median berücksichtigt alle fünf Durchläufe.

Die Prüfung im Export umfasst alle 24 Modellvarianten und die drei
Materialbilder mit ihren verkleinerten Auflösungen. Die intakte Kaserne
hat je nach Zoom 2.788, 5.800 oder 11.940 Dreiecke. Alle Schadensstufen
bleiben innerhalb eines Feldes. Beim Bildreview war das Seitenzeichen
der Kaserne durch das Vordach verdeckt. Es sitzt jetzt an der Vorderkante.
Die Kontrollbilder zeigen beide Seiten und alle fünf Schadensstufen.

Die automatische Abnahme bei 1024 × 640, 2880 × 1800 und 3456 × 2168
lieferte identische Protokolle wie vor dem Grafikumbau. Beide Karten
bestanden die Zoomfahrten bei 10 und 25. Auch die Standardprüfung,
`--kasernen`, `--wechsel 12` und `--eingriffe 10` blieben unverändert.

## Aufnahmen aus dem Spiel

| Vorher | Mit Blender-Modellen und Texturen |
| --- | --- |
| ![Kaserne vorher](screenshots/blender/kaserne-vorher.jpg) | ![Kaserne nachher](screenshots/blender/kaserne-nachher.jpg) |
| Kaserne · 110,2 FPS | Kaserne · 118,5 FPS |
| ![Schützengraben vorher](screenshots/blender/graben-vorher.jpg) | ![Schützengraben nachher](screenshots/blender/graben-nachher.jpg) |
| Schützengraben · 109,6 FPS | Schützengraben · 110,5 FPS |
| ![Infanterie vorher](screenshots/blender/infanterie-vorher.jpg) | ![Infanterie nachher](screenshots/blender/infanterie-nachher.jpg) |
| Infanterie · 109,8 FPS | Infanterie · 108,6 FPS |
| ![Gepäck vorher](screenshots/blender/gepaeck-vorher.jpg) | ![Gepäck nachher](screenshots/blender/gepaeck-nachher.jpg) |
| Gepäck · 118,1 FPS | Gepäck · 116,7 FPS |
| ![Boden vorher](screenshots/blender/boden-vorher.jpg) | ![Boden nachher](screenshots/blender/boden-nachher.jpg) |
| Boden · 111,0 FPS | Boden · 109,6 FPS |
| ![Spielansicht vorher](screenshots/blender/spielansicht-vorher.jpg) | ![Spielansicht nachher](screenshots/blender/spielansicht-nachher.jpg) |
| Spielansicht · 102,6 FPS | Spielansicht · 97,9 FPS |
| ![Beaumont-Hamel vorher](screenshots/blender/beaumont-vorher.jpg) | ![Beaumont-Hamel nachher](screenshots/blender/beaumont-nachher.jpg) |
| Beaumont-Hamel · 67,8 FPS | Beaumont-Hamel · 66,8 FPS |
| ![Pozières vorher](screenshots/blender/pozieres-vorher.jpg) | ![Pozières nachher](screenshots/blender/pozieres-nachher.jpg) |
| Pozières · 73,6 FPS | Pozières · 72,4 FPS |

# Ausrücken aus der Kaserne · 14. Dezember 2026

Auf dem M2 Pro bestand der signierte macOS-Export die automatische
Abnahme bei 1024 × 640, 2880 × 1800 und im Vollbild bei 3456 × 2168.
Die Übung in Beaumont-Hamel prüft die Kaserne am eroberten Punkt A.
Fünf Infanterietrupps verteidigen den Ort. Nach der Umstellung während
der nächsten Ausbildung geht nur der neue Scharfschütze in den Graben.
Die Tests am HQ prüfen auf beiden Karten und Seiten die Wahl per Klick
und G sowie die erneute Auswahl. Die 24 Partien je Größe endeten jeweils
mit denselben Ergebnissen.

Der [Test mit `--kasernen`](Erweiterungen.md#prüfen-auf-macos) bestand
für 962 Kombinationen aus Karte, Modus, Seite und Standort mit je fünf
und zehn Infanterietrupps. In diesen 1.924 Bestellungen ohne Gegner
ging kein Trupp in den Graben oder hinter die eigene Linie. Alle
Ausgänge waren am Ende frei. Beim Review fielen Umwege über Leitern
und blockierte Durchgänge auf. Die Wegsuche bleibt jetzt im Umkreis
der Kaserne. An Engstellen belegen die Trupps äußere Plätze zuerst.

Die Standardprüfung, `--wechsel 12` mit 16.779 Eingaben in 83.834
Schritten und `--eingriffe 10` bestanden. In den 1.140 Vergleichspartien
aus `--liga 25`, `--spiegel 50` und `--autonomie 20` änderte sich gegenüber
dem Stand nach #14 einmal der Sieger. In Beaumont-Hamel gewann Gold das
HQ-Gefecht mit Startwert 1918 auf Schwer gegen Leicht. Damit sind es
93 von 100 Siegen in dieser Paarung. Mit der bisherigen Grabenwahl
für alle Kasernen waren die Protokolle aller drei Serien wieder identisch.

# Große Gefechte im Vollbild · 14. Dezember 2026

Auf dem M2 Pro sank die Bildzeit bei **3456 × 2168** in Beaumont-Hamel
von **22,94 auf 15,05 ms** und in Pozières von **20,99 auf 13,85 ms**
(Median der drei Mediane). Das P99 lag nach der Änderung in allen sechs
Vollbildläufen unter dem Budget von 16,67 ms für 60 Bilder pro Sekunde.
Das höchste P99 erreichte Beaumont-Hamel im zweiten Lauf mit 16,11 ms.
Das sind Stichproben auf einem Gerät bei fester Kamera. Einzelne längere
Bilder, andere Ansichten und Last durch weitere Programme bleiben möglich.

Die vier Startbefehle aus dem Issue liefen zusätzlich einmal mit
normaler Spieluhr. Im Vollbild ergaben sich **15,10 / 15,90 / 16,11 ms**
in Beaumont-Hamel und **13,77 / 14,43 / 15,38 ms** in Pozières
(Median / P95 / P99). Im Fenster mit 2880 × 1800 waren es
10,89 / 11,44 / 11,92 und 9,95 / 10,32 / 10,54 ms. Wegen des
unterschiedlichen Durchsatzes fallen bei 480 Bildern im Vollbild 29 bzw. 27
und im Fenster 20 bzw. 19 Simulationsschritte an.

## Messaufbau für [#14](https://github.com/dr-dimitri/redoubt/issues/14)

Mac mit Apple M2 Pro, Godot 4.8 .NET, Metal 4.0, Forward+, macOS-Release.
Der [Vergleichsstand](https://github.com/dr-dimitri/redoubt/commit/7421f2a090c12775a472ede30bb3dbe9fa281ebf8ad471e50e8a761028db095d)
enthält das Relief aus #13, die Startkontrolle und die Messinstrumente.
Die [Testbefehle](Erweiterungen.md#bildzeiten-vergleichen) starten die
App für jede Probe neu. Die Bildrate ist für den Durchsatztest unbegrenzt.

Die Kamera bleibt bei Zoom 10 auf dem ersten umkämpften Abschnitt.
Startwert 1916, Grabenherrschaft, Spielerseite Blau mit Autonomiestufe 4,
Gegner Schwer. Beide Seiten stellen zusammen 46 Bodentrupps auf. Nach
55 Bildern Vorlauf folgen in Beaumont-Hamel die Schritte 911 bis 943
über Graben A, in Pozières 902 bis 934 über Graben C. Höchstens 13 bzw.
12 Trupps sind gleichzeitig im Bild. `--vergleich` spielt in 480 Bildern
immer acht Spielsekunden ab. Damit decken langsamere und schnellere
Durchläufe die gleiche Phase des Gefechts ab. Die Bildzeiten stammen
aus den Abständen zwischen den `FramePostDraw`-Signalen.

**Median / P95 / P99 pro Lauf in ms**. Die Perzentile beziehen sich
auf die Positionen 456 und 476 der 480 sortierten Bildzeiten. Der
Median ist das Mittel der beiden mittleren Werte.

| Karte und Ausgabe | Stand | Lauf 1 | Lauf 2 | Lauf 3 |
| --- | --- | --- | --- | --- |
| Beaumont-Hamel · 2880 × 1800 | vorher | 17,09 / 18,02 / 18,38 | 17,14 / 17,88 / 18,23 | 17,15 / 17,92 / 18,17 |
| Beaumont-Hamel · 2880 × 1800 | nachher | 11,05 / 11,67 / 11,92 | 11,02 / 11,57 / 11,72 | 11,04 / 11,57 / 11,76 |
| Pozières · 2880 × 1800 | vorher | 15,59 / 16,43 / 17,06 | 15,62 / 16,34 / 16,65 | 15,73 / 16,36 / 16,93 |
| Pozières · 2880 × 1800 | nachher | 10,22 / 10,98 / 11,47 | 10,08 / 10,53 / 10,84 | 10,11 / 10,57 / 10,84 |
| Beaumont-Hamel · 3456 × 2168 | vorher | 22,97 / 24,12 / 24,53 | 22,93 / 24,11 / 24,52 | 22,94 / 24,25 / 24,82 |
| Beaumont-Hamel · 3456 × 2168 | nachher | 15,05 / 15,78 / 16,06 | 15,08 / 15,76 / 16,11 | 15,05 / 15,84 / 16,09 |
| Pozières · 3456 × 2168 | vorher | 20,98 / 22,05 / 22,24 | 21,00 / 22,07 / 22,25 | 20,99 / 22,05 / 22,25 |
| Pozières · 3456 × 2168 | nachher | 13,83 / 14,56 / 14,71 | 13,92 / 14,64 / 14,88 | 13,85 / 14,59 / 14,88 |

### CPU, GPU und Simulation

Für jede Spalte steht der mittlere der drei Laufwerte in ms pro Bild,
**vorher → nachher**. Die Prozesszeit zählt alle CPU-Threads der App.
Die Rendererzeit auf der CPU und die GPU-Zeit sind die von Godot
gemeldeten Mittelwerte für den Spiel-Viewport. Die Zeiten überlappen
sich. Die letzte Spalte betrachtet nur die 32 Bilder je Lauf, in denen
die Simulation fortschaltet.

| Karte und Ausgabe | CPU Prozess | CPU Renderer | GPU | P95 mit Schritt |
| --- | --- | --- | --- | --- |
| Beaumont-Hamel · 2880 × 1800 | 5,52 → 5,57 | 0,43 → 0,40 | 16,81 → 10,82 | 17,78 → 11,57 |
| Pozières · 2880 × 1800 | 5,40 → 5,42 | 0,43 → 0,39 | 15,40 → 9,89 | 16,21 → 10,53 |
| Beaumont-Hamel · 3456 × 2168 | 6,80 → 5,15 | 0,43 → 0,38 | 22,47 → 14,71 | 23,79 → 15,61 |
| Pozières · 3456 × 2168 | 6,40 → 4,81 | 0,42 → 0,35 | 20,70 → 13,56 | 21,94 → 14,60 |

### Anteil der Effekte

Für beide Stände je ein zusätzlicher Lauf pro Variante bei 3456 × 2168.
Die Skripte und Schalter gehören jeweils zum getesteten Stand.
Die Variante ohne Kantenglättung heißt im alten Stand `--ohne=msaa`
und im neuen `--ohne=aa`.
Die erste Zeile zeigt die vollständige Szene. Jede weitere Zeile
verändert gegenüber diesem Aufbau genau einen Teil der Darstellung.
Pro Spalte stehen **Bildzeit im Median / CPU im Mittel / GPU im Mittel**
in ms. Die Differenzen hängen von Verdeckung und gemeinsamen Renderpässen
ab und lassen sich nicht summieren.

| Darstellung | Beaumont-Hamel alt | Beaumont-Hamel neu | Pozières alt | Pozières neu |
| --- | --- | --- | --- | --- |
| Alle Effekte aktiv | 22,94 / 6,59 / 22,50 | 15,07 / 5,18 / 14,73 | 20,98 / 6,27 / 20,68 | 13,86 / 4,78 / 13,56 |
| Ohne Vegetation | 21,05 / 6,20 / 20,52 | 13,86 / 4,84 / 13,51 | 19,94 / 6,01 / 19,63 | 13,18 / 4,81 / 12,88 |
| Einfaches Bodenmaterial | 15,38 / 5,22 / 14,92 | 11,61 / 4,95 / 11,29 | 13,51 / 4,77 / 13,14 | 10,59 / 4,73 / 10,32 |
| Ohne Sonnenschatten | 20,51 / 6,11 / 20,08 | 13,26 / 5,02 / 12,88 | 18,78 / 5,69 / 18,47 | 12,24 / 4,73 / 11,93 |
| Ohne Umgebungsverdeckung | 17,69 / 5,44 / 17,25 | 12,28 / 4,81 / 11,91 | 15,91 / 5,02 / 15,59 | 11,12 / 4,71 / 10,79 |
| Ohne Kantenglättung | 18,87 / 5,69 / 18,36 | 14,04 / 4,98 / 13,68 | 17,07 / 5,38 / 16,77 | 13,00 / 4,81 / 12,66 |

Im alten Stand spart das einfache Bodenmaterial bei gleichem Höhenfeld rund 7,5 ms
GPU-Zeit. Die Umgebungsverdeckung kostet hier etwa 5 ms, die zweifache
Kantenglättung etwa 4 ms. Die Unterschiede bei den Sonnenschatten liegen
bei etwa 2,2 bis 2,4 ms und bei der Vegetation bei 1 bis 2 ms.

Mit dem neuen Stand beträgt der Unterschied beim Bodenmaterial noch
3,2 bis 3,4 ms GPU-Zeit, bei der Umgebungsverdeckung rund 2,8 ms und
bei der Kantenglättung rund 1 ms.

Die hohe GPU-Zeit gab den Ausschlag, zuerst das Bodenmaterial und
die bildschirmfüllenden Effekte zu überarbeiten. Die [Dokumentation zum Gelände](Gelaende.md)
beschreibt die verwendeten Detailstufen. Das Höhenfeld, die Texturauflösung
und die Sonnenschatten bleiben erhalten. Breite Muster entstehen an den
Geländepunkten, feinere Muster aus einem gemeinsamen Rauschfeld. Unter
den blickdichten Leisten entfallen teure Materialabfragen. Gräser und
Rauch wechseln ihre Detailstufen mit fließenden Übergängen. Ab vier
Millionen Bildpunkten nutzt die App FXAA und eine niedrigere Stufe
der Umgebungsverdeckung.
Bei allen geprüften Größen blieb der 3D-Auflösungsfaktor bei 1.

## Vollbild und Bedienung

Bei einem wiederholten Start blieb das Fenster trotz Vollbildmeldung
zwölf Sekunden bei 1280 × 800. Eine Anforderung des Fenstermodus
brachte es in einem zweiten Versuch direkt auf 3456 × 2168. Bleibt
es dagegen im Fenster, schaltet der Test mit F11 zurück. In beiden
Fällen muss die Größe eine Sekunde stabil bleiben. Warum macOS den ersten Wechsel
gelegentlich verzögert, bleibt offen. Der Bildschirm meldet 3456 × 2234,
die sichere Fläche 3456 × 2170. Die tatsächlich ausgelesenen Bilder
messen 3456 × 2168 im Vollbild und 2880 × 1800 im Fenster.

Von je 24 Starts für Vergleich und Effekte brauchten im alten Stand vier
und im neuen Stand 14 den zweiten Anlauf. Die Verzögerung trat
vor Beginn der Zeitmessung auf. Jede Messung bestätigte die
vorgesehene Ausgabegröße. Ein separater Fotolauf in Pozières erreichte
die interne Grenze von 60 Sekunden. Seine gepufferte Messzeile wurde
verworfen und die Aufnahme wiederholt. Die App meldet den Erfolg jetzt
erst nach der letzten Aufnahme und Bildprüfung. Auch der Auswerter lehnt
die Ausgabe eines abgebrochenen Laufs ab.

Mit `--zeitlimit 1` beendete das Skript einen echten Testprozess nach einer
Sekunde mit einer Fehlermeldung. Sechs [Regressionstests](../Checks/test_front.py)
prüfen u. a. ausbleibende Messungen, eine Zeitüberschreitung mit gepufferter
Ausgabe sowie 1280 × 800 und 3456 × 1922. Die zweite falsche Größe war in
dieser Serie nur als synthetischer Testfall nötig.

- Der macOS-Release bestand `codesign --verify --deep --strict`.
  Die Bedienprüfung lief bei 1024 × 640, 2880 × 1800 und 3456 × 2168
  durch. Jeweils 24 Partien ergaben identische Ausgänge. Geprüft wurden
  unter anderem Übung, Gruppen, Marsch, Stellungen, Autonomie mit
  F2, 0 und J, Kameradrehung sowie die Auswahl auf der Karte.
  Mit eingeklappter Liste blieb der linke Bildstreifen auf beiden
  Karten vollständig sichtbar.
- F11 wechselte im Menü und in der Pause zwischen 1024 × 640 und
  Vollbild. Die Pause hielt die Spieluhr an, nach dem Fortsetzen ergab
  eine Spielsekunde wieder vier Schritte. Die App ließ sich im Vollbild
  sowohl aus dem Menü als auch aus der Pause beenden.
- In der Übung mit ruhender Kamera bei 2880 × 1800 lag die Bildrate in
  beiden Übersichten bei 29,9 Bildern/s, bei Zoom 10 über den HQs bei
  30,2 bzw. 30,0 und in der Pause jeweils bei 12,2. Hier war die
  Bildratenbegrenzung des normalen Spiels aktiv.
- Die Protokolle von `1916`, `--wechsel 12`, `--eingriffe 10`, `--liga 25`,
  `--autonomie 20` und `--spiegel 50` stimmen bytegenau mit den früheren
  Ausgaben aus #13 bzw. #12 überein. Das schließt die Prüfungen von
  Befehlsvorrang, Sichtregeln und 16.787 Eingaben im Wechseltest ein.

## Bildvergleich bei 3456 × 2168

Die Links zeigen verkleinerte Aufnahmen der Grabenherrschaft. In der
Übersicht beträgt die vertikale Bildspanne 64,1 bzw. 63,4 Felder.
Die letzte Spalte zeigt das größere Gefecht bei Zoom 10 mit den Bedienleisten.

| Karte | Zoom 2 | Zoom 5 | Zoom 10 | Übersicht | Gefecht |
| --- | --- | --- | --- | --- | --- |
| Beaumont-Hamel | [alt](screenshots/vollbild/beaumont-vorher-2.jpg) → [neu](screenshots/vollbild/beaumont-nachher-2.jpg) | [alt](screenshots/vollbild/beaumont-vorher-5.jpg) → [neu](screenshots/vollbild/beaumont-nachher-5.jpg) | [alt](screenshots/vollbild/beaumont-vorher-10.jpg) → [neu](screenshots/vollbild/beaumont-nachher-10.jpg) | [alt](screenshots/vollbild/beaumont-vorher-karte.jpg) → [neu](screenshots/vollbild/beaumont-nachher-karte.jpg) | [alt](screenshots/vollbild/beaumont-vorher-front.jpg) → [neu](screenshots/vollbild/beaumont-nachher-front.jpg) |
| Pozières | [alt](screenshots/vollbild/pozieres-vorher-2.jpg) → [neu](screenshots/vollbild/pozieres-nachher-2.jpg) | [alt](screenshots/vollbild/pozieres-vorher-5.jpg) → [neu](screenshots/vollbild/pozieres-nachher-5.jpg) | [alt](screenshots/vollbild/pozieres-vorher-10.jpg) → [neu](screenshots/vollbild/pozieres-nachher-10.jpg) | [alt](screenshots/vollbild/pozieres-vorher-karte.jpg) → [neu](screenshots/vollbild/pozieres-nachher-karte.jpg) | [alt](screenshots/vollbild/pozieres-vorher-front.jpg) → [neu](screenshots/vollbild/pozieres-nachher-front.jpg) |

Bei Zoom 2 und 5 bleiben Oberflächen und einzelne Grashalme erkennbar.
Bei Zoom 10 ist das Gras dünner. Die weichen Schatten an Bodenkontakten
sind dezenter. FXAA glättet auf den großen Flächen auch einzelne feine
Kanten der Modelle. Auswahlringe, Markierungen, Grabenränder und die
Kartenkontur bleiben lesbar. Die Schrift wird separat gezeichnet.

Beim Drehen, Verschieben und Zoomen über die beiden Grasgrenzen
zeichnete `--zoomfahrt` je 17 Bilder auf. Der quadratische Mittelwert
der Pixeldifferenzen des Bildpaars am Übergang lag nahe beim Median
aller 16 benachbarten Paare. Die Differenzen beziehen sich auf die
auf 960 Pixel Breite verkleinerten Bilder und enthalten auch die
Kamerabewegung. In den drei Aufnahmen je Wechsel war kein abrupter
Wechsel der Grasfläche erkennbar.

| Übergang | Beaumont-Hamel am Wechsel / Median | Pozières am Wechsel / Median |
| --- | --- | --- |
| Zoom 10 | 12,40 / 12,41 | 13,53 / 13,29 |
| Zoom 25 | 7,98 / 7,98 | 8,88 / 8,87 |

Bei 2880 × 1800 deckte die kürzere Stichprobe zusätzlich das HQ-Gefecht
ab. Über beide Orte und Spielweisen lag das P95 im Marsch bei Zoom 10
vorher zwischen 14,95 und 15,85 ms und nachher zwischen 10,42 und
10,85 ms (jeweils 180 Bilder).

# Höhenprofile · 14. Dezember 2026

[Belege, Messwerte, Rechte und Grenzen der Rekonstruktion](Hoehenprofile.md)
für [#13](https://github.com/dr-dimitri/redoubt/issues/13).

## Grafikvergleich

Release der macOS-App auf dem M2 Pro, Godot 4.8 .NET, Metal 4.0,
Forward+, 2880 × 1800. `--benchmark --macbook --kompakt --aufnahme=…`
jeweils mit und ohne `--pozieres` und `--graeben`. Ein Durchlauf pro
Variante vor und nach der Umstellung, pro Ansicht 20 Bilder Vorlauf,
dann 60 Bilder im Stand bzw. 180 im Marsch. Jede Zelle enthält
**Median / P95 in ms** vor → nach der Änderung. Die Übersicht entspricht
Zoom 63,9 bzw. 63,2. Der Marsch läuft bei Zoom 10.

| Karte und Modus | Übersicht | 10 | 5 | 2 | Marsch |
| --- | --- | --- | --- | --- | --- |
| Beaumont-Hamel · HQ | 16,24 / 16,33 → 16,52 / 16,69 | 14,52 / 14,65 → 14,65 / 15,27 | 12,96 / 13,00 → 13,16 / 13,29 | 12,28 / 12,76 → 12,31 / 12,79 | 14,87 / 14,98 → 14,79 / 15,28 |
| Beaumont-Hamel · Gräben | 16,39 / 16,46 → 16,71 / 16,83 | 14,59 / 14,64 → 14,93 / 15,26 | 13,03 / 13,06 → 13,29 / 13,37 | 12,20 / 12,79 → 12,44 / 12,75 | 14,94 / 15,05 → 14,86 / 14,95 |
| Pozières · HQ | 16,94 / 17,07 → 17,07 / 17,15 | 14,78 / 14,82 → 14,98 / 15,03 | 13,87 / 13,95 → 13,84 / 13,91 | 11,77 / 11,81 → 11,90 / 11,93 | 15,02 / 15,23 → 15,32 / 15,78 |
| Pozières · Gräben | 17,11 / 17,19 → 17,29 / 17,51 | 14,83 / 14,90 → 15,05 / 15,09 | 13,93 / 13,96 → 13,91 / 14,16 | 11,76 / 11,79 → 11,90 / 11,93 | 15,05 / 15,28 → 15,37 / 15,85 |

Die kurzen Stichproben zeigen bei Zoom 10 und im Marsch weiterhin
Bildzeiten unter 16,67 ms im 95. Perzentil. In der Übersicht wird dieser
Wert teils überschritten. Der separate Fronttest prüft größere Gefechte.

Die Vergleichsbilder zeigen den Grabenmodus aus demselben Blickwinkel
in der Reihenfolge **vorher → nachher**. Die Links führen zu verkleinerten
Spielaufnahmen. Die zusätzlichen Ansichten bei Zoom 10 zeigen die
[Y-Schlucht](screenshots/relief/beaumont-profil.jpg) und die
[Dorfstraße](screenshots/relief/pozieres-profil.jpg) ohne Bedienleiste.

| Ort | Nahansicht | Zoom 5 | Spielhöhe | Übersicht |
| --- | --- | --- | --- | --- |
| Beaumont-Hamel | [alt](screenshots/relief/beaumont-vorher-2.jpg) → [neu](screenshots/relief/beaumont-nachher-2.jpg) | [alt](screenshots/relief/beaumont-vorher-5.jpg) → [neu](screenshots/relief/beaumont-nachher-5.jpg) | [alt](screenshots/relief/beaumont-vorher-10.jpg) → [neu](screenshots/relief/beaumont-nachher-10.jpg) | [alt](screenshots/relief/beaumont-vorher-karte.jpg) → [neu](screenshots/relief/beaumont-nachher-karte.jpg) |
| Pozières | [alt](screenshots/relief/pozieres-vorher-2.jpg) → [neu](screenshots/relief/pozieres-nachher-2.jpg) | [alt](screenshots/relief/pozieres-vorher-5.jpg) → [neu](screenshots/relief/pozieres-nachher-5.jpg) | [alt](screenshots/relief/pozieres-vorher-10.jpg) → [neu](screenshots/relief/pozieres-nachher-10.jpg) | [alt](screenshots/relief/pozieres-vorher-karte.jpg) → [neu](screenshots/relief/pozieres-nachher-karte.jpg) |

- In Beaumont-Hamel fällt der Boden hinter der helleren Kuppe zur
  verzweigten Senke ab. Die Nahansicht zeigt die Standfläche im Gras.
  In der ersten Fassung entstanden an schrägen Ufern einzelne Spitzen.
  Das gemeinsame Böschungsprofil beseitigt sie auch zwischen den Feldmitten.
- In Pozières folgen die Fahrspuren dem wechselnden Anstieg. Am Übergang
  von der Fassade zur Straße ist kein Spalt unter dem Sockel zu sehen.
  Die Übersicht zeigt die Wölbung der Karte auch an der Sichtgrenze.
- In beiden Varianten bleiben die Grabenränder bei Zoom 5 durchgängig.
  In der gedrehten Übersicht schnitt der untere Bildrand anfangs Teile
  der Karte ab. Die Kamera berücksichtigt jetzt die Höhenspanne.

## Zuordnung und Bedienung

- `Checks -- 1916` prüft die Interpolation in 80 Rasterrechtecken und
  die Wege zu allen drei Abschnitten von beiden Startseiten und zurück.
  Alle 18 Zugänge an A, B und C lassen sich von beiden Seiten in einem
  Schritt betreten und verlassen.
- Im Export stimmen die Höhen aller Feldmitten mit dem Spielkern überein.
  Bei fünf Ansichten je Variante folgten 52.800 erfolgreiche Klicktests
  auf projizierte Feldmitten und 8.960 auf die Ecken des Baurasters.
  Die Uferprüfung tastet die Böschungen alle Achtelfelder ab.
- `--abnahme --klein` bestand mit Übung, Drehung in 45°-Schritten,
  Draufsicht, Bewegungs- und Stellungsbefehlen und 24 Partien auf
  beiden Seiten. `--wechsel 12` bestand mit 96 Durchläufen. Bei
  `--eingriffe 10` stimmt die gesamte Ausgabe der 960 Partien mit
  dem Stand vor der Umstellung überein.

# Spieltests zur Grabenherrschaft · 14. Dezember 2026

Auf Wunsch des Auftraggebers entfällt am 14. Dezember 2026 für
[#12](https://github.com/dr-dimitri/redoubt/issues/12) die Anforderung,
Testpersonen einzubeziehen. Alle Ergebnisse stammen aus der Simulation
und dem Eingabetest am Mac. Zur Orientierung unter Zeitdruck gibt es
keine menschlichen Beobachtungen. Die [lokale Aufzeichnung](Spieltest.md)
ist optional und trennt interaktive von automatisierten Partien.

## Wie oft brauchen neue Trupps einen Auftrag?

`--eingriffe 10` spielt 960 Partien mit Startwerten von 1916 bis 1925.
Pro Zeile und Spalte zählen die **Siege der Spielerseite** in 40 Partien
auf beiden Karten und Startseiten. Stets werden eine Kaserne und 16 Trupps
bestellt. Die Starttrupps bekommen A, B und C in der Reihenfolge ihrer
Nummern. Danach erhält im ersten Durchlauf alle 20 Sekunden bis Sekunde 140
der jüngste noch nicht beauftragte Neuzugang ein Ziel. Im zweiten Durchlauf
bekommt jeder Neuzugang sofort einen Auftrag. Beide Folgen wiederholen
A, B, C ohne Rücksicht auf den Besitz.

| Vorgabe | Leicht, alle 20 s / jeder | Normal, alle 20 s / jeder | Schwer, alle 20 s / jeder |
| --- | ---: | ---: | ---: |
| Manuell | 0 / 40 | 0 / 10 | 0 / 3 |
| Schutz | 0 / 40 | 0 / 10 | 0 / 3 |
| Unterstützt | 0 / 40 | 0 / 10 | 0 / 3 |
| Eigenständig | 40 / 40 | 11 / 13 | 0 / 7 |

Auf den Stufen 1 bis 3 bleibt ein Teil der Verstärkung ohne Grabenauftrag,
wenn nur alle 20 Sekunden ein Trupp ein Ziel erhält. Die Einweisung und
Pause erklären daher abhängig von der Vorgabe, wer die Ziele neuer Trupps
wählt. Auf Stufe 4 bleiben Bau und Ausbildung in der Hand des Spielers.
Die drei Gegnerstufen unterscheiden sich in beiden Versuchen mit Stufe 4.
Zielbewertung, Nachschubplanung, Sicht, Kosten und Einheitenwerte blieben
unverändert. Gleich viele Siege belegen kein identisches Verhalten. Gegen
Leicht bei sofortigen Aufträgen gab es auf Stufe 1 zwölf Übernahmen,
auf Stufe 2 und 3 je dreißig.

Die Simulation bestätigte 13.884 von 13.895 direkten Aufträgen. Elfmal
war kein Platz frei und der bisherige Auftrag blieb erhalten. Kein gültiger
Einnahmeauftrag eines überlebenden Trupps ging vor der Kontrolle des Ziels
verloren. Die folgenden Einzelpartien verwenden Startwert 1916, Normal,
Stufe 3 und 19 direkte Aufträge. Punkte jeweils eigene zu gegnerischen.

| Ort und Seite | Erste Einnahme / erste eigene, s | Übernahmen | A | B | C |
| --- | ---: | ---: | --- | --- | --- |
| Beaumont-Hamel, Alliierte | 65,75 / 65,75 | 0 | 107 zu 0 | 97 zu 0 | 98 zu 0 |
| Beaumont-Hamel, Deutsches Reich | 74 / 74,75 | 3 | 34 zu 82 | 0 zu 136 | 52 zu 83 |
| Pozières, Alliierte | 27,25 / 27,25 | 4 | 60 zu 73 | 37 zu 92 | 47 zu 135 |
| Pozières, Deutsches Reich | 27,25 / 57,25 | 2 | 76 zu 83 | 120 zu 29 | 0 zu 189 |

## Automatisierte Gegenprobe

Die Standardprüfung mit Startwert 1916 und `--wechsel 12` bestanden
(96 Läufe, 16.787 Eingaben, 83.875 Schritte). Alle 1.140 Vergleichspartien
endeten vor der Diagnosegrenze, ohne Unentschieden. Startwert jeweils ab 1916.

| `--liga 25`, Siege des ersten Profils | HQ | Grabenherrschaft |
| --- | ---: | ---: |
| Normal gegen Leicht | 93/100 | 100/100 |
| Schwer gegen Leicht | 92/100 | 100/100 |
| Schwer gegen Normal | 100/100 | 62/100 |

| Ort | `--spiegel 50`, alliierte Siege Leicht / Normal / Schwer | `--autonomie 20`, Siege des Computers als Alliierte | Als Deutsches Reich |
| --- | --- | --- | --- |
| Beaumont-Hamel | 23 / 31 / 31 | 0 / 9 / 20 | 0 / 9 / 20 |
| Pozières | 23 / 23 / 27 | 0 / 7 / 20 | 0 / 11 / 20 |

Bei der festen Eröffnung mit 16 bestellten Trupps und Stufe 4 gewinnt Normal
36 von 80 Partien. In Pozières trennen die Startseiten vier Siege bei
je 20 Versuchen. Leicht gewinnt keine der 80 Partien, Schwer alle 80.
Das beschreibt genau diese Eröffnung. Die größere frühere Serie folgt unten.

Der signierte Universal-Export auf M2 Pro mit Metal 4.0 bestand
`--abnahme --klein` bei 1024 × 640 einschließlich Übung und 24 Partien.
Die Kopfleiste kennzeichnet eine eigene Stufe auch bei eingeklappter
Liste. F2 zeigt, wie viele Ausnahmen 0 entfernt und wie viele Trupps J
freigibt. In vier gemischten Auswahlen blieben bei J der Auftrag für B
und alle drei Ausnahmen erhalten. 0 entfernte die Ausnahmen und ließ
den Auftrag bestehen. Es gab keinen übergangenen gültigen Befehl.

`--spieltest` lieferte zwölf vollständige Grabenprotokolle und vier
getrennte Neustarts. Die Auswertung bestätigte alle Punktestände aus
den Besitzfolgen. Zwei Beispiele aus dem Eingabetest gegen Leicht mit
einer Kaserne und acht Bestellungen, jeweils eigene zu gegnerischen Punkten.

| Spielerseite | Erste Einnahme / erste eigene, s | Übernahmen | A | B | C |
| --- | ---: | ---: | --- | --- | --- |
| Beaumont-Hamel, Alliierte | 50,75 / 50,75 | 0 | 100 zu 0 | 107 zu 0 | 94 zu 0 |
| Pozières, Deutsches Reich | 27,25 / 50,00 | 1 | 106 zu 0 | 101 zu 0 | 93 zu 35 |

---

# Abnahme von Grabenherrschaft, Autonomie und Gelände am 14. Dezember 2026

Geprüft wurde der Stand auf `codex/realismus-ki-autonomie` mit Godot
4.8 .NET, dem SDK 10.0.405 und .NET 10.0.16. Der MacBook Pro mit
Apple M2 Pro lief unter macOS 27.2.1 mit Metal 4.0 und Forward+.
Der lokale Release-Export liegt in `build/realismus/Redoubt.app`.
`codesign --verify --deep --strict` bestand. Die App enthält arm64 und
x86_64. Die tatsächliche Ausführung wurde auf Apple Silicon geprüft.
Der [Leitfaden](Erweiterungen.md#prüfen-auf-macos) enthält die Befehle
zum Nachstellen mit einem frischen Export.

## Spielkern und Befehlsvorrang

Die Standardprüfung `dotnet run -c Release --project Checks -- 1916`
bestand. Geprüft wurden unter anderem die Wege zu den sechs neuen
Grabenabschnitten, die beidseitigen Zugänge aller 18 Ausstiege und der
Schutz der Hauptquartiere. [Control.cs](../Checks/Control.cs) prüft
den Abbruch nach 39 von 40 Schritten, die Rückeroberung, die Wertung
nach Abzug, den Gleichstand und unveränderliche Zwischenstände.
[Autonomy.cs](../Checks/Autonomy.cs) prüft unter anderem die vier Stufen,
die Ausnahmen, abgelehnte Befehle, den Rückzug und die Verteidigung
des eigenen HQ bei gebundenen Trupps.

Mit `--wechsel 60` wurden auf beiden Karten, beiden Seiten und in beiden
Siegmodi 480 Läufe mit 84.376 Eingaben und 421.649 Simulationsschritten
geprüft. Der Test mischt Aufträge an wechselnde Gruppen mit Änderungen
der Vorgabe, Ausnahmen und Freigaben. Kein erteilter Halt und keine
explizit gehaltene Stellung wurden automatisch aufgehoben. Die Dauer
dieser Prüfung ist auf fünf Spielminuten pro Lauf begrenzt.

## Vergleich der Gegnerprofile

Alle **3.600 Partien** der drei folgenden Serien erreichten eine
Entscheidung vor der Diagnosegrenze von 15 Spielminuten. Im Spiel gibt
es keine solche Grenze. Die Ergebnisse beziehen sich auf automatisierte
Partien, die denselben Simulationskern wie das Spiel verwenden.

**Verschiedene Profile.** `--liga 100` verwendet die Startwerte 1916 bis
2015. Jede Paarung spielt pro Spielweise auf beiden Karten und wechselt
die Seiten. Die Tabelle zählt die Siege des zuerst genannten Profils.

| Paarung | HQ-Gefecht | Grabenherrschaft |
| --- | ---: | ---: |
| Normal gegen Leicht | 372 / 400 | 400 / 400 |
| Schwer gegen Leicht | 376 / 400 | 400 / 400 |
| Schwer gegen Normal | 397 / 400 | 263 / 400 |

Der Median der Dauer über alle Paarungen lag bei knapp 309 Spielsekunden
für das HQ-Gefecht und bei 158 für die Grabenherrschaft.

**Gleiche Profile.** Bei `--spiegel 100` in der Grabenherrschaft gewann
die alliierte Seite in Beaumont-Hamel 148 von 300 und in Pozières 147 von
300 Partien. Einzelne Profile weichen stärker ab. In Beaumont-Hamel
gewann dieselbe Seite mit Normal 42 von 100 und mit Schwer 59 von 100.

**Feste Spielereröffnung.** Bei `--autonomie 50` baut die Spielerseite
eine Kaserne, bestellt 16 Trupps und überlässt die Bewegung Stufe 4.
Weitere Eingriffe entfallen. Gegen diese Eröffnung gewann Leicht 0,
Normal 95 und Schwer 199 von je 200 Partien in der Grabenherrschaft.
Der Abstand zeigt, wie stark die Schwierigkeit bei dieser Eröffnung
anspringt. Die [ergänzende Prüfung](#wie-oft-brauchen-neue-trupps-einen-auftrag)
untersucht die Wirkung direkter Befehle auf allen vier Stufen.

## Bedienung im macOS-Export

Der Lauf mit `--abnahme` bestand in 1024 × 640, 2880 × 1800 und im
Vollbild mit 3456 × 2168 Pixeln. Je Auflösung wurden beide Orte, beide
Seiten und alle drei Gegnerstufen in beiden Siegmodi gespielt. Das sind
72 abgeschlossene Partien zuzüglich Übung und Eingabetests. Dazu gehören
Tastenhilfe, Kartenwechsel, Kameradrehung, F2 mit angehaltener Spielzeit,
gemischte Auswahl, Übernahme der Vorgabe, Freigabe mit J, Aufträge über
Kopfleiste, Spielfeld, Befehlsliste und Minikarte, Neustart und Auswertung.

Ein weiterer Durchlauf mit 24 Partien bestätigte die Ergebnisse.
Trotz der Startoptionen `--windowed --resolution 1280x800` meldete
dieser Lauf 3456 × 2168. Er wird daher als Wiederholung gezählt.
Insgesamt stimmten die protokollierten Ergebnisse aller vier Serien
für den fest gewählten Startwert 1916 überein.

Im HQ-Gefecht gewann der Computer in allen zwölf Konstellationen gegen
die vorgegebenen Eingaben. Die drei Spalten unter HQ geben den letzten
Simulationsschritt an. Für die Gräben stehen die eigenen Punkte links
und die des Computers rechts.

| Ort und Spielerseite | HQ Leicht | HQ Normal | HQ Schwer | Gräben Leicht | Gräben Normal | Gräben Schwer |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Beaumont-Hamel, Alliierte | 722 | 491 | 396 | 301 / 0 | 0 / 301 | 0 / 300 |
| Beaumont-Hamel, Deutsches Reich | 614 | 700 | 438 | 301 / 0 | 0 / 301 | 0 / 301 |
| Pozières, Alliierte | 565 | 657 | 504 | 302 / 0 | 33 / 302 | 33 / 302 |
| Pozières, Deutsches Reich | 611 | 760 | 435 | 300 / 35 | 17 / 301 | 13 / 301 |

Der Test bestellt gegen Leicht über die angeklickte Kaserne 16 Trupps.
Gegen Normal und Schwer spielt er in der Grabenherrschaft nur mit den
Starttrupps. Die vier Spiele mit Bestellungen endeten je Auflösung mit einem
Sieg. Ohne Bestellungen verlor die Spielerseite achtmal. Beide HQs blieben
immer unbeschädigt. Die Endstände von 300 bis 302 Punkten entstehen,
weil alle Gräben einer Sekunde zusammen gewertet werden.

## Bildqualität und Leistung

Die Messung verwendet `--benchmark --macbook --kompakt` mit 2880 × 1800
Pixeln. Sie hebt die normale Begrenzung der Bildrate auf. Jede ruhende
Sicht enthält 60 ausgewertete Bilder, der anschließende Marsch 180.
Von 18 eigenen Einheiten und Bauten liegen bei Zoom 10 in Beaumont-Hamel
14 und in Pozières 15 im Bild. Alle Werte sind Bildzeiten in Millisekunden.
Kleinere Werte sind besser. P95 gibt an, welche Zeit 95 Prozent der Bilder
höchstens benötigen.

| Ort und Spielweise | Übersicht | Zoom 10 | Zoom 5 | Zoom 2 | Marsch bei Zoom 10 | Marsch P95 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Beaumont-Hamel, HQ | 16,38 | 14,65 | 13,11 | 12,39 | 15,14 | 15,60 |
| Pozières, HQ | 17,13 | 15,02 | 13,98 | 11,88 | 15,21 | 15,55 |
| Beaumont-Hamel, Gräben | 16,51 | 14,75 | 13,18 | 12,64 | 15,15 | 15,72 |
| Pozières, Gräben | 17,20 | 15,00 | 14,09 | 11,88 | 15,26 | 15,59 |

Bis auf die letzte Spalte zeigt die Tabelle den Median. In der zusätzlichen
Prüfung mit `--front` beginnen beide Seiten zusammen mit 46 Bodentrupps.
Die Kamera steht bei Zoom 10 über dem ersten umkämpften Graben. Der
Computer spielt auf Schwer, die Spielerseite auf Autonomiestufe 4.
Pro Aufnahme werden 480 Bilder mit laufender Simulation vermessen.

| Ort | Graben | Maximal im Bild | Median | P95 | P99 | P95 der Bilder mit Simulationsschritt |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | A | 15 | 17,34 | 18,13 | 18,63 | 17,95 |
| Pozières | C | 11 | 15,69 | 16,62 | 16,90 | 16,34 |

Bei 60 Bildern pro Sekunde stehen 16,67 ms pro Bild zur Verfügung.
In Beaumont-Hamel überschreitet das große Gefecht diese Zeit bereits
im Median. Die Ergebnisse hängen von Auflösung, Gerät und Bildausschnitt ab.
Die [Geländedokumentation](Gelaende.md) erläutert die Detailstufen,
die Abweichungen vom historischen Gelände und die Herkunft der Texturen.

### Natives Vollbild

Für dieselben Szenen der Grabenherrschaft wurden `--macbook` und
`--kompakt` weggelassen. Bei bestätigten 3456 × 2168 Pixeln ergaben sich
folgende Bildzeiten in Millisekunden. Der Marsch verwendet den Aufbau
mit 18 eigenen Einheiten und Bauten, das Gefecht wieder 46 Bodentrupps
beider Seiten zu Beginn.

| Ort | Marsch | Marsch P95 | Gefecht | Gefecht P95 | Gefecht P99 | Maximal im Bild beim Gefecht |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | 20,14 | 20,35 | 22,77 | 24,00 | 24,54 | 15 |
| Pozières | 20,44 | 20,60 | 21,11 | 22,18 | 22,72 | 12 |

Die Mediane im Gefecht entsprechen rund 44 bzw. 47 Bildern pro Sekunde.
Die Stichprobe umfasst je einen vollständigen Lauf pro Ansicht. Die
Simulationszeit für 480 Bilder hängt von der Bildrate ab. Die sichtbare
Truppzahl kann deshalb auch bei gleichem Startaufbau etwas abweichen.

Bei wiederholten Teststarts meldete das Vollbild vereinzelt 1280 × 800.
Der Versuch mit `--resolution 3456x2168` ergab 3456 × 1922. Zwei weitere
Vollbildtests wurden ohne Bildausgabe abgebrochen. Nach einem Fensterlauf
gelang die Wiederholung im nativen Vollbild. Die Ursache ist offen.
In die Tabelle gingen nur Läufe mit der angegebenen Auflösung ein.
Die weitere Messung und Optimierung ist in
[Issue #14](https://github.com/dr-dimitri/redoubt/issues/14) beschrieben.

### Weitere Sicht- und Bedienprüfungen

Der Übungsmodus erreichte bei 2880 × 1800 in der Übersicht 30,0 bzw.
29,9 Bilder pro Sekunde, über dem HQ bei Zoom 10 auf beiden Karten
30,0 und in der Pause 12,1. Diese Werte wurden bei ruhender Kamera mit
der normalen Bildratenbegrenzung gemessen. Der Wechsel über das Menü
ins Fenster und mit F11 zurück ins Vollbild sowie das Beenden aus
Hauptmenü und Pause bestanden die gesonderten Prüfungen.

Der Lauf mit `--benchmark --explosion` und `--aufnahme` überprüfte in
312 Bildern den zeitlichen Ablauf eines Einschlags. Nach dem Auflösen
des Rauchs blieb die Bodenveränderung sichtbar. Die Prüfung
`CheckTrails` bestätigte, dass bei unterbrochenem Sichtkontakt keine
neuen Bewegungsspuren entstehen und ein Neustart die Spuren löscht.

## Aufnahme der Grabenherrschaft

Die beiden Aufnahmeläufe schreiben Bilder aus dem Spiel mit 30 Bildern
pro Spielsekunde. Die Simulation wartet beim Speichern. Der erste Lauf
ersetzt die Zeitmessung durch eine achtsekündige Kamerafahrt über
Beaumont-Hamel. Der zweite zeigt in 18 Sekunden das Öffnen von F2, den
Schwenk per Minikarte und den ersten Punktgewinn in Pozières. Er prüft
auch den Stillstand der Einnahme bei geöffnetem Menü. Alle Figuren,
Bewegungen und Effekte kommen aus dem Spiel.

```sh
app="$PWD/build/realismus/Redoubt.app/Contents/MacOS/Redoubt"
mkdir -p build/realismus/beaumontFilm build/realismus/pozieresFilm
"$app" --fullscreen -- --benchmark --macbook --kompakt --front --grabenfilm --aufnahme="$PWD/build/realismus/beaumontFilm"
"$app" --fullscreen -- --abnahme --macbook --kompakt --grabenfilm --aufnahme="$PWD/build/realismus/pozieresFilm"
```

Zur Vorschau wurden die beiden Folgen mit FFmpeg ohne Ton verbunden.
Die lokale Datei `build/realismus/Redoubt-Grabenherrschaft.mp4` enthält
780 Bilder in H.264, 1920 × 1200 Pixel, 26 Sekunden. Die Datei ließ
sich vollständig dekodieren. Für die Abnahme reicht die Prüfung der
Einzelbilder in `beaumontFilm/Front` und `pozieresFilm/Einnahme`.

---

# Abnahme von Reichweiten, Bewegung und Flugplatzbau am 13. Dezember 2026

Geprüft wurde der lokale Release-Export aus dem Arbeitsbranch
`codex/reichweiten-wege-flugplatz` auf einem MacBook Pro mit Apple M2 Pro,
Metal 4.0 und Forward+. Godot 4.8 .NET, .NET SDK 10.0.405 und die Laufzeit
10.0.16 kamen zum Einsatz. Die Signaturprüfung mit `codesign` bestand.
Die App enthält arm64 und x86_64. Die Ausführung wurde auf Apple Silicon geprüft.
Der Vergleich zur Last im Übungsmodus und die Bildzeiten im nativen
Vollbild stammen vom vorherigen Stand `codex/kamera-auswahl-uebungsmodus`.

## Reproduktion

Nach dem [Build](../README.md#eigene-app-exportieren) im Projektstamm ausführen.

```sh
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --abnahme
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --abnahme --klein
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --anzeigetest
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --beendentest
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --beendentest --menue
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --abnahme --macbook --kompakt
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --pozieres
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --macbook --kompakt
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --macbook --kompakt --pozieres
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --macbook --kompakt --uebung
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --macbook --kompakt --uebung --pozieres
```

Optional schreibt `--aufnahme="$PWD/build"` hinter den Testoptionen
Aufnahmen in den Build-Ordner. Im Grafiktest entstehen außerdem die beiden
Menübilder jeweils beim Lauf für den betreffenden Ort. Beaumont-Hamel
liefert zusätzlich `Khaki.png` und `Feldgrau.png` mit der höchsten Detailstufe
der Spielmodelle. Die Inspektionskamera vergrößert stärker als der Spielzoom.
Die Dateien `Khaki-Modell.png` und `Feldgrau-Modell.png` zeigen je eine
Figur von vorn und hinten vor einer neutralen Fläche in Godot. Die Figur
rechts ist für den Vergleich auf 86 Prozent verkleinert. Die drei
[Gesichter](Gesichter.md) teilen sich eine Textur.

Die beiden Aufnahmen mit der Endung `-Haltungen.png` zeigen Stehen, Knien
und Liegen bei angehobenen Armen. `Granattrichter.png` und `Grabendeckung.png`
zeigen die automatische Haltung in beiden Deckungsarten. Die Aufnahmen
lassen sich separat erzeugen.

```sh
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --figuren --aufnahme="$PWD/build"
```

Mit `--bewegung` erzeugt die App 360 Einzelbilder für eine zwölfsekündige
Sequenz bei 30 Bildern pro Sekunde. Eine feste Folge von Zuständen steuert
die Spielmodelle und die Kamera für die Aufnahme. Die Animation berechnet
der reguläre Renderer. Die Sequenz zeigt die Übergänge beim Gehen, Knien,
Liegen, beim Schulteranschlag und beim Betreten und Verlassen von Deckung.

```sh
mkdir -p build/Sequenz
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --bewegung --aufnahme="$PWD/build/Sequenz"
```

Der Grafiktest prüft die Geometrie aller vier Bodentruppentypen für beide
Seiten in den drei Detailstufen. Er kontrolliert die Koordinaten, die
Normalen, die Dreiecksindizes, die Körperhöhe und die Zunahme der
Dreieckszahl pro Stufe. Beide Läufe meldeten `FIGUREN OK`. Die visuelle
Prüfung der Nahaufnahmen bezieht sich auf die reguläre Infanterie.

## Stellungen und Ballone

Der Grafiktest prüft außerdem für beide Seiten die drei Artilleriemodelle,
das MG-Nest und den Beobachtungsballon. Pro Modell durchläuft er drei
Detailstufen. Er kontrolliert die Netzgeometrie, die Normalen, die Höhe
und die zunehmende Dreieckszahl. Beide Karten meldeten im Export
`STELLUNGEN UND BALLONE OK`.

Die folgenden Befehle erzeugen jeweils eine Nahaufnahme pro Modell und
Seite, zwei Ansichten mit Bodenstation und eine Kamerafahrt als Bildfolge.
Für die Kamerafahrt steuert ein Skript die Spielmodelle und löst beim
zweiten Ballon die Absturzanimation aus. Der Regeltest für den Abschuss
läuft separat in `Checks/Balloons.cs`.

```sh
mkdir -p build/Film5
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --modelle --aufnahme="$PWD/build"
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --modellfilm --aufnahme="$PWD/build/Film5"
```

## Flüge und Befestigungen

Der Grafiktest kontrolliert auch die Geometrie der Flugplätze und
Doppeldecker beider Seiten sowie der einzelnen Draht- und Sandsackabschnitte
in drei Detailstufen. Beide Karten meldeten `FLUGMODELLE UND BEFESTIGUNGEN OK`.
Die folgenden Läufe stellen eine Inspektionskamera auf den ersten Flug
zur nächsten Kontrollzone ein. Flugbahn und Landung stammen aus der
normalen Simulation ohne weitere KI-Befehle. Die Nahaufnahmen zeigen
auch eine eigens angeordnete Gruppe von Befestigungen mit Abzweigungen.
Die Filmoption zeichnet sechs Bilder pro Simulationsschritt auf, also
24 Bilder je Spielsekunde.

```sh
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --flugmodelle --aufnahme="$PWD/build"
mkdir -p build/Film6
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --flugmodelle --flugfilm --aufnahme="$PWD/build/Film6"
```

## Hauptquartiere, Dorfgebäude und Ruinen

Der Grafiktest prüft die beiden Hauptquartiere und vier Fassadenvarianten
in fünf Schadensstufen und drei Detailstufen. Für alle 90 Kombinationen
prüft er Koordinaten, Normalen, Indizes, Abmessungen und die Zunahme der
Dreieckszahl bei näherem Zoom. Hinzu kommen die Abmessungen der
beschädigten Hangars und der Überreste aller baubaren festen Anlagen.
Beide Karten meldeten im Export `GEBÄUDE UND RUINEN OK`.

Die folgenden Läufe zeigen die regulären Spielmodelle mit einer separaten
Kamera. Der erste Lauf liefert 20 Standbilder für beide Seiten und zwei
Wohnhäuser. Der zweite erzeugt eine Bildfolge mit 468 Bildern bei
24 Bildern pro Sekunde. Die Aufnahmen zeigen das alliierte Hauptquartier,
ein Dorfhaus und das deutsche Hauptquartier. Der Test gibt die Lebenspunkte
für jede Stufe vor. Staub, fallende Teile und die Bewegung der Fahnen
berechnet der Spielrenderer.

```sh
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --gebaeude --aufnahme="$PWD/build"
mkdir -p build/Film7
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --gebaeude --hausfilm --aufnahme="$PWD/build/Film7"
```

Der Spieltest erzeugt unabhängig davon `Pozières-Deckung.png` und je eine
Aufnahme der HQ-Ruine pro Karte, wenn `--abnahme` mit der Option
`--aufnahme="$PWD/build"` läuft. Er wählt die Einheiten über die
Spieloberfläche aus. In Pozières lässt er auf Leicht je Seite ein
Dorfhaus einstürzen, schickt einen Trupp in Deckung und prüft nach einem
Neustart den direkten Auftrag an einen Bodentrupp und den Neubau über
den Trümmern. In jeder Partie muss das verlorene Hauptquartier als Ruine
erhalten bleiben. Auf Leicht öffnet der Test außerdem „Schlachtfeld“,
prüft den unveränderten Endschritt und kehrt zur Auswertung zurück.

## Besetzte Dorfgebäude

Der Grafiktest kontrolliert zusätzlich 48 Kombinationen mit geöffneten
Fenstern und Scheunentoren. Vier Fassaden, vier Zustände bis zum Einsturz
und drei Detailstufen durchlaufen dieselben Geometrieprüfungen wie die
leeren Häuser. Der folgende Aufruf liefert je fünf Nahaufnahmen der
beiden Seiten und der Scheune. Der zweite Aufruf erzeugt 360 Einzelbilder
für eine Sequenz von 15 Sekunden bei 24 Bildern pro Sekunde.

```sh
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --besetzung --aufnahme="$PWD/build"
mkdir -p build/Film8
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --besetzung --besetzungsfilm --aufnahme="$PWD/build/Film8"
```

Die Inspektionskamera zeigt die regulären Spielmodelle auf einem
separaten Ausschnitt mit vorgegebenen Zuständen. Die Aufnahme zeigt
Deckung, Feuer aus einem Fenster, Schaden am Dach, Einsturz und
Überlebende in den Trümmern. Die Schadensberechnung prüfen die
Regeltests unabhängig von dieser Bildfolge.

Bei der Abnahme in Pozières besetzt auf Leicht jede Seite per Rechtsklick
ein Dorfgebäude und wählt die Besatzung über die Fassade erneut aus.
Auf alliierter Seite folgt ein Bewegungsauftrag ins Freie, auf deutscher
Seite ein Klick auf „Gebäude verlassen“. Nach dem Neustart prüft der
Test den direkten Angriff mit Alt und Rechtsklick. Mit der Aufnahmeoption
entsteht auch `Pozières-Besetzung.png` mit der normalen Spielkamera.

## Kartenbreite, Reichweite und Schutz

`Checks/Trenches.cs` zählt die Felder zwischen den beiden vordersten
Grabenlinien je Zeile. Die 20 Prozent werden über alle 32 Zeilen gemittelt
und auf ganze Spalten gerundet, damit beide Linien ihre Form behalten.

| Ort | Kartengröße | Mittlerer Abstand vorher | Mittlerer Abstand jetzt | Verkürzung |
| --- | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | 83 × 32 | 66,19 Felder | 53,19 Felder | 19,64 % |
| Pozières | 82 × 32 | 71,88 Felder | 57,88 Felder | 19,48 % |

Für die leichte Artillerie und die Feldartillerie kommt zum gerundeten
Anteil von 30 bzw. 50 Prozent der mittleren Lücke ein Feld hinter der
eigenen Front hinzu. `Checks/Trenches.cs` prüft auf beiden Seiten
die Karte, die Anzeige und die Befehlsannahme an der unteren und
oberen Grenze sowie jeweils ein Feld außerhalb. Die Radien betragen
17 und 28 Felder in Beaumont-Hamel sowie 18 und 30 in Pozières.
Auf kleinen Testfeldern ohne zwei gegenüberliegende Fronten gelten die
Grundwerte aus `Roster`.

`Checks/Bunkers.cs` prüft auf beiden Karten für beide Seiten
die Verteilung der Eingänge und die Erreichbarkeit jedes gegnerischen
Grabenfelds von mindestens einem legalen Bauplatz beim eigenen HQ.
Auf dem Testfeld ist das gegnerische HQ innerhalb der Reichweite. Der Test
prüft die Sperre bei direkten Zielbefehlen, Dauerfeuer und automatischer Zielwahl.
Kontrollierte Zufallswerte prüfen getrennt einen Treffer durch Streuung und
den Schaden eines benachbarten Einschlags. Die schwere Artillerie feuert
in den Schritten 1 und 121. Der Preis beträgt 630 Nachschub.

Vier bedrohte Trupps teilen sich einen Bunker mit drei Plätzen. Geprüft
werden Sichtbarkeit, Schutz, zehn Sekunden ab dem jeweiligen Eintritt,
Rückkehr zur gehaltenen Stellung und der sofortige Ausstieg bei zehn
Feldern Abstand zu einem anderen Teil derselben Grabenlinie. Die Prüfung
zählt fünf direkte Treffer und einen benachbarten Einschlag vor dem
Einsturz beim sechsten direkten Treffer. Das Dauerfeuer läuft anschließend
weiter. Der Neustart setzt den Schaden zurück. Im Export zeigt
`Bunker.png` den belegten Unterstand im Übungsmodus.

## Gruppen und Befehlsleiste

`Game/ExerciseCheck.cs` öffnet mit derselben Auswahl nacheinander die Listen
für Artillerie und Infanterie. Zwei Stellungen erhalten ein unbekanntes
Zielfeld. Beide Bodentrupps erhalten „Stellung halten“ über den linken
Rand des Menüs. „Feuer einstellen“ lässt den Haltebefehl bestehen.
Bei einer reinen Artillerieauswahl muss die Zielwahl auch nach einer
Spielsekunde noch funktionieren. Die Bilder heißen `Artilleriebefehle.png`
und `Infanteriebefehle.png`.

Für den ersten Spieltest gibt es sechs frei belegbare Gruppen. Die
Ziffern bleiben für die Baukarten verfügbar. Die Gruppen werden mit der
Maus sowie über Cmd und Wahltaste bedient. Der erste Angriffsbefehl
berücksichtigt nur sichtbare Gegner. Die Rückzugsziele sind fertige
eigene Stellungen und ersatzweise der Bereich am eigenen Hauptquartier.

`Game/CommandCheck.cs` prüft auf Leicht je Karte und Seite die Auswahl
über die Liste, Mehrfachauswahl mit Umschalt, Speichern, Kombinieren,
Ersetzen und Auflösen. Der Test ruft eine Gruppe auch bei eingeklappter
Liste ab. Er prüft Angriff vor und nach Sichtkontakt, Rückzug, Halt,
Pause und Neustart. Anschließend bestellt er zwölf weitere Trupps
und kontrolliert, dass das Scrollen in der Liste die Karte unverändert lässt.
Die Eingaben werden im Spiel über Godots Viewport zugestellt.
Die Aufnahmen mit den Endungen `-Angriff.png` und `-Gruppen.png`
zeigen die aktive Auswahl während dieser Abläufe.

`Checks/Orders.cs` prüft die Spielregeln beider Seiten ohne Grafik.
Zu den Fällen gehören überlappende Gruppen, verlorene Einheiten,
Rückbau, gemischte Auswahl mit festen Stellungen, Verfolgung, Sichtverlust
und der Schutz fremder Befehlsdaten. Die Rückzugstests prüfen Baustellen,
blockierte Wege, den Verlust der Stellung während des Marsches, getrennte
Ziele für zehn Trupps am Hauptquartier und die Rückkehr zum Flugplatz.

## Stellung halten, Deckung und Kontrollzonen

Mit „Stellung halten“ bleibt die Einheit bis zum nächsten Auftrag
an ihrem Platz. Weicht sie vor einem Einschlag aus, kehrt sie danach zurück. Sie verteidigt sich selbstständig
und folgt keinem Gegner. Für „Kontrollzone einnehmen“ gilt die nächste
erreichbare, noch nicht eigene Zone. Die Schaltflächen A und B in der aufgeklappten Liste erlauben die
direkte Zielwahl. Bei Gruppen erhält die Zone mit den meisten möglichen
Teilnehmern Vorrang, danach zählt die Summe der Weglängen. Bei Gleichstand
entscheidet die Reihenfolge der Zonen auf der Karte.

`Checks/PositionOrders.cs` prüft beide Seiten ohne Grafik. Zu den
Fällen gehören die Verteidigung durch Pioniere während einer Reparatur,
besetzte und einstürzende Häuser, getrennte Ziele für Gruppen, gesperrte
Kontrollbereiche und die direkte Verstärkung eigener Zonen. `Game/PositionOrderCheck.cs` bedient auf beiden Karten
für jede Seite die Leiste über den Viewport, prüft die Tasten V, D und Z
und verfolgt alle drei Starttrupps bis zur Ankunft in Deckung. Die
Regeltests mit Startwert 1916 lieferten in Debug und Release dieselbe
Ausgabe. Die Eingabetests gelangen im Vollbild und im kleinen Fenster.

## Kamerabewegung

Bei einem Testzug von 100 Bildpunkten mit der mittleren Maustaste
verschiebt sich die Karte nach dem ersten Schritt bei 60 Hz um 13 und
insgesamt um 55 Bildpunkte. Der Test prüft auch den weichen Übergang
über die Minikarte, Trackpad-Verschiebung, den sofortigen Stopp per
Klick sowie das Ein- und Auszoomen mit festem Punkt unter dem Mauszeiger.
Die Kamera läuft unabhängig von den vier Simulationsschritten pro Sekunde.
Der Test bewegt den Zeiger nacheinander an alle vier Ränder der sichtbaren
Spielfläche. Nach einer Viertelsekunde muss der Ausschnitt in die passende
Richtung gewandert sein. Der Test wiederholt das an jedem Rand nach
einem Klick und nach dem Zoomen. Über der Liste muss die Bewegung sofort stoppen.

Mit einem synthetischen Trackpad-Ereignis von drei Einheiten verschiebt sich
die Karte bei Kameragröße 10 um 11,3 statt 30 Bildpunkte. In der Nahansicht
bei Größe 2 sind es rund 8,4 Bildpunkte. Die Prüfung deckt den ersten
Bewegungsschritt, den Auslauf und eine sehr schnelle Wischgeste ab.
Die Eingaben kommen über Godots Viewport. Das Bediengefühl am physischen
Trackpad wurde nicht bewertet.

Auf beiden Karten dreht der Test für jede Seite die Übersicht in acht
Schritten einmal vollständig, jeweils schräg und senkrecht. Alle Feldmitten
müssen im sichtbaren Bereich bleiben. Nach dem Heranzoomen und einer
weiteren Drehung prüft er den Drehpunkt, gleiche Achsenlängen und rechte
Winkel in der Draufsicht, Auswahl und Ziel per Mausklick sowie die Rückkehr
mit Tab und den Neustart. Die Minikarte behält ihre Orientierung.

Die Nahaufnahmen `-Ring`, `-Auswahl`, `-Auswahl-Reflex` und `-Draufsicht`
zeigen den Tiefentest der Ringe und den wandernden Glanz nach 0,55 Sekunden.
Der Ring ist ein gemeinsames Torusnetz. Der Shader übernimmt die Bodenhöhe
aus dem Höhenraster, die Animation folgt der Spielzeit und ruht bei Pause.
Pro Ausstiegsfeld ist eine Leiter vereinbart. Auf geraden Stücken und
Kurven bleibt die gegenüberliegende Wand geschlossen. An Verzweigungen
steht die Leiter in der größten Lücke. Die Ausstiegsfelder behalten ihren Platz im
jeweiligen Graben. Der Ausstieg bleibt an Leitern und Einbrüche gebunden.

Die Option `--aufnahme` speichert unter anderem die Bilder mit den
Endungen `-Kontrollzone.png` und `-Schutzsuche.png`. Für eine zwölfsekündige
Sequenz in Pozières mit 30 Bildern pro Sekunde schreibt der folgende
Aufruf 360 Einzelbilder nach `build/Befehlsfilm`. Eingaben und Zeitschritte
sind für die Aufnahme vorgegeben.

```sh
build/Redoubt.app/Contents/MacOS/Redoubt --resolution 3456x2168 --fullscreen -- --abnahme --befehlsfilm --aufnahme="$PWD/build"
```

## Vorrücken und Patrouillieren

Auf freiem Gelände gibt es acht Laufrichtungen. Eine Diagonale über eine
Ecke setzt zwei freie Nachbarfelder voraus. `Checks/March.cs` prüft die
direkte Route und den tatsächlichen Marsch aller vier Bodentruppentypen
mit vier statt drei Schritten der Spieluhr pro Feld auf offenem Boden.
Die Tests decken blockierte Ecken, Grabenkanten und Hauseingänge ab.
Die normale und die gewichtete Suche verwenden denselben Graphen.

Beim Vorrücken hält jeder Trupp an, sobald er einen sichtbaren Gegner
in Reichweite angreifen kann. Das Marschziel bleibt gespeichert. Sobald
kein solcher Gegner mehr in Reichweite ist, setzt der Trupp seinen Weg fort.
Für die Patrouille werden zwei frei gewählte Punkte nacheinander
angeklickt. Der zweite Klick schließt den Auftrag ab. Die Prüfung umfasst
auch den Rückweg, da Gräben nur an bestimmten Stellen verlassen werden
können. Bei Gruppen liegen die Wendepunkte der einzelnen Trupps leicht
versetzt. Der tatsächliche Weg richtet sich nach dem Gelände.

`Checks/March.cs` prüft für beide Seiten die Unterbrechung und Fortsetzung
des Marsches, den Schutz vor Einsicht in gegnerische Aufträge, mehrere
Umläufe, ungültige Punkte, eine fehlende Ausstiegsmöglichkeit, Pause,
Abbruch und Befehlswechsel. Der Gruppentest lässt zwei Trupps auf die
jeweils andere Position zulaufen und prüft, dass alle drei Trupps
wiederholt umkehren, ohne ein Feld gleichzeitig zu belegen.

`Game/MarchCheck.cs` steuert die Schaltflächen und Tasten M und U im
Export. Auf Leicht durchläuft jede Seite beide Karten. Die Prüfung
umfasst Abbruch mit Esc und Rechtsklick, die beiden Wendepunkte, Halt,
Ankunft am Marschziel und einen gemeinsamen Vorstoß der drei Starttrupps.
Mit `--aufnahme` entstehen die Bilder `-Patrouille.png` und `-Vorruecken.png`.
Der folgende Lauf zeichnet zusätzlich 480 Bilder unter `build/Marschfilm`
auf. Die Sequenz zeigt bei 24 Bildern pro Sekunde 40 Spielsekunden
in 20 Sekunden. Die Eingaben sind vorgegeben, die Simulation läuft mit
der regulären KI.

```sh
build/Redoubt.app/Contents/MacOS/Redoubt --resolution 3456x2168 --fullscreen -- --abnahme --marschfilm --aufnahme="$PWD/build"
```

## Übungsmodus und Tastenbelegung

`Checks/Practice.cs` prüft auf beiden Karten mit beiden Startseiten
sechs vollständige Züge, freie Startplätze, getrennte Gruppen und
Autonomievorgaben sowie Aufträge auf beiden Seiten. `Checks/Reaction.cs`
prüft Bau, Ausbildung und Nachschub im Übungsmodus. Die Kaserne
lässt sich nur im eigenen Gebiet bauen. Vor dem letzten Bauschritt lässt
sich kein Trupp ausbilden. Nach acht zusätzlichen Scharfschützentrupps und
600 Simulationsschritten ist der Nachschub unverändert. Die Übung läuft
weiter. Beim Neustart erhält jede Seite erneut ihr HQ und drei Züge.

`Game/ExerciseCheck.cs` startet die Übung im Export über das Menü.
F1 öffnet die Hilfe vor der Partie und in der Einweisung. Im Spiel öffnet
ein Klick auf F1 in der Kopfzeile dieselbe Hilfe. Die Prüfung kontrolliert
die Pause während des Nachschlagens, die Fortsetzung, das Schließen per
Maus, Esc und F1 sowie die Rückkehr aus der Übung ins Menü. Mit
`--aufnahme` entstehen `Tasten.png`, `Übung-Menü.png`, `Übung.png` und
`Vorwarnung.png`.

Die [A4-Druckfassung](../output/pdf/Redoubt-Tastenbelegung.pdf) wurde
gerendert und als einzelne Seite geprüft. Der extrahierte Text enthält
alle Überschriften, Tastenkürzel und Beschreibungen aus `Game/Tasten.txt`.

## Grabenangriff und Truppverhalten

Der Eingabetest in `Game/ExerciseCheck.cs` wählt Infanterie, einen
Flammenwerfer und zwei schwere Artilleriestellungen zusammen aus. Er prüft,
dass das Überfahren der gegnerischen Linie keinen Befehl auslöst,
ein Linksklick zwei Sturmaufträge und zwei Feueraufträge vergibt und der
Stoppknopf nach der Auswahl eines Scharfschützen nur das Trommelfeuer
beendet. Die Aufnahmen heißen `Grabenangriff.png` und `Trommelfeuer.png`.

`Checks/Initiative.cs` prüft für beide Seiten getrennte Grabenlinien,
Abzweigungen, diagonale Verbindungen, Abstände und die Wegwahl bei
sichtbaren und verdeckten MG-Nestern. Die Fälle umfassen auch den einzigen
verfügbaren Weg, die Mindestreichweite, eine Pause, den Wechsel der
Zielfelder, die Fortsetzung nach einem Einbruch, das Ende per Einzelbefehl
sowie die Ankunft der Trupps im Graben. Die Computersteuerung vergibt
den Grabenauftrag im Test selbstständig. Ein weiterer Test schickt
auf beiden Karten von beiden Seiten je acht Trupps vom Hauptquartier
zur gegnerischen Linie. Nach 400 Schritten im Übungsmodus haben sie
acht unterschiedliche Grabenfelder erreicht.

Bei den Startwerten 0 bis 499 landeten auf jeder Seite 350 von 500
Handgranaten auf dem Zielfeld. Der Test prüft die tatsächliche
Schadensfläche, die Abklingzeit, den Verzicht auf den Wurf bei einem
eigenen Nachbartrupp im Wirkungsbereich und die Vertraulichkeit der
Abklingzeit. Weitere Fälle prüfen die Priorität gegnerischer Flammenwerfer,
die geschützte Position eines Scharfschützen und den Abstand zu eigenen
Trupps bei gleichzeitiger Gegenwehr.

## Automatische Truppenverteilung

`Checks/Posting.cs` bildet auf beiden Karten für beide Seiten fünf
Infanterietrupps, drei Scharfschützentrupps, drei Flammenwerfertrupps
und zwei Pioniertrupps aus. Die Prüfung umfasst den ersten Platz auf
Höhe des Hauptquartiers, die Verteilung über alle vier Viertel der
vorderen Linie, freie Nachbarfelder um die Flammenwerfer und die
Warteplätze der Pioniere. Die Starttrupps bleiben unverändert.

In Beaumont-Hamel kommen pro Seite 38 neue Infanterietrupps hinzu.
Die ersten 32 Plätze der vorderen Linie sind anschließend belegt.
Auf alliierter Seite stehen sechs weitere Trupps im rückwärtigen Graben,
auf deutscher Seite warten sechs bei der Kaserne. Ein direkter Auftrag
und ein Rückzug aus dem vollen Graben prüfen das Passieren der anderen
Trupps. Bei der Bewegung kontrolliert der Test in jedem Schritt die
eindeutige Feldbelegung und den Ausstieg über eine Leiter.

Ein kleineres Testfeld prüft gleichzeitige Ausbildungen, reservierte
Plätze, das Nachrücken aus der Reserve, den Verlust einer Kaserne,
zerstörte Abschnitte und die Rückkehr eines Pioniers. Eine Sperre
erzwingt zunächst einen rückwärtigen Platz. Nach dem Öffnen wechselt
der Trupp von selbst nach vorne. Die gegnerische Ansicht enthält keine
Reservierung. Ein abgeschlossener Marschbefehl bleibt wirksam. Weitere Fälle
prüfen Pause, abgelehnte Ziele, Halt, Stellung halten, Haltungswahl,
Abbruch durch einen Gebäudebefehl und die Ankunft an einer Befestigung,
bevor die Verteilung wieder beginnt.

`Game/ExerciseCheck.cs` bestellt im Übungsmodus über die Bauleiste und
die Tastatur neun neue Trupps. Der Test wählt die neuen Trupps aus,
zentriert die Kamera, prüft die Positionen und bedient **S** und **T**
über den Viewport. Mit `--aufnahme` zeigt `Grabenverteilung.png` die
acht Trupps in der vorderen Linie und den Pionier bei der Kaserne.

## Vorwarnung und Deckung

`Checks/Reaction.cs` prüft direkte und automatische Zielwahl an beiden
Reichweitengrenzen und außerhalb. Für jede Artillerieklasse liefen 256
Startwerte. Nur die schwere Artillerie verteilte sich über alle 25 Felder.
Bereits ausgelöste Einschläge erfolgen auch nach dem Abbau der Stellung.

Alle vier Bodentruppentypen beider Seiten erreichen im Test vor dem
Einschlag ein Haus, einen Graben oder einen Trichter und erhalten dort
weniger Schaden. Ohne Auftrag bleiben sie in Deckung. Die Tests prüfen
die Wiederaufnahme einer Patrouille, das Erreichen eines Wegpunkts
während des Ausweichens, die Rückkehr zur gehaltenen Stellung und das
Weiterkämpfen bei Infanteriebeschuss. Im Export prüft der Übungslauf,
dass die Tonwiedergabe startet und der Graben erst sechs Schritte nach
der Warnung einstürzt. Die Lautstärke wurde nicht nach Gehör bewertet.

## Kaserne, Flächenschaden und Rauch

`Game/TrainingCheck.cs` baut mit **N** auf beiden Karten für beide Seiten
eine Kaserne. Der Test bestellt 10 Infanterie-, 5 Scharfschützen-,
5 Flammenwerfer- und 2 Pioniertrupps über die Kasernenleiste. Er prüft
die erste Abbuchung, entfernt einen einzelnen Trupp und einen ganzen
Auftrag und bestellt über die Taste 2 einen weiteren Scharfschützentrupp. Die Aufnahmen enden
auf `-Kaserne.png`. Der Grafiktest prüft die Kaserne in drei Detailstufen
vom intakten Gebäude bis zur Ruine.

`Checks/Training.cs` verfolgt zuerst eine Folge von 10, 5 und 2 Trupps,
danach fünf weitere Scharfschützentrupps bis zum Austritt neben der Kaserne. Die Prüfung umfasst die Reihenfolge, die automatische Pause bei
Nachschubmangel, die Fortsetzung, verdeckte gegnerische Aufträge, Rückbau,
zwei unabhängige Kasernen und eine blockierte Tür. Die bestehenden Tests
für Pioniere, Häuser und Deckung nutzen feste Startpositionen über eine nur
für das Prüfprojekt freigegebene Aufstellung.

`Checks/Explosions.cs` prüft die Quadrate von 2 × 2, 3 × 3 und 4 × 4
Feldern aus entgegengesetzten Richtungen sowie die Wirkung auf eigene
und fremde Bauten. Ein weiterer Fall prüft den Wegfall der Ausbildung
bei Zerstörung. Bei 100 festen Startwerten von 0 bis 99 lösten 83 Verluste
eine Explosion aus. Die Regel zieht pro Verlust einmal mit einer
Wahrscheinlichkeit von 4/5. Weitere Fälle prüfen Kettenreaktionen ohne
doppelte Explosion eines Trupps. Die Tests prüfen außerdem Wind, die gegenseitige
Sicht, die Zielerfassung, die Freigabe nach Abzug der Wolke und den
Schutz eines verdeckten Trupps vor einer Doppelbelegung durch Neubau.

Der folgende Aufruf zeichnet einen einzelnen Einschlag in Beaumont-Hamel
mit der normalen Simulation auf. Für 13,75 Sekunden bei 24 Bildern pro Sekunde
entstehen 330 Einzelbilder in `build/Einschlag`. Die Bildfolge zeigt
den Flug ab dem Start, Lichtblitz, Erdauswurf, Grabenbruch, Ausbreitung
und Abklingen des Rauchs.

```sh
build/Redoubt.app/Contents/MacOS/Redoubt --fullscreen -- --benchmark --explosion --aufnahme="$PWD/build"
```

## Flugplatz mit Taste 9

Im Ausgangsstand gelang der Bau über H, 9 und einen Klick auf die Mitte
eines freien Nachbarfelds des HQ auf beiden Karten und Seiten. Eine
generelle Sperre ließ sich dabei nicht reproduzieren. An den Ecken
gedrehter Baufelder konnte die nächstgelegene Feldmitte jedoch zu einem
anderen Feld außerhalb des Baugebiets gehören. Die Auswahl für Gebäude
folgt jetzt den projizierten Feldgrenzen.

`Game/ExportCheck.cs` prüft den Aufruf aus der Kartenmitte, die
Bestätigung eines sichtbaren Vorschlags per Eingabe und die Kosten.
Der zweite Test klickt zuerst auf das belegte HQ und dann auf ein
freies Nachbarfeld. Der dritte dreht die Ansicht und klickt erst
außerhalb des Radius und dann knapp innerhalb einer Ecke des äußersten
erlaubten Felds. Die beiden Karten laufen jeweils mit beiden Seiten,
zusätzlich prüft die Übung in Beaumont-Hamel den kostenlosen Bau.
Die Aufnahmen enden auf `-Flugplatz.png`.

## Partien im Export

Der Export lief bei **3456 × 2168** im Vollbild sowie bei **2880 × 1800**
und **1024 × 640** im Fenster. Die zwölf Kombinationen aus Karte, Seite
und Profil lieferten bei jeder Größe dieselben Ergebnisse. Mit geöffneter
Seitenleiste belegt das Spielfeld bei 2880 × 1800 rund 68 Prozent der
Fensterfläche, zuvor rund 55 Prozent. Die Rechnung verwendet die
Abmessungen der Bedienleisten im logischen Koordinatensystem des Spiels.
Die Pop-up-Menüs werden nur während der Befehlswahl eingeblendet.

Ein vorheriger Godot-Entwicklungslauf mit **3024 × 1964** auf dem
6K-Bildschirm bestand ebenfalls. Beim anschließenden Exporttest auf
dem kleineren Bildschirm begrenzte macOS die Fensterhöhe auf 1922 Pixel.
Beim zweiten Start bot das Spiel die zu große Fensterstufe nicht mehr an.
Die Startoption `--windowed` allein beließ die App im Vollbild. Mit
`--macbook --kompakt` wählt der Test im Menü ausdrücklich 2880 × 1800
und prüft die tatsächliche Fenstergröße. Der separate Anzeigetest wechselt
per Menü ins kleine Fenster und mit F11 ins Vollbild.

Der separate Test `--beendentest` klickt im Vollbild auf „Beenden“ in der Pause.
Mit `--menue` prüft er denselben Knopf im Hauptmenü. Bleibt die App nach
dem Klick geöffnet, schlägt der jeweilige Lauf fehl. Beide Läufe waren im aktuellen Export erfolgreich.

Der Test wählt Ort, Seite und Profil über die Oberfläche. Er prüft die
Einweisung, Truppauswahl, Bewegung, Pause, Bauabbruch, Kamerasprung,
Flugplatzbau, Flugzeugstart, Zoom, Auswertung, Neustart und Rückkehr ins
Menü. Auf Leicht bildet er auf beiden Seiten über P einen Pionier in der Kaserne aus.
Er prüft die Haltungsbefehle A, K und L sowie alle drei Schaltflächen.
Der Test baut mit B einen Ballon, wählt ihn an der Hülle und an der
Bodenstation aus, baut ihn wieder ab und bestellt ihn über die Baukarte
an derselben Stelle erneut.

Auf der alliierten Seite in Beaumont-Hamel wird ein beschädigter Ballon
durch Rechtsklick auf die Hülle einem Pionier außerhalb des Radius zugewiesen.
Der Test prüft den Auftrag und den Beginn der Reparatur. Für beide Seiten
und Karten prüft ein separater Flug auf Leicht die Zieländerung nach dem
Start, die automatische Landung, die Auswahl auf dem Vorfeld und den
erneuten Start per Rechtsklick. Das freie Zielfeld trennt die
Landungsprüfung vom Ausgang des Gefechts an der umkämpften Zone.

Anschließend baut er auf beiden Seiten Stacheldraht über W
und löst per Rechtsklick einen Grabeneinsturz aus. Ein Neustart muss
anschließend den intakten Verlauf wiederherstellen. Die Simulation läuft
mit vier Schritten pro Spielsekunde. Die Abnahme kann mehrere Schritte pro Bild ausführen. Die Obergrenzen der Testschleifen
schützen vor hängenden Tests. Ein Gefecht endet ausschließlich durch
den Verlust mindestens eines Hauptquartiers. Im Übungsmodus entfällt dieses Ziel.

| Ort | Spielerseite | Geladenes Profil | Letzter Schritt | Ergebnis |
| --- | --- | --- | ---: | --- |
| Beaumont-Hamel | Alliierte | Leicht | 454 | Sieg |
| Beaumont-Hamel | Alliierte | Normal | 815 | Niederlage |
| Beaumont-Hamel | Alliierte | Schwer | 539 | Niederlage |
| Beaumont-Hamel | Deutsches Reich | Leicht | 507 | Niederlage |
| Beaumont-Hamel | Deutsches Reich | Normal | 622 | Niederlage |
| Beaumont-Hamel | Deutsches Reich | Schwer | 456 | Niederlage |
| Pozières | Alliierte | Leicht | 605 | Sieg |
| Pozières | Alliierte | Normal | 715 | Niederlage |
| Pozières | Alliierte | Schwer | 452 | Niederlage |
| Pozières | Deutsches Reich | Leicht | 873 | Niederlage |
| Pozières | Deutsches Reich | Normal | 810 | Niederlage |
| Pozières | Deutsches Reich | Schwer | 473 | Niederlage |

Die Eingabefolge schickt die drei Starttrupps zu den Zonen, baut einen
Flugplatz und startet einen Doppeldecker. Auf Leicht und Normal kauft sie
danach eine Kaserne und weitere Trupps. Sie schickt die mobilen Einheiten zum gegnerischen
Hauptquartier. Auf Schwer lässt sie den Gegner gegen die bisherige
Aufstellung spielen. Diese unterschiedlichen Abläufe testen die Bedienung
und die möglichen Ausgänge. Die Balance für menschliche Spieler bleibt offen.

## CPU und GPU im Übungsmodus

Im Ausgangsstand zeichnete die App auch bei ruhender Kamera und in der
Pause mehr als 65 Bilder pro Sekunde. Im neuen Export sind es im Spiel
höchstens 60, im Menü und im Übungsmodus mit ruhender Kamera 30, in der
Pause und bei inaktivem Fenster 12. Bei Kamerabewegungen steigt die Grenze
im Übungsmodus sofort auf 60 und sinkt nach 0,6 Sekunden Ruhe wieder.
Die Simulation läuft weiterhin mit vier Schritten pro Spielsekunde.
Godot kann Geländeobjekte und Grabenwände in Abschnitten von 12 × 12
Feldern außerhalb des Bilds ausblenden. Bei ruhenden Markierungen
verwendet die Oberfläche zwischen Änderungen ihre Zeichenbefehle erneut.

Der Lauf mit `--benchmark --uebung` misst je Ansicht nach einer Sekunde
Vorlauf fünf Sekunden bei 2880 × 1800. CPU erfasst die Rechenzeit aller
Threads der App, GPU die von Godot gemeldete Renderzeit des Spielbilds.
Beide Angaben sind Millisekunden pro Sekunde. Verglichen werden der
Ausgangsstand auf den 96 Spalten breiten Karten mit derselben Messung
und der neue Export mit verkürztem Zwischenraum. Am HQ und in der
Pause ist die Kameragröße in beiden Läufen 10.

| Ort | Ansicht | Bilder/s vorher → jetzt | CPU ms/s vorher → jetzt | GPU ms/s vorher → jetzt |
| --- | --- | ---: | ---: | ---: |
| Beaumont-Hamel | Übersicht | 65,6 → 29,7 | 305,8 → 216,7 | 989,9 → 462,3 |
| Beaumont-Hamel | HQ | 66,6 → 30,1 | 315,3 → 200,3 | 988,5 → 373,8 |
| Beaumont-Hamel | Pause | 67,5 → 12,2 | 253,0 → 71,9 | 988,3 → 155,7 |
| Pozières | Übersicht | 65,4 → 29,8 | 299,6 → 209,9 | 990,0 → 468,7 |
| Pozières | HQ | 69,2 → 29,9 | 291,3 → 193,1 | 988,6 → 382,6 |
| Pozières | Pause | 67,4 → 12,2 | 246,1 → 74,0 | 988,0 → 267,9 |

Zur Kontrolle lief die optimierte Fassung auch vor der Kartenkürzung.
Am HQ lagen die GPU-Zeiten bereits bei 375,7 und 386,3 ms/s. Die
Stichproben erlauben keine Aussage zur Temperatur oder Leistungsaufnahme
des MacBooks und erfassen die Auslastung anderer Programme nicht.

## Grafik und Bildzeiten

Der Grafiktest läuft im Release-Export bei 2880 × 1800 ohne Bildratenlimit.
Nach 20 Aufwärmbildern wurden pro Kameragröße 60 Bilder mit pausierter
Simulation gemessen. Die Messung zählt eigene Spielobjekte im sichtbaren
Kartenbereich. Ein Trupp zählt als ein Objekt, auch wenn mehrere Figuren
zu sehen sind. Der Aufbau umfasst
18 eigene Objekte einschließlich aller Baukarten und des Hauptquartiers.
In Pozières besetzt ein Infanterietrupp vor der Messung ein Dorfhaus.
Für die Gesamtansicht mit geöffneter Gruppenliste und Befehlsleiste
beträgt die Kameragröße 63,9 in Beaumont-Hamel und 63,2 in Pozières.
Die Karte bleibt zwischen den Leisten sichtbar.
Die Nahaufnahme mit Kameragröße 2 prüft zusätzlich, dass der ausgewählte
Testtrupp im Bild liegt.

| Ort | Kameragröße | Sichtbar | Median | 95. Perzentil |
| --- | ---: | ---: | ---: | ---: |
| Beaumont-Hamel | 63,9 | 18/18 | 15,69 ms | 15,89 ms |
| Beaumont-Hamel | 10 | 14/18 | 12,56 ms | 12,65 ms |
| Beaumont-Hamel | 5 | 11/18 | 11,57 ms | 11,76 ms |
| Beaumont-Hamel | 2 | 1/18 | 10,71 ms | 10,81 ms |
| Pozières | 63,2 | 18/18 | 16,06 ms | 17,30 ms |
| Pozières | 10 | 15/18 | 12,75 ms | 13,80 ms |
| Pozières | 5 | 11/18 | 12,16 ms | 12,36 ms |
| Pozières | 2 | 1/18 | 10,65 ms | 11,15 ms |

Bei Kameragröße 10 folgte ein Lauf mit aktiver KI und Bewegungsauftrag
für alle acht mobilen Einheiten. Über 180 Bilder nach 20 Aufwärmbildern
lagen Median und 95. Perzentil bei 12,77 und 13,01 ms in Beaumont-Hamel
sowie 12,81 und 13,06 ms in Pozières. Das ist eine kurze Stichprobe.

Beim vorherigen Stand lag im nativen Vollbild bei 3456 × 2168 der
Median in Bewegung bei
17,10 ms für Beaumont-Hamel und 17,20 ms für Pozières. Bei unmittelbar
aufeinanderfolgenden Starts meldete macOS einmal 1280 × 800 für den
Grafiktest in Pozières. Für den Vergleich zählt der separat wiederholte
Lauf mit bestätigten 3456 × 2168. Die Messung
erfasst eine Truppe in Bewegung ohne Serie gleichzeitiger Einschläge.
Der Test mit 38 nachrückenden Trupps läuft ohne Grafik. Bildzeiten
für große Armeen im späten Spiel wurden nicht gemessen.

## Regeltests und Lizenzen

`dotnet run --project Checks -- 1916` prüft unter anderem Sichtgrenzen,
Auswahl, Kartenwechsel, Nachschub, Bauzeiten, Rückbau, Deckung, Abbruch
der Produktion bei Verlust des Flugplatzes, Wiederaufbau, gleichzeitigen
HQ-Verlust und eine ruhige Partie jenseits der alten Zeitgrenze.

Die Grabenprüfungen kontrollieren die Abmessungen, die Erreichbarkeit
eines Ausgangs von jedem Abschnitt, den Einstieg über die Kante und
den Umweg zur Leiter. Sie prüfen alle drei Artillerieklassen auf beiden
Seiten und Karten, automatische Treffer, die Deckungswirkung und die
Trennung des Schadenszustands zwischen Partien. Weitere Prüfungen decken
Bau, Umgehung, Rückbau und Zerstörung von Stacheldraht ab.

Der Test `Fieldcraft` prüft die neuen Bauradien, die Fertigstellung von
Stellungen, den Verlust durch Rückbau oder Zerstörung und den Standortwechsel
eines Pioniers auf beiden Seiten. Er prüft die Freigabe der Baukarten,
die automatische und manuelle Haltung, den Schutz im Granattrichter und
die zusätzlichen zwei Simulationsschritte beim Ausstieg.

Die Ballonprüfungen kontrollieren auf beiden Seiten Bauplatz und Bauzeit,
den genauen Sichtbereich und den Sichtverlust bei Rückbau und Abschuss.
Sie prüfen die zulässigen Einheiten, automatische Treffer, Gruppenbefehle
und den Ausschluss von Flächenschaden am Ballon. Der Pioniertest baut eine
Bodenstation außerhalb des regulären Baugebiets.

`Checks/Airfields.cs` prüft beide Seiten, die einzelnen Flugphasen, den
Rückruf und Neustart, die Warteschleife bei Verlust des Platzes im
Landeanflug, den Wechsel auf einen Ersatzplatz sowie mehrere Maschinen
auf einer Bahn. Hinzu kommen automatische und beauftragte Reparaturen
aller fünf erlaubten Zieltypen, Abbruch, Priorität und die Obergrenze
für zwei Pioniere am selben Ziel. Die Tests für Befestigungen prüfen
Kreuzung, Kurve, Rückbau und eine durch Zerstörung entstandene Lücke.

`Checks/Buildings.cs` prüft die neuen Hausaufträge mit allen neun
kampffähigen Einheitentypen beider Seiten, den Schaden an Nachbarhäusern
und die automatische Rückkehr des Flugzeugs. Weitere Fälle prüfen Pause,
Wegfindung durch die Ruine, automatische Haltung, verminderten Schaden
und die Unterschiede zwischen Truppenausbildung, Neubau und Rückbau.
Der Test prüft auch den Erhalt älterer Ansichten, den Zustand nach
Neustart und den Verlust beider Hauptquartiere in getrennten Partien.

`Checks/Garrison.cs` prüft auf beiden Seiten den Einzug aller vier
Bodentruppentypen, Gruppenauswahl, Pause, Abbruch, Auszug und Neustart.
Weitere Fälle prüfen Sichtgrenzen, gleichzeitige Einzugsbefehle,
den Umweg zur Leiter und die KI. Die Gefechtstests prüfen selbstständiges
Feuer, Schutz in allen vier Gebäudezuständen, den Verbleib nach dem
Verlust eines Ziels, Fassadenschäden,
einen tödlichen Einsturz und den einmaligen Schaden bei direktem und
benachbartem Einschlag.

Alle zwölf Szenarioläufe mit fest vorgegebenen Zielen ergaben bei
Wiederholung denselben Ausgang und Endschritt. In acht zusätzlichen
Partien bauten beide KI-Seiten selbstständig. Alle endeten durch
HQ-Verlust. Auf Schwer zieht die KI den Flugplatzbau nach 45 Sekunden vor,
sofern die Grundversorgung steht. Sie wartet mit dem Kauf schwerer Artillerie,
bis genug Nachschub da ist, und kann davor weitere Trupps bestellen.
Normal und Schwer
können auch einen Ballon beschaffen und Dorfhäuser besetzen. Schwer
gewann je vier von vier Partien gegen Leicht und gegen Normal.
Die längste dieser Partien dauerte 1612 Schritte. Die Obergrenze von
3600 Schritten gilt nur für den automatischen KI-Test.
Das ältere Testfeld für Zonenpunkte läuft weiterhin separat
mit den Startwerten 1916 bis 1925 auf beiden Seiten.

Der Lauf mit `--abnahme` öffnet im Hauptmenü **Lizenzen**. Er prüft die
Hinweise zu Redoubt, IGN, Godot, .NET und ONNX Runtime sowie die beiden
[MPL-Quellcodeverweise](../THIRD_PARTY_NOTICES.md#quellcode-unter-der-mozilla-public-license-20)
für Eigen und die CA-Zertifikate. Die Adressen müssen als sichtbare Links
und als kopierbarer Text vorliegen. Die Prüfung öffnet keinen Browser.
Mit `--aufnahme=…` entsteht zusätzlich `Lizenzen.png`.

Bei einem Versionswechsel die [Drittanbieterhinweise](../THIRD_PARTY_NOTICES.md),
die Quellstände im [Lizenzfenster](../Game/Lobby.cs) und die
[Exportprüfung](../Game/ExportCheck.cs) mit den ausgelieferten Paketen abgleichen.
[`Game/DotnetNotices.txt`](../Game/DotnetNotices.txt) stammt aus LICENSE.TXT und
THIRD-PARTY-NOTICES.TXT des verwendeten Microsoft.NETCore.App.Runtime-Pakets.
