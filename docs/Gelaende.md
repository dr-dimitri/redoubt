# Boden und Vegetation in Redoubt

[Game/Soil.png](../Game/Soil.png) wurde am 13. Dezember 2026 mit dem integrierten ImageGen-Werkzeug für Redoubt erzeugt. Die Datei enthält eine generierte Bodenoberfläche mit 1254 × 1254 Pixeln. Es wurden keine fremden Bilder oder Texturen als Eingabe verwendet. Die Datei wird mit Redoubt unter der [MIT-Lizenz](../LICENSE) weitergegeben.

Die ergänzende [Wiesentextur](../Game/Meadow.png) entstand am 14. Dezember 2026 mit ImageGen aus dem unten dokumentierten Text ohne Bildvorlage. Die Datei enthält 1254 × 1254 Pixel. Beide Texturen, die selbst modellierten Pflanzen und die Vorschaubilder aus dem Spiel werden mit Redoubt unter der [MIT-Lizenz](../LICENSE) weitergegeben.

## Modelle und Oberflächen aus Blender

Für den [Grafikvergleich](Abnahme.md) vom 14. Dezember 2026 entstanden
alle neuen Formen und Texturen im Projekt. Die Python-Skripte
verwenden keine externen Modelle oder Bildvorlagen. Für die Blender-Skripte
gilt die [Lizenzwahl zwischen MIT und GPL ab Version 3](../THIRD_PARTY_NOTICES.md#blender-skripte).
Die [Modelle und Texturen](../Game/Workshop) sowie die Spielaufnahmen des
[Prototyps](screenshots/blender) und des [Ausbaus](screenshots/ausbau)
stehen unter der [MIT-Lizenz](../LICENSE).

* [copse.py](../art/copse.py) erzeugt für
  [Copse.glb](../Game/Workshop/Copse.glb) das niedrige Laubgehölz der
  neuen Übungskarten. Die zehn Triebe behalten ihre Ansatzpunkte über
  alle drei Detailstufen. Es verwendet das vorhandene Rindenmaterial.
  Die [Vorschau von Longueval](../Game/Longueval.png) und die
  [Vorschau von Serre](../Game/Serre.png) stammen aus dem eigenen
  Echtzeitbild ohne Bedienleiste. Modell und Bilder sind eigene
  Arbeiten für Redoubt unter der [MIT-Lizenz](../LICENSE).

  ```sh
  blender -b --factory-startup --python-exit-code 1 --python art/copse.py
  blender -b --factory-startup --python-exit-code 1 --python art/render.py -- Copse
  ```

* [lochnagar.py](../art/lochnagar.py) erzeugt für
  [Lochnagar.glb](../Game/Workshop/Lochnagar.glb) die Kreidebrocken
  und Erdschollen des Großkraters in drei Detailstufen. Alle Stufen
  behalten dieselben großen Bruchstücke. [Rim.gdshader](../Game/Rim.gdshader)
  setzt ihre Unterseiten auf das Geländeraster. Die Mulde und der
  Wall folgen in allen Stufen dem [Profil im Spielkern](../Core/LaBoisselle.cs).
  Modell, Profil und [Vorschau](../Game/LaBoisselle.png) sind eigene
  Arbeiten für Redoubt unter der [MIT-Lizenz](../LICENSE).
* [workshop.py](../art/workshop.py) baut die Kaserne in fünf
  Schadensstufen, einen verformten Sandsack und die Uniformröcke,
  Helme und Gepäckstücke aller vier Bodentrupparten beider Seiten.
  Jedes Modell liegt in drei Detailstufen
  in [Models.glb](../Game/Workshop/Models.glb). Bei einer Kameragröße
  unter 3,8 nutzt Godot die feinen Modelle, ab 10 die einfachsten.
  Die Kleidung folgt den bisherigen Bewegungen der Figuren.
* [effects.py](../art/effects.py) erzeugt für [Effects.glb](../Game/Workshop/Effects.glb)
  drei Detailstufen der Bajonett-Requisite und je vier Explosionsformen
  für Handgranaten, leichte Artillerie, Feldartillerie, schwere Artillerie
  und Flammenwerfer. Jede Form hat zwei Detailstufen mit identischer
  Anordnung der Wolken. Godot wechselt bei Kameragröße 10 zur gröberen
  Form. [Burst.gdshader](../Game/Burst.gdshader) bewegt den Staubring,
  die aufsteigenden Wolken, Erdauswurf, Lichtkern und Funken. Die
  länger sichtbare Rauchwolke folgt weiterhin der Sichtberechnung.
  Das Fluglicht `Tracer` hat eine helle Spitze und einen schmal
  auslaufenden Schweif. Es folgt der Bewegungsrichtung. Bei großem
  Kartenausschnitt wächst das Modell mit der Kameragröße, damit die
  Spitze sichtbar bleibt. [Blast.gdshader](../Game/Blast.gdshader)
  zeichnet einen weichen Lichtschein um die Spitze.
* [scenery.py](../art/scenery.py) erzeugt 114 Varianten in
  [Scenery.glb](../Game/Workshop/Scenery.glb). Dazu gehören das HQ,
  vier Haustypen, die Flugzeughalle, der Grabenunterstand, die
  Waffenfabrik und beide Doppeldecker. Die
  [Flaggen](Somme-1916.md#flaggen-der-hauptquartiere) am HQ und
  an den Kasernen teilen sich das Tuch aus Blender. Die
  [Shaderfunktionen](../Game/Ensign.gdshaderinc) zeichnen die Farben
  und Sterne und bewegen das Tuch im Wind.
* [ordnance.py](../art/ordnance.py) erzeugt die 48 Modelle in
  [Ordnance.glb](../Game/Workshop/Ordnance.glb). Für jedes der acht
  [Waffenvorbilder](Somme-1916.md#mg-und-artillerie-im-juli-1916)
  gibt es eine bemannte und eine zerstörte Fassung in drei Detailstufen.
  Räder und Helme nutzen dieselben Blender-Funktionen wie die übrigen Modelle.
* [works.py](../art/works.py) erzeugt 126 Modelle in
  [Works.glb](../Game/Workshop/Works.glb). Bohlenwege, Wandsegmente
  und Leitern folgen der Mittellinie des Grabens. Beim Einsturz
  ersetzt ein Haufen aus Erde und gebrochenen Brettern die Teile des
  betroffenen Feldes. Für Stacheldraht und Sandsackwälle gibt es je
  16 Verbindungsformen in drei Detailstufen. Hinzu kommen beide
  Beobachtungsballone mit Bodenstation, Trümmer und einzelne Bruchstücke.
* [landscape.py](../art/landscape.py) erzeugt 28 Modelle in
  [Landscape.glb](../Game/Workshop/Landscape.glb). Vier Baumformen
  und drei Varianten des Trichterrandes haben jeweils drei Detailstufen.
  Hinzu kommen drei Höhenraster, ein Stein und drei Pflanzengruppen.
  Alle Formen und Materialien sind eigene Entwürfe. Der beschädigte
  Baumbestand und einzelne belaubte Bäume in Pozières folgen den
  [Kartenbeschreibungen](Somme-1916.md). Die Anordnung einzelner Äste,
  Erdbrocken und Pfützen ist gestalterisch gewählt.
* [bake.py](../art/bake.py) erzeugt Reliefs und überträgt sie mit
  Cycles auf flache Texturen. [Timber](../Game/Workshop/Timber.png)
  liefert Holzmaserung für die Baracke. [Planks](../Game/Workshop/Planks.png)
  zeigt ausgewaschene Fasern und Risse an den Grabenwänden, Laufbrettern
  und Leitern. [Loam](../Game/Workshop/Loam.png)
  modelliert die Oberfläche der Erde. [Sward](../Game/Workshop/Sward.png)
  gibt dem liegenden Gras Struktur, [Bark](../Game/Workshop/Bark.png)
  bildet die Furchen in der Rinde ab. Alle fünf haben 1024 × 1024 Pixel.
  [Linen](../Game/Workshop/Linen.png) ergänzt Gewebestruktur auf
  Sandsäcken und Kleidung mit 512 × 512 Pixeln. Rot und Grün speichern
  die beiden seitlichen Komponenten der Normalen, Blau die Höhe.
  Die Bilder enthalten keine feste Beleuchtung. Godot berechnet Licht,
  Feuchtigkeit und Schatten für die aktuelle Ansicht.

## Vom Höhenfeld zum Spielbild

[Relief.cs](../Core/Relief.cs) interpoliert die [Höhenprofile des IGN](Hoehenprofile.md).
Die Grundfläche trägt das Bauraster und die Sichtmaske. Die Kamera
berücksichtigt beim Drehen die Höhe über und unter dem Kartenmittelpunkt.
Für Marschbefehle schneidet der Mausstrahl die verfeinerte Oberfläche mit
Trichtern, Gräben und der Y-Schlucht. Ein Klick direkt auf eine projizierte
Feldmitte trifft diese auch hinter einer Böschung. Für Bauaufträge
entscheidet die sichtbare Rasterfläche.

[Landscape.cs](../Game/Landscape.cs) erzeugt das Gelände mit acht Unterteilungen pro Achse und Spielfeld. Das Höhenfeld stützt auch Trupps und Markierungen. Eine gemeinsame Verteilung bestimmt, wo Wiesentextur, Halme und Fruchtstände erscheinen. Der Shader [Ground.gdshader](../Game/Ground.gdshader) mischt je zwei unterschiedlich gedrehte und skalierte Ausschnitte. Mipmaps und anisotrope Filterung reduzieren das Flimmern in der schrägen Ansicht. Fahrspuren, Auswurf, feuchte und trockene Trichter setzen sich von den Flächen dazwischen ab.

Das Gelände besteht aus Kacheln mit höchstens 12 × 12 Spielfeldern. So kann Godot beim Heranzoomen ganze Abschnitte außerhalb des Bildes auslassen. Benachbarte Kacheln lesen Höhe und Oberflächennormale am gemeinsamen Rand aus demselben Höhenfeld. Die Dreiecke verlaufen entlang derselben Diagonale, die auch `FloorAt` für die Position der Figuren verwendet.

Die Farbkanäle der Geländepunkte halten in der Reihenfolge RGBA Weg, aufgewühlten Boden, Wasser und Bewuchs fest. Die UV-Koordinaten speichern den Abstand zur nächsten Straßenachse und die Stärke des Aushubs. Damit folgen die Fahrspuren auch auf den Nebenstraßen dem Gelände.

[TerrainModels.cs](../Game/TerrainModels.cs) liest die drei Mulden als
Raster mit je 33 × 33 Punkten aus Blender. Die Höhe beschreibt die Form
relativ zur Trichtertiefe im Spielkern. Rot, Grün und Blau markieren
Schlamm, Auswurf und Wasser. Lage, Drehung und Größe jedes Trichters
bestimmen zugleich die Verteilung der Erdbrocken am Rand.
[Rim.gdshader](../Game/Rim.gdshader) legt diese auf dieselben
Bodendreiecke, auf denen die Trupps stehen. So liegen die Ränder auch
bei benachbarten Trichtern am Hang auf. Die Höhenprofile, Feldmitten,
Deckung und Ausstiegszeiten bleiben erhalten.

[Scars.cs](../Game/Scars.cs) schreibt Spuren in eine Textur mit acht Bildpunkten pro Feld und Achse. Rot steht für beobachtete Einschläge. Im grünen Kanal summieren sich die Schritte der Trupps. Wiederholte Märsche treten das Gras nieder und legen den Boden frei. Ein Wegstück erscheint nur, wenn der Spieler denselben Trupp in zwei unmittelbar aufeinanderfolgenden Schritten sehen konnte. Dadurch hinterlässt ein im Nebel verschwundener Trupp keinen verräterischen Weg bis zu seinem nächsten Auftauchen. Beim Neustart verschwinden alle Spuren. Sie verleihen keine Deckung.

Gras und Figuren teilen sich den Zentimetermaßstab
`Troops.Centimetre`. Als Obergrenzen für die Darstellung gelten 20 cm
für Halme und 28 cm für einzelne Ähren. An Böschungen wachsen die
Büschel kürzer. An steilen Kanten lässt das Spiel sie weg.
[Meadow.gdshader](../Game/Meadow.gdshader) bewegt die Spitzen seitlich
im Wind. Bei Zoom 2 und 5 besteht jedes Büschel aus 14 Halmen.
Zwischen 5,5 und 10 schrumpfen neun Halme und die Ähren bis auf ihren
Ursprung. Die übrigen fünf folgen zwischen 13,75 und 25. Erst am Ende
dieser Übergänge blendet Godot die ganze Gruppe aus. Das Flächenmuster
bleibt sichtbar.

Für Erde, Staub und Rauch erzeugt das Spiel pro Karte ein gemeinsames Raster mit 512 × 512 Zufallswerten. [Grain.gdshaderinc](../Game/Grain.gdshaderinc) interpoliert die vier Nachbarwerte über den Texturfilter. Das Zufallsraster hat den festen Startwert 1916. Für Bäume und Trichter leitet das Spiel separate Startwerte aus den Feldkoordinaten ab. Damit bleiben ihre Formen beim Wechsel der Spielart erhalten. Für die breiteren Muster der Straßen, Erdflächen und Wolkenschatten genügen die Geländepunkte als Stützstellen.

[Explosions.cs](../Game/Explosions.cs) blendet bei Rauch zwischen Zoom 6 und 10 drei der elf überlagerten Schichten aus, zwischen 14 und 20 zwei weitere. Sechs Schichten bleiben in allen Ansichten sichtbar. Kleine Erdklumpen schrumpfen zwischen 14 und 22. Die Sichtprüfung im Spielkern verwendet über alle Detailstufen denselben Radius und dieselbe Dauer.

Unter den undurchsichtigen Bedienleisten spart der Bodenshader die Materialberechnung aus. Er lässt sechs logische Bildpunkte Abstand zur sichtbaren Fläche. Die Geometrie und die Tiefenwerte bleiben erhalten. Klappt man die Liste ein, wird der frei werdende Streifen wieder vollständig gezeichnet. Ohne Bedienleiste und in der Ansicht nach Spielende gilt das für das ganze Bild.

Ab vier Millionen Bildpunkten nutzt die 3D-Ansicht FXAA und eine niedrigere Stufe der Umgebungsverdeckung mit einem Glättungsdurchgang. Kleinere Fenster nutzen weiterhin zweifaches MSAA und zwei Durchgänge. Maßgeblich ist die Fenstergröße. Beim Zoomen bleibt die Einstellung konstant. Alle Stufen rendern die volle Bildfläche. Die Bedienoberfläche liegt über dem 3D-Bild und behält ihre eigene Skalierung.

Die zwei Beleuchtungen, vorbeiziehende Wolkenschatten, Wind und Bodennässe sind gestalterische Entscheidungen. [Weather.gdshaderinc](../Game/Weather.gdshaderinc) berechnet die Wolkenschatten aus den Weltkoordinaten. Boden, Bäume, Gräben, Gebäude und Trupps werden unter derselben Wolke gemeinsam dunkler. Die Rindenstruktur in [Bark.gdshader](../Game/Bark.gdshader) folgt der Biegung der Äste. Bruchflächen und Blätter erhalten eigene Farben.

In der Kartenübersicht blendet [`DrawFog`](../Game/Hud.cs) das Gelände jenseits der bespielbaren Fläche in den Hintergrund aus. Bei Änderungen an Kontrast, Sättigung oder Hintergrundfarbe in [Main.cs](../Game/Main.cs) die Randfarbe der Sichtmaske erneut mit dem gerenderten Hintergrund abgleichen. Die Sichtprüfung auf den Spielfeldern bleibt davon unabhängig.

Für den helleren Aushub in Pozières war die [Beschreibung der Luftaufnahme J00275, Australian War Memorial](https://www.awm.gov.au/collection/C1756) ausschlaggebend. Das Foto diente ausschließlich als Quelle für die Interpretation. Die Datenlage und die Abweichungen sind im [Schlachtdossier](Somme-1916.md) festgehalten.

## Eigene Vorschaubilder

Die [38 Bilder für die Bedienleisten](../Game/Workshop/Units.png) entstehen
mit Godot aus den eigenen [Modellen](../Game/Workshop), den
[Figuren](../Game/FigureMesh.cs) und der [Gesichtstextur](Gesichter.md).
Das [Renderskript](../art/RenderUnitPictures.cs) verwendet dieselben
Materialien und Flaggen wie die Spielwelt. Die Bilder stehen unter der
[MIT-Lizenz](../LICENSE). Der [Leitfaden](Erweiterungen.md#bilder-für-die-bedienleisten)
beschreibt, wie sie sich neu rendern lassen.

Die [Vergleichsbilder zum Vollbild](screenshots/vollbild) sind verkleinerte Aufnahmen der eigenen macOS-App vom 14. Dezember 2026. Sie zeigen in beiden Ständen das Gelände aus den [Höhenprofilen](Hoehenprofile.md). Die Bilder unterliegen der MIT-Lizenz dieses Projekts. Die Quellenangabe für die abgeleiteten Geländedaten gilt auch hier.

Der [Wegvergleich im Übungsheft](Wegvergleich.png) ist eine eigene,
unveränderte Aufnahme der macOS-App vom 15. Dezember 2026 bei
1024 × 640 Pixeln. `--spiele --klein --aufnahme=…` erzeugt sie als
`umweg-Blue-Start.png`. Für die Aufnahme gilt die MIT-Lizenz dieses Projekts.

Die folgenden Bilder sind eigene, unveränderte Aufnahmen der macOS-App
bei 1024 × 640 Pixeln. Sie stehen unter der MIT-Lizenz dieses Projekts.

| Aufnahme | Datum | Prüflauf mit `--klein --aufnahme=…` | Dateiname im Prüflauf |
| --- | --- | --- | --- |
| [Grabenherrschaft](Grabenherrschaft.png) | 18. Dezember 2026 | `--abnahme` | `Pozières-Einnahme.png` |
| [Kaserne und Warteschlange](screenshots/spiel/kaserne.png) | 18. Dezember 2026 | `--abnahme` | `Beaumont-Hamel-Kaserne.png` |
| [Laufende Produktion](screenshots/spiel/produktion.png) | 18. Dezember 2026 | `--abnahme` | `Beaumont-Hamel-Produktion.png` |
| [Waffenfabrik bei fehlendem Nachschub](screenshots/spiel/waffenfabrik.png) | 18. Dezember 2026 | `--abnahme` | `Beaumont-Hamel-Waffenfabrik.png` |
| [Befehlsliste vor der Änderung](Infanterie-vorher.png) | 14. Dezember 2026 | `--abnahme` | `Beaumont-Hamel-Grabenauswahl.png` |
| [Befehlsliste nach der Änderung](Infanterie-nachher.png) | 15. Dezember 2026 | `--abnahme` | `Beaumont-Hamel-Grabenauswahl.png` |
| [Befehlsleiste mit gemischter Auswahl](screenshots/spiel/befehlsleiste.png) | 17. Dezember 2026 | `--abnahme` | `Sperrfeuer-Aktiv.png` |
| [Spezialfähigkeiten eines ganzen Zugs](screenshots/spiel/spezialfaehigkeiten.png) | 17. Dezember 2026 | `--abnahme` | `Spezialfähigkeiten-Beaumont-Hamel.png` |
| [Feldartillerie wartet auf Munition](screenshots/spiel/feuerpause.png) | 17. Dezember 2026 | `--abnahme` | `Pozières-Feuerpause.png` |
| [Mauszeiger beim Versorgen](screenshots/spiel/versorgen.png) | 17. Dezember 2026 | `--spiele` | `sanitaetsdienst-Blue-Versorgen.png` |
| [Zugauswahl in Serre](Serre-Auswahl.png) | 18. Dezember 2026 | `--spiele` | `infanteriemassenangriff-Blue-Zug.png` |
| [Sprungwechsel in Serre](screenshots/spiel/ueberschlagend.png) | 18. Dezember 2026 | `--spiele` | `sprungwechsel-Blue-Beginn.png` |
| [Spielauswahl](screenshots/spiel/spielauswahl.png) | 16. Dezember 2026 | `--sommetest` | `Start.png` |
| [Tonregler](screenshots/spiel/ton.png) | 16. Dezember 2026 | `--sommetest` | `Ton.png` |
| [Taktische Karte](screenshots/spiel/taktische-karte.png) | 17. Dezember 2026 | `--sommetest` | `Karte.png` |
| [Zwei Abschnitte](screenshots/spiel/zwei-abschnitte.png) | 18. Dezember 2026 | `--bedienung` | `Unterwegs-Blue.png` |
| [La Boisselle](screenshots/spiel/la-boisselle.png) | 15. Dezember 2026 | `--la-boisselle` | `LaBoisselle-Blue-10.png` |
| [Longueval](screenshots/spiel/longueval.png) | 15. Dezember 2026 | `--spiele` | `sanitaetsdienst-Blue-Spiel.png` |
| [Serre](screenshots/spiel/serre.png) | 17. Dezember 2026 | `--spiele` | `infanteriemassenangriff-Gold-Großgefecht.png` |
| [Wettlauf um 300](screenshots/spiel/wettlauf.png) | 15. Dezember 2026 | `--spiele` | `wettlauf-Blue-Ende.png` |

Die drei JPEGs in [der Spielgalerie](screenshots/spiel) entstanden am
15. Dezember 2026 mit Godot 4.8 .NET und Metal. Für die eigenen Aufnahmen
gilt die MIT-Lizenz des Projekts. Die [Quellenangabe für die Höhenraster](Hoehenprofile.md#messwerte-und-rechte)
gilt auch hier. [Beaumont-Hamel](screenshots/spiel/beaumont-hamel.jpg)
und [Pozières](screenshots/spiel/pozieres.jpg) zeigen die Grabenherrschaft
ohne Bedienleiste. Die [Aufnahmefunktion](../Game/FrontCheck.cs) im
macOS-Export lieferte mit `--benchmark --front --grabenfilm --aufnahme=…`
und `--zuege` das Bild `Front-0084.jpg`, mit `--pozieres` anstelle von
`--zuege` das Bild `Front-0226.jpg`.

Für das [Titelbild](screenshots/spiel/redoubt.jpg) folgte die Kamera
in einer separaten Projektkopie dem alliierten Doppeldecker über
Beaumont-Hamel. Die Flugszene nutzt die Simulation aus der
[Flugprüfung](../Game/AirCheck.cs). Der Schriftzug, die drei Zielrauten
und die Höhenlinien sind für die README gestaltet. Das Bild verwendet
die Schrift des [Hauptmenüs](../Game/Lobby.cs) und greift dessen Farben auf.

Godot rendert die Menübilder mit derselben Kamera, denselben Materialien und derselben Geometrie wie in einer Partie. `--benchmark --macbook --kompakt --aufnahme=…` erzeugt die Ansicht für Beaumont-Hamel. Mit `--pozieres` wechselt der Ort, mit `--graeben` die Variante. Die [Kartenprüfung](../Game/LaBoisselleCheck.cs) erzeugt mit `--la-boisselle --aufnahme=…` im Vollbild `LaBoisselle.png`. [Benchmark.cs](../Game/Benchmark.cs) schneidet die Ansichten für das Menü auf bis zu 1524 × 450 Pixel zu. `--uebungskarten --aufnahme=…` erzeugt entsprechend `Longueval.png` und `Serre.png`. Alle sieben Dateien liegen unter `Game`.

## Prompt für Meadow.png

```text
Square, seamless tileable, high-resolution PBR diffuse albedo texture for a historical 3D game. True orthographic top-down photographic scan of approximately three by three metres of a worn northern French summer meadow, full bleed. Dense small patches of tangled slender field grass, flattened hay, short bent stems, small clover and narrow weeds in muted olive, sage, and dry flax, interwoven with 20 percent exposed dark brown loamy earth and occasional tiny pale chalk chips. Mixed natural blades of living and dry grass, irregular weathered tufts, intricate realistic microdetail across the entire frame. Flat cross-polarized overcast illumination, even average lightness at all edges, no cast shadows. Seamless borders. No large focal objects, no patterns, no large rocks, no people, no equipment, no flowers, no trees, no horizon, no lettering or graphics.
```

## Prompt für Soil.png

```text
Square seamless tileable PBR terrain texture, high resolution, realistic muddy European field churned up by days of wet weather and foot traffic. This is a material scan for a historical 3D game. Perfect orthographic overhead view of an approximately four-metre patch of ground. Flat diffuse cross-polarized overcast illumination without directional light or cast shadows. Surface albedo only. Dark warm umber and cool desaturated grey loam with moist compacted clay, small clumps of chalk, ochre gritty soil, scattered broken stems, shallow impressions in the dirt, fine splintered twigs, patches of flattened dull olive and straw-coloured grass at most 18 percent of surface. Very rich intricate detail on several scales with gentle irregular variations, no isolated focal point, no strong contrast changes at the edges. Fills the whole frame edge to edge, tileable on both axes with continuous borders. No recognizable objects, no people, no equipment, no buildings, no horizon, no path or regular pattern, no large craters, no water pools, no lettering. Photographic natural tones.
```
