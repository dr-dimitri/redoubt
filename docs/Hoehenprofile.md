# Die Höhenprofile der beiden Somme-Karten

Das Spiel zeigt Beaumont-Hamel am Vormittag des 1. Juli 1916 und Pozières
am 23. Juli 1916. Zeitgenössische Karten, Fotos und Geländeberichte bestimmen
die Lage und Form der Ausschnitte. Das französische IGN liefert **heutige
Bodenhöhen**. Für 1916 fehlen flächendeckende, taggenaue Höhenmessungen.
Die Spielfelder sind daher Rekonstruktionen.

## Messwerte und Rechte

Die beiden Raster in [Core/Relief.cs](../Core/Relief.cs) enthalten je
55 Höhen in Metern aus **© IGN, RGE ALTI®**. Laut
[Datensatzbeschreibung des IGN](https://www.data.gouv.fr/datasets/rge-alti-r)
werden unterschiedliche Erhebungen kombiniert. Die Fortführung endete
2024, der Katalogeintrag hat den Stand 1. Oktober 2026. Abfrage am
14. Dezember 2026 über die [Géoplateforme, Requête GET](https://cartes.gouv.fr/aide/fr/guides-utilisateur/utiliser-les-services-de-la-geoplateforme/calcul-altimetrique/),
Ressource `ign_rge_alti_wld`, Parameter `measures=true`. Alle 110 Antworten
nennen „RGE Alti IGN“. Das Messjahr der einzelnen Punkte und ein einheitlicher
Genauigkeitswert fehlen. Die Nachkommastellen geben die Antwort des Dienstes wieder.

Die [Licence Ouverte 2.0 von Etalab](https://github.com/etalab/licence-ouverte/blob/master/open-licence.txt)
erlaubt Bearbeitung, kommerzielle Nutzung und Weitergabe mit Quellenangabe
und Aktualisierungsdatum. Die Zahlenraster und die Tabellen unten unterliegen
dieser Lizenz. Die Namensnennung steht auch im Lizenzfenster des Exports.
Die Interpolation, Modellierung und Spielgrafik sind Eigenentwicklungen
unter der [Projektlizenz](../LICENSE). Die historischen Karten und Fotos
dienten der Recherche. Keine Archivabbildung ist Teil der Spieldateien.

## Ausschnitte und Profilachsen

Die vier Randpunkte beziehen sich auf die **Mittelpunkte der äußeren Felder**.
Die X-Achse läuft zum rechten Kartenrand, die zweite Achse zur unteren
Kartenkante. Beide Raster sind gegenüber geografisch Nord gedreht. Angaben
in WGS84, jeweils Länge Ost und Breite Nord, in Dezimalgrad.

| Ort | Links oben | Rechts oben | Links unten | Rechts unten |
| --- | --- | --- | --- | --- |
| Beaumont-Hamel | 2,643350 / 50,072300 | 2,650250 / 50,079600 | 2,647650 / 50,070600 | 2,654550 / 50,077900 |
| Pozières | 2,713650 / 50,040180 | 2,736450 / 50,045400 | 2,716750 / 50,034580 | 2,739550 / 50,039800 |

Die Profile sind **fünf parallele Schnitte je Ort**. Für Spalte `i = 0…10`
und Zeile `j = 0…4` gilt `u = i/10`, `v = j/4`. Die Koordinate ergibt
sich aus dem linken oberen Punkt plus `u` mal dem Vektor nach rechts oben
und `v` mal dem Vektor nach links unten. Auf dem Spielfeld entspricht
das `x = u · (Breite − 1)` und `y = v · 31`. Die Links der folgenden
Tabellen fragen jeweils alle elf Punkte eines Schnitts beim IGN ab.
Die Tabellen zeigen jeden zweiten Punkt. In der Mitte liegen die Werte
bei `y = 15,5`, zwischen den beiden mittleren Feldreihen.

## Beaumont-Hamel · 1. Juli 1916

**Lage.** Der Ausschnitt reicht vom Rücken bei St. John’s Road über das
offene Gelände bis zur Gabel der Y-Schlucht. Das Dorf bleibt außerhalb.
Der [heutige Gedenkort](https://legionnl.com/about-us/) dient zur
Orientierung. Das [Regimentsmuseum, Absätze zur Topografie und zum
Vormarsch am 1. Juli](https://rnfldrmuseum.ca/history/regimental-history/first-world-war-1914-1918/beaumont-hamel-july-1-1916/)
beschreibt die Kuppe, den Abstieg und eine örtlich unterschiedlich tiefe
Schlucht. [Veterans Affairs Canada, erster Absatz, Stand 11. März 2026](https://veterans.gc.ca/en/remembrance/memorials/overseas/y-ravine-cemetery)
ordnet die beiden kurzen Arme dem Westende der überwiegend ostwärts verlaufenden
Schlucht zu. Das Spiel dreht die Gabel und verbreitert die Arme für die Draufsicht.

| Profil in m | 0 % | 20 % | 40 % | 60 % | 80 % | 100 % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| [Oberer Rand](https://data.geopf.fr/altimetrie/1.0/calcul/alti/rest/elevation.json?resource=ign_rge_alti_wld&lon=2.643350%7C2.644040%7C2.644730%7C2.645420%7C2.646110%7C2.646800%7C2.647490%7C2.648180%7C2.648870%7C2.649560%7C2.650250&lat=50.072300%7C50.073030%7C50.073760%7C50.074490%7C50.075220%7C50.075950%7C50.076680%7C50.077410%7C50.078140%7C50.078870%7C50.079600&measures=true) | 134,73 | 139,56 | 143,40 | 140,30 | 133,57 | 133,94 |
| [Mitte](https://data.geopf.fr/altimetrie/1.0/calcul/alti/rest/elevation.json?resource=ign_rge_alti_wld&lon=2.645500%7C2.646190%7C2.646880%7C2.647570%7C2.648260%7C2.648950%7C2.649640%7C2.650330%7C2.651020%7C2.651710%7C2.652400&lat=50.071450%7C50.072180%7C50.072910%7C50.073640%7C50.074370%7C50.075100%7C50.075830%7C50.076560%7C50.077290%7C50.078020%7C50.078750&measures=true) | 134,16 | 139,65 | 141,80 | 134,90 | 131,71 | 123,61 |
| [Unterer Rand](https://data.geopf.fr/altimetrie/1.0/calcul/alti/rest/elevation.json?resource=ign_rge_alti_wld&lon=2.647650%7C2.648340%7C2.649030%7C2.649720%7C2.650410%7C2.651100%7C2.651790%7C2.652480%7C2.653170%7C2.653860%7C2.654550&lat=50.070600%7C50.071330%7C50.072060%7C50.072790%7C50.073520%7C50.074250%7C50.074980%7C50.075710%7C50.076440%7C50.077170%7C50.077900&measures=true) | 134,94 | 139,93 | 139,44 | 126,21 | 123,00 | 114,60 |

**Abgleich.** [Doyle und Bennett, *The Geographical Journal* 163 (1997),
S. 20–21, Abb. 9](https://www.jstor.org/stable/3059682) untersuchen
mehrere Stände der Karte 1:10.000. Für den 7. Februar 1916 beschreiben
sie die britische Linie überwiegend zwischen 130 und 140 m und die
deutsche tiefer bei etwa 120 bis 130 m. Die mittlere Reihe zeigt dieselbe
Abfolge. Die nördlicher gelegene obere Reihe bleibt weiter oben. Die
spätere [Karte vom 14. Oktober, AWM LIB100005789](https://www.awm.gov.au/collection/LIB100005789)
erlaubt keine genaue Rückdatierung der Feldbefestigungen.

**Maßstab und Lücken.** Rund 950 × 361 m verteilen sich auf 77 × 31
Feldabstände. Die Basishöhe in Spieleinheiten ist `(Meter − 115) · 0,105`.
Entlang der X-Achse sind die Höhen etwa 1,30-fach überhöht, quer dazu 1,22-fach.
Ein Messpunkt etwa alle 95 bzw. 90 m löst keine schmalen Einschnitte
auf. Die Y-Form folgt deshalb zusätzlich dem vorhandenen Spielraster.
Eine weiche Böschung senkt den Boden dort um bis zu 0,48 Spieleinheiten.
Dieser örtliche Zusatz ist eine gestalterische Annäherung. Das moderne
Geländemodell kann Teile der Senke bereits enthalten. Aus der sichtbaren
Tiefe lassen sich keine historischen Meterwerte ablesen.

## Pozières · 23. Juli 1916

**Lage.** Die Straße von Albert durch den Ort bis zum Anstieg in Richtung
des Mühlenstandorts bestimmt den Ausschnitt. Auf dem
[Sammelblatt AWM2023.10.21, Karte 38 oben links](https://www.awm.gov.au/collection/C3416751)
sind am Morgen des 23. Juli die schräge Durchgangsstraße, der Ort
und der Friedhof zu erkennen. Die drei anderen Teilkarten zeigen
die Folgetage. Die [Luftaufnahme J00275, 23. Juni 1916, Beschreibung](https://www.awm.gov.au/collection/C1756)
zeigt die Dorfstruktur vor dem Juli-Beschuss und helle Kreidespuren.
Das [australische Department of Veterans’ Affairs, Abschnitte zum
Geländerücken und zum Standort](https://www.dva.gov.au/recognition-and-commemoration/memorials/memorials-europe/france/1st-division-memorial-pozieres)
unterscheidet den vorderen Hang vom später erreichten Höhenbereich bei
der Mühle. Dessen Lage im Bild sagt nichts über seinen Besitz am 23. Juli aus.

| Profil in m | 0 % | 20 % | 40 % | 60 % | 80 % | 100 % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| [Oberer Rand](https://data.geopf.fr/altimetrie/1.0/calcul/alti/rest/elevation.json?resource=ign_rge_alti_wld&lon=2.713650%7C2.715930%7C2.718210%7C2.720490%7C2.722770%7C2.725050%7C2.727330%7C2.729610%7C2.731890%7C2.734170%7C2.736450&lat=50.040180%7C50.040702%7C50.041224%7C50.041746%7C50.042268%7C50.042790%7C50.043312%7C50.043834%7C50.044356%7C50.044878%7C50.045400&measures=true) | 135,55 | 142,90 | 148,91 | 153,75 | 157,26 | 159,52 |
| [Mitte](https://data.geopf.fr/altimetrie/1.0/calcul/alti/rest/elevation.json?resource=ign_rge_alti_wld&lon=2.715200%7C2.717480%7C2.719760%7C2.722040%7C2.724320%7C2.726600%7C2.728880%7C2.731160%7C2.733440%7C2.735720%7C2.738000&lat=50.037380%7C50.037902%7C50.038424%7C50.038946%7C50.039468%7C50.039990%7C50.040512%7C50.041034%7C50.041556%7C50.042078%7C50.042600&measures=true) | 141,78 | 149,64 | 150,10 | 150,98 | 154,26 | 158,49 |
| [Unterer Rand](https://data.geopf.fr/altimetrie/1.0/calcul/alti/rest/elevation.json?resource=ign_rge_alti_wld&lon=2.716750%7C2.719030%7C2.721310%7C2.723590%7C2.725870%7C2.728150%7C2.730430%7C2.732710%7C2.734990%7C2.737270%7C2.739550&lat=50.034580%7C50.035102%7C50.035624%7C50.036146%7C50.036668%7C50.037190%7C50.037712%7C50.038234%7C50.038756%7C50.039278%7C50.039800&measures=true) | 142,91 | 145,83 | 143,90 | 146,48 | 150,03 | 153,32 |

**Maßstab und Lücken.** Rund 1.733 × 661 m verteilen sich auf 75 × 31
Feldabstände. Die Basishöhe ist `(Meter − 135) · 0,11`. Die Überhöhung beträgt
entlang der X-Achse rund 2,54 und quer dazu 2,35. Dadurch ist der
Anstieg bei mittlerem Zoom sichtbar.
Im unteren Profil bleibt die flache Mulde vor dem erneuten Anstieg
erhalten. Die Stichprobenabstände von etwa 173 bzw. 165 m lassen keine
Aussagen über einzelne Keller, Böschungen oder Gebäudeschäden zu.
Straßenknicke, Hausplätze und Übergänge bleiben spielerisch verdichtet.

## Zwischen den Messpunkten

Die kubische Hermite-Interpolation verläuft erst längs, dann quer zu
den Profilen. An lokalen Extrempunkten ist die Steigung null. Am Rand
wird die Höhe fortgesetzt. Die Berechnung braucht keine Netzverbindung.
Die [Geländedarstellung](Gelaende.md) ergänzt Fahrspuren, Mulden und
Gräben auf dieser Fläche. Dunklere Tiefen und hellere Kuppen helfen bei
der Orientierung. Diese Farbgebung ist eine gestalterische Entscheidung.

Beide Spielmodi verwenden je Ort dasselbe Raster. Die Verkürzung des
Niemandslands am 14. Dezember lässt die Randkoordinaten und die
Messpunkte unverändert. Das Profil verteilt sich auf weniger Spalten.
Die Zielgräben rücken mit dem Mittelteil der Karte nach links.
Das Relief ändert weder Gehzeiten noch Sicht, Reichweiten oder Wertung.
