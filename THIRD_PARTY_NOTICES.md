# Lizenzen und Quellen von Redoubt

Der Spielcode von Redoubt (© 2026 dr-dimitri) steht unter der
[MIT-Lizenz](LICENSE). Für die eingebundenen Komponenten und Daten
gelten die unten aufgeführten Bedingungen. Unter **Hauptmenü → Lizenzen**
kannst du die eingebetteten Lizenztexte und Urheberhinweise offline lesen.

## Quellcode unter der Mozilla Public License 2.0

Die folgenden Links führen zu den Quellen der beiden in den Exporten
enthaltenen Komponenten unter der [MPL 2.0](https://www.mozilla.org/en-US/MPL/2.0/).
Redoubt übernimmt beide unverändert. Im Lizenzfenster findest du dieselben
Links und kannst die Adressen aus dem Text kopieren.

| Komponente | Quellcode | Zuordnung zum Export |
| --- | --- | --- |
| Eigen · Eigen contributors | [Quellcode zum Commit `1d8b82b`](https://github.com/eigen-mirror/eigen/tree/1d8b82b0740839c0de7f1242a3585e3390ff5f33) | Die [Abhängigkeitsliste von ONNX Runtime 1.23.2](https://github.com/microsoft/onnxruntime/blob/a83fc4d58cb48eb68890dd689f94f28288cf2278/cmake/deps.txt#L24) legt diesen Stand für `libonnxruntime.dylib` und `onnxruntime.dll` fest. |
| CA-Stammzertifikate · Mozilla Contributors | [`ca-bundle.crt` aus Godot 4.8](https://github.com/godotengine/godot/blob/4.8-stable/thirdparty/certs/ca-bundle.crt) | Godot bindet die Sammlung in die ausführbare Datei ein. Die [Dateiliste der Engine](https://github.com/godotengine/godot/blob/4.8-stable/COPYRIGHT.txt#L226-L229) nennt Urheber und Lizenz. |

## Bestandteile der macOS- und Windows-Pakete

| Bestandteil | Urheber und Lizenz | Fundstelle |
| --- | --- | --- |
| Godot 4.8 .NET und GodotSharp | Godot Engine contributors, Juan Linietsky und Ariel Manzur · [MIT](https://github.com/godotengine/godot/blob/4.8-stable/LICENSE.txt) | [Godots Drittanbieterhinweise](https://github.com/godotengine/godot/blob/4.8-stable/COPYRIGHT.txt) erfassen auch die mitgelieferten Schriften und Bibliotheken. Das [Lizenzfenster](Game/Lobby.cs) liest die Texte aus der Engine. |
| Godot-Logo im Startbild | © 2017 Andrea Calabró · [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | [Originaldateien](https://github.com/godotengine/godot/tree/4.8-stable/misc/logo) und [Lizenzhinweis](https://github.com/godotengine/godot/blob/4.8-stable/misc/logo/LICENSE.txt) |
| .NET Runtime 10.0 für macOS (Apple Silicon und Intel) und Windows x64 | .NET Foundation and Contributors · MIT | Der [Export](Game/Redoubt.csproj) bettet Lizenz und Hinweise des jeweiligen Laufzeitpakets ein. Das Lizenzfenster zeigt die ausgeführte Version. [Hinweise im Editor](Game/DotnetNotices.txt) |
| System.Numerics.Tensors 9.0.0 | .NET Foundation and Contributors · [MIT](https://github.com/dotnet/runtime/blob/v9.0.0/LICENSE.TXT) | [NuGet-Paket](https://www.nuget.org/packages/System.Numerics.Tensors/9.0.0) und [Hinweise zu .NET 9](https://github.com/dotnet/runtime/blob/v9.0.0/THIRD-PARTY-NOTICES.TXT) |
| ONNX Runtime 1.23.2 mit C#-Anbindung | Microsoft Corporation · [MIT](https://github.com/microsoft/onnxruntime/blob/v1.23.2/LICENSE) | [Inference.csproj](Inference/Inference.csproj) bettet die Microsoft-Lizenz und die [Drittanbieterhinweise](https://github.com/microsoft/onnxruntime/blob/v1.23.2/ThirdPartyNotices.txt) auch beim Export ohne trainiertes Modell ein. |

Die Pakete [Microsoft.ML.OnnxRuntime und Microsoft.ML.OnnxRuntime.Managed](docs/KI-Training.md)
gehören zur App. Die [Python-Pakete für das lokale Training](Training/requirements.txt)
werden separat installiert. Für die eigenen Modellgewichte gilt die MIT-Lizenz.

## Tonaufnahmen

Die [Tonquellen](Game/Tonquellen.txt) ordnen den Dateien unter
[Game/Workshop/Ton](Game/Workshop/Ton) ihre Urheber, Originaltitel und
Fundstellen zu. Die fünf Befehlsbestätigungen `Order1.wav` bis `Order5.wav`
basieren auf Aufnahmen von [Jeuwre](https://commons.wikimedia.org/wiki/User:Jeuwre).
Für die Originale und die bearbeiteten Tondateien gilt
[CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
Der [Sprachschnitt](art/stimmen.py) umfasst Tempo, Filterung, Blenden,
Kompression und Pegel. „Zu Befehl!“ kombiniert drei Aufnahmen.

Für die Originalaufnahmen von Freesound einschließlich der
[Bewegungsrufe von balloonhead](https://freesound.org/people/balloonhead/packs/25167/)
gilt [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).
Die Klavierstücke sind eigene Kompositionen mit aufgenommenen
Einzeltönen von Sadiquecat. Die Knallgeräusche kombinieren Aufnahmen von
Feuerwerk und Donner. Der [Schnitt und die Mischung](art/ton.py) sind im
Projekt dokumentiert. Die [Quellliste](art/tonquellen.csv) nennt die
Audiodateien samt Prüfsumme. Für die Bearbeitungen der CC0-Aufnahmen
und die Kompositionen von Redoubt gilt die Projektlizenz.

Die acht Abschussgeräusche für MG und Artillerie (`Nest`, `Light`,
`Field` und `Heavy` mit `Blue.wav` oder `Gold.wav`) entstehen ohne
Fremdaufnahmen in [reports.py](art/reports.py). Sie stehen unter der MIT-Lizenz.

## Gelände, Bilder und Modelle

- **Höhenraster von Beaumont-Hamel und Pozières** · © IGN (France),
  [RGE ALTI®](https://www.data.gouv.fr/datasets/rge-alti-r), Datenstand bis 2024,
  Katalog vom 1. Oktober 2026, [Licence Ouverte 2.0](https://github.com/etalab/licence-ouverte/blob/master/open-licence.txt).
  Die [110 Messwerte](Core/Relief.cs) und die [Tabellen der Höhenprofile](docs/Hoehenprofile.md#messwerte-und-rechte)
  stammen aus diesem Datensatz. Redoubt interpoliert und überhöht das Gelände.
  Der Quellenhinweis gilt auch für Aufnahmen dieser Landschaften.
- **[App-Symbol](Game/AppIcon.png)** · Das Artilleriemotiv entstand am
  15. Dezember 2026 mit ImageGen für Redoubt ohne fremde Bildvorlagen.
  Für die PNG-Datei und die beim Export erzeugten Symbolgrößen
  gilt die [Projektlizenz](LICENSE).
- **Eigene Grafik** · Für die [Modelle und Oberflächen](Game/Workshop)
  und die [Spielaufnahmen samt Titelbild](docs/Gelaende.md#eigene-vorschaubilder)
  gilt die [Projektlizenz](LICENSE). Die Herkunft der mit ImageGen erzeugten
  [Boden- und Wiesentexturen](docs/Gelaende.md) und der [Gesichter](docs/Gesichter.md)
  ist separat dokumentiert.
- **Historische Karten und Fotos** · Die im [Schlachtdossier](docs/Somme-1916.md)
  verlinkten Archivbestände dienten der Recherche. Die Archivdateien sind
  kein Bestandteil des Spiels.

## Blender-Skripte

Für die mit `MIT OR GPL-3.0-or-later` gekennzeichneten [Skripte in `art/`](art)
bietet dr-dimitri die Wahl zwischen der [MIT-Lizenz](LICENSE)
und der [GNU GPL ab Version 3](LICENSES/GPL-3.0-or-later.txt).
Diese zusätzliche Lizenzoption gilt allein für die Skripte. Die
[Blender-API](https://www.blender.org/support/faq/) verwenden wir beim
Erstellen der Grafik. Beide Spielpakete enthalten die fertigen Modelle und
Texturen und laufen ohne Blender.
