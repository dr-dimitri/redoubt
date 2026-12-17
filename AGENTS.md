# Redoubt – Projektvorgaben

Der [Leitfaden für Erweiterungen](docs/Erweiterungen.md) beschreibt den Spielkern, die Priorität von Befehlen, die Kartenvarianten und die zugehörigen Prüfungen.

## Spiel und Technik

- Entwickle ein Echtzeit-Taktikspiel an historisch belegten Schauplätzen des Ersten Weltkriegs. Die Spieler steuern Einheiten aus einer schrägen, zoombaren 3D-Draufsicht.
- Verwende Godot 4 in der .NET-Ausgabe, C# und den Forward+-Renderer. Starte mit einer orthografischen Kamera. Halte Befehle, Wegfindung und Einheitenzustände so weit wie möglich in C#-Code, der sich ohne den Szenenbaum testen lässt.
- **macOS ist derzeit die einzige unterstützte Zielplattform.** Richte Exporte und Plattformtests auf macOS aus.
- Lösche nach Abschluss der Prüfungen alle älteren lokalen Buildergebnisse einschließlich temporärer Vergleichskopien in Unterordnern. Behalte nur den jüngsten erfolgreich geprüften Build unter `build/Redoubt.app`. Erhalte dabei Werkzeuge, Quelldateien, Trainingsdaten und Messreihen in `build/`.
- Rendere die Spielwelt in Echtzeit. Verwende hochauflösende Landschaftstexturen und detailreiche Modelle für Waffen, Uniformen und Ausrüstung. Nutze entfernungsabhängige Detailstufen und prüfe Bildqualität und Leistung bei typischem Zoom und repräsentativer Einheitenzahl.
- Terrain3D kommt für den Höhenmodellimport und die Geländebearbeitung infrage. Prüfe bei Einsatz des Add-ons früh die Darstellung mit Metal und den Export auf macOS.

## Historische Recherche und Spielgestaltung

- Recherchiere **jede Schlacht gründlich**, bevor du ihre Karte und Einheiten ausarbeitest. Lege den dargestellten Ort, den Kartenausschnitt und den Zeitraum fest.
- Rekonstruiere Gelände, Gewässer, Wege, Bebauung, Vegetation und Befestigungen für den gewählten Zeitraum. Nutze historische Karten, Fotografien und andere zeitgenössische Quellen sowie belastbare Fachliteratur. Digitale Höhenmodelle können als Grundlage dienen.
- Recherchiere die beteiligten Truppen und Verbände, Uniformen, Waffen, Ausrüstung und Fahrzeuge. Prüfe, welche davon am gewählten Ort und zum gewählten Zeitpunkt belegt sind. Übertrage belegte Einsatzweisen in verständliche, abstrahierte Spielmechaniken.
- Dokumentiere die Quellen je Schlacht. Gib bei konkreten Angaben die Fundstelle an und vermerke widersprüchliche Angaben, Wissenslücken und plausible Rekonstruktionen.
- Gestalte die Schlacht als Taktikspiel mit verständlichen Regeln und einem lesbaren Spielfeld. Maßvolle künstlerische Freiheit ist zulässig, wenn sie Orientierung, Bedienbarkeit, Spieltempo oder Balance verbessert. Halte wesentliche Abweichungen und ihren spielerischen Zweck bei der Schlacht fest.

## Bilder, Assets und Lizenz

- Erstelle und rendere jedes neue Objekt der Spielwelt mit Blender. Lege die reproduzierbaren Blender-Quellen unter `art/` und die für Godot benötigten Modelle und Texturen unter `Game/Workshop/` ab. Prüfe das Ergebnis im Echtzeit-Renderer bei den vorgesehenen Zoomstufen.
- Gib jedem neuen Gebäude einer Spielseite die gleiche Flagge wie ihrem Hauptquartier. Verwende dafür `Scenario.Ensign(side)` und die gemeinsame Flaggendarstellung. Prüfe beide Seiten und Karten, alle Detailstufen und die Schadenszustände. Eine Ruine trägt keine Flagge.
- Redoubt steht unter der MIT-Lizenz. Erstelle Bilder, Modelle und Texturen vorzugsweise selbst. Rendere Standbilder und Vorschaubilder nach Möglichkeit in Blender vor oder erzeuge sie mit anderen eigenen Mitteln.
- Übernimm fremde Bilder, Modelle, Texturen, Karten und sonstige Assets nur mit nachweisbaren Rechten, die die vorgesehene Nutzung und Weitergabe der Dateien einschließlich kommerzieller Nutzung sowie geplante Bearbeitungen erlauben. Prüfe auch das Ausgangsmaterial eigener Renderings. Erstelle bei ungeklärten Rechten eine eigenständige Darstellung auf Grundlage nachweisbar nutzbarer Quellen.
- Dokumentiere bei übernommenen Assets Quelle, Urheberschaft und Lizenz oder Freigabe. Liefere erforderliche Lizenztexte und Namensnennungen mit und kennzeichne, für welche Dateien sie gelten.

## Offene Fragen

- Kläre offene Fragen, bevor du die davon betroffenen Entscheidungen umsetzt. Prüfe zuerst die Projektvorgaben, die zugehörigen Issues und bei historischen Fragen die Quellen.
- Bleibt eine Frage offen, frage den Auftraggeber gezielt nach und halte die Entscheidung im zugehörigen Issue oder in der Projektdokumentation fest. Arbeite an unabhängigen Aufgaben weiter.

## Git und Review

1. Wechsle vor jeder Umsetzung auf `main` und aktualisiere ihn mit `git pull --ff-only origin main`. Lege vom aktualisierten `main` einen eigenen Branch mit dem Präfix `codex/` an und führe die Änderung dort durch.
2. Prüfe nach jeder Änderung den vollständigen Diff auf Fehler, unbeabsichtigte Änderungen und die Einhaltung dieser Vorgaben. Führe die für die Änderung relevanten Tests aus. Prüfe bei Änderungen an Rendering oder Export auch den macOS-Build.
3. Behebe alle im Review festgestellten Fehler auf demselben Branch. Wiederhole die betroffenen Prüfungen und schließe das Review vor dem Push ab.
4. Pushe den geprüften Branch und erstelle einen Pull Request für `main`. Füge für jedes vollständig umgesetzte Issue eine eigene Zeile mit `Closes #<Nummer>` in die Beschreibung ein, damit GitHub das Issue beim Merge automatisch schließt.
5. Merge den Pull Request in `main`. Prüfe auf GitHub, ob der Merge erfolgreich war und alle vollständig umgesetzten Issues geschlossen sind.
6. Wechsle zurück auf `main`, aktualisiere ihn mit `git pull --ff-only origin main` und lösche anschließend den lokalen Arbeitsbranch.
