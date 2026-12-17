# Metal-Versuche für Redoubt

Der normale [macOS-Export](../README.md#eigene-app-exportieren) bleibt
universell für Apple Silicon und Intel. Er enthält die Änderungen an der
Oberfläche aus [#104](https://github.com/dr-dimitri/redoubt/issues/104)
und rendert die Welt mit einem [SubViewport](../Game/FieldViewport.cs).
Dafür genügt das offizielle Godot 4.8 .NET. Zum Vergleich mit der
bisherigen Fensterkamera dient `--vollbild-3d`.

Die Versuche am Renderer lassen sich einzeln auf einem Mac mit Apple Silicon
zuschalten. Der [Godot-Fork](https://github.com/dr-dimitri/godot/commit/f29f973b37ea2c546b74594d625f88e01b3dce4d)
basiert auf `4.8-stable` (`6b1d9928d`). Alle drei Optionen sind im Fork
standardmäßig aus. Sobald eine davon aktiv ist, verwendet Redoubt
die ursprüngliche Fensterkamera, damit die Versuche dieselbe
Ausgangsfläche behalten. Die [Abnahme](Abnahme.md) trennt die Ergebnisse der
offiziellen App von denen des Forks.

## Zweiten Export bauen

Vorausgesetzt sind die [Werkzeuge für Redoubt](../README.md#eigene-app-exportieren),
die Command Line Tools für macOS und ein bereits importiertes Projekt.
Der Versuch verwendet denselben Spielcode, dieselben GodotSharp-Bibliotheken,
dieselben Ressourcen und dieselben Berechtigungen. Die folgenden Befehle
erzeugen aus dem Projektverzeichnis eine Kopie mit eigenem ARM64-Template
in einem neuen Ordner. Der offizielle Export bleibt zur Kontrolle erhalten.

```sh
python3 build.py macos
out="$(mktemp -d "$PWD/build/metal.XXXXXX")"
python3 -m venv "$out/venv"
"$out/venv/bin/pip" install 'scons==4.11.1'
git clone --branch codex/redoubt-metal-48 --depth 2 https://github.com/dr-dimitri/godot.git "$out/godot"
git -C "$out/godot" switch --detach f29f973b37ea2c546b74594d625f88e01b3dce4d
(
  cd "$out/godot" &&
  "$out/venv/bin/scons" platform=macos target=template_release arch=arm64 \
    module_mono_enabled=yes metal=yes vulkan=no opengl3=no angle=no \
    accesskit=no lto=none optimize=speed -j10
)
bundle="$out/Redoubt.app"
cp -cR build/Redoubt.app "$bundle"
codesign -d --entitlements - --xml "$bundle" > "$out/rights.plist"
cp "$out/godot/bin/godot.macos.template_release.arm64.mono" "$bundle/Contents/MacOS/Redoubt"
codesign --force --sign - --entitlements "$out/rights.plist" "$bundle"
codesign --verify --deep --strict "$bundle"
app="$bundle/Contents/MacOS/Redoubt"
"$app" --fullscreen -- --scissor --kompakt-ao --join-outlines
```

Für den unveränderten Eigenbau beim Checkout den Elterncommit `6b1d9928d`
verwenden. Bei der Abnahme kostete der erste Build mit zehn parallelen
Aufträgen auf dem M2 Pro rund 150 Sekunden. Hinzu kommen Download, der
reguläre Export und das erneute Signieren. Die lokale Ad-hoc-Signatur dient
zum Testen. Für eine Veröffentlichung wären auch ein Intel-Template,
Signierung, Prüfung beider Architekturen und Pflege bei jedem Engine-Wechsel
erforderlich.

## Was sich am Rendern ändert

- [#98](https://github.com/dr-dimitri/redoubt/issues/98) mit `--scissor`.
  [FrameOptions.cs](../Game/FrameOptions.cs) übergibt den sichtbaren
  Feldausschnitt vor jedem opaken Durchgang.
  Die Suche entlang einer Kante in Godots [FXAA-Shader](https://github.com/dr-dimitri/godot/blob/6b1d9928daae3867beddb1110a99468b4b09cf34/servers/rendering/renderer_rd/shaders/effects/tonemap.glsl#L752-L790)
  liest bis zu 18,5 physische Pixel über den Rand hinaus. Mit Filterung und
  Rundung bleiben 21 Pixel Reserve. In der Testszene beginnt der Ausschnitt
  bei Pixel (344, 107) und misst 3112 × 1812 Pixel. Eingeklappt bleibt die volle Breite. Nur der opake
  Farbdurchgang mit Tiefenvorlauf erhält diese Grenze. Kamera, Projektion,
  Tiefen, Normalen, Schatten, transparente Effekte und FXAA bleiben erhalten.
  Pause, taktische Karte, Schlachtfeldansicht, unsichtbare Leisten,
  Größenwechsel und ungültige Grenzen führen zur vollen Fläche.
- [#101](https://github.com/dr-dimitri/redoubt/issues/101) mit `--kompakt-ao`.
  Nur SSAO Low in halber Größe mittelt vier bereits weichgezeichnete
  Schichten an ihren Texelzentren. Die abschließende lineare Abtastung mit
  begrenzten Randkoordinaten übernimmt Forward+. Das Endergebnis belegt bei
  3456 × 2168 als R16F mit 864 × 542 Pixeln rund 0,89 statt 7,15 MiB in R8.
  Das betrifft allein diese Textur. Der Wechsel löscht den SSAO-Cache und
  legt ihn mit dem passenden Format neu an. Die SSAO-Debugansicht tastet
  ebenfalls linear ab. Zusätzliche Effekte, die eine bildschirmgroße
  R8-Textur voraussetzen, schließen diese Option aus.
- [#104](https://github.com/dr-dimitri/redoubt/issues/104) mit
  `--join-outlines`. Der Fork schreibt Mitte und beide geglätteten Kanten
  derselben Linie direkt in einen gemeinsamen Dreiecksstreifen. Doppelte
  Endpunkte verbinden die Streifen ohne sichtbare Dreiecke und erhalten
  Windungsrichtung und Reihenfolge. Das kostet vier zusätzliche Eckpunkte bei
  geschlossenen und fünf bei offenen Linien. Es entfallen zwei Geometriepuffer
  und zwei Zeichenaufrufe pro geeigneter Linie. Die Grenze liegt bei 4096
  Linienpunkten. Zwischen einzelnen Befehlen wechselt der Zeichenzustand
  häufig. Diese Befehle bleiben getrennt.

Der Renderer löscht die beiden Kameraanforderungen vor jedem Bild.
Bei XR, mehreren Ansichten, Reflexionen, abweichender interner Auflösung
oder einer eigenen Renderregion greift der reguläre Pfad.

## Vergleich wiederholen

Die [Frontmessung](Erweiterungen.md#bildzeiten-vergleichen) mit und ohne
die Schalter abwechselnd auf beiden Karten ausführen. Für den direkten
Vergleich auch den unveränderten Eigenbau und das offizielle Template mit
dem gleichen Spielstand messen. Für eine gemeinsame Referenz bei
abgeschalteten Renderer-Versuchen `--vollbild-3d` setzen. Ohne
`--kamerafahrt` bleibt die Kamera fest.

```sh
python3 docs/front.py "$bundle" --60fps --kamerafahrt --vollbild-3d > "$out/aus.csv"
python3 docs/front.py "$bundle" --60fps --kamerafahrt --scissor --kompakt-ao --join-outlines > "$out/an.csv"
python3 docs/front.py "$bundle" --60fps --canvas=normal --canvas-profile > "$out/canvas.csv"
"$app" --fullscreen --max-fps 60 --gpu-profile -- --benchmark --front --vergleich --ssao-profile --kompakt-ao
mkdir -p "$out/bilder"
"$app" --fullscreen --fixed-fps 60 --disable-vsync -- --benchmark --front --vergleich \
  --bildtest --scissor --kompakt-ao --join-outlines --aufnahme="$out/bilder" --pozieres
```

Die letzten beiden Befehle jeweils mit und ohne `--pozieres` ausführen.
`--bildtest` hält die Shader-Zeit nach der Messung an und schaltet die
Kameraoptionen für die Bilder mit Endung `-Referenz` aus. Die Linienoption
gilt für den ganzen Prozess. Für sie ist ein zweiter Start erforderlich.
Mit kompakter AO prüft der Test zusätzlich einen 2049 × 1201 großen
Viewport und die Abfolge Low, Medium, Low und Widerruf der Anforderung.

Zeitläufe ohne die folgenden Diagnosen auswerten. `--ssao-profile`
trennt die Compute-Listen für die Zeitstempel von Gather, Blur und Interleave.
`--canvas-profile` erfasst im Fork pro Bild und Zeichendurchgang die
verstrichenen Mikrosekunden für die Schleifen um `_record_item_commands`
und `_render_batch`. Das Skript summiert alle Durchgänge innerhalb der
480 Messbilder. Jede neue Gruppe erhält genau eine Ursache, in der
Reihenfolge erste Gruppe, Clip, Material, Licht, Polygon, Befehlstyp,
Textur, Mischzustand und sonstige. `adjacent` ist eine separate Obergrenze
für benachbarte Polygone mit gleichem Grundzustand. Die Zählung allein
garantiert keine identische Transformation.
