# Direktes 1 gegen 1

[Partie einrichten](Spielhandbuch.md#1-gegen-1-im-netzwerk) ·
[Verbindungsaufbau](https://github.com/dr-dimitri/redoubt/issues/134) ·
[Simulation](https://github.com/dr-dimitri/redoubt/issues/135) ·
[Bedienung](https://github.com/dr-dimitri/redoubt/issues/136) ·
[Plattformen](https://github.com/dr-dimitri/redoubt/issues/137)

Zwei Rechner simulieren dieselbe Partie. Der Einladende bestimmt Karte,
Modus, eigene Seite und Startwert. Beide übernehmen ausschließlich
Spielerbefehle vom Gegenüber. Die gesamte Netzwerklogik in
[Core/Network](../Core/Network) läuft mit .NET 10 ohne Godot. Die App
benötigt weder ein Konto noch einen zentralen Dienst. Die Tests für das
Protokoll umfassen macOS, Windows und Linux. Das ist unabhängig davon,
für welche Systeme fertige Spielepakete vorliegen.

## Wer darf beitreten?

Eine IP-Adresse bezeichnet das Verbindungsziel. Die Berechtigung ergibt
sich aus dem Besitz einer frischen Einladung und der Zustimmung beider
Spieler. Das ist keine Zwei-Faktor-Anmeldung an einem Benutzerkonto.

- [NetworkMenu](../Game/NetworkMenu.cs) ermittelt erst beim Öffnen die
  lokalen Adressen. Nur **Einladung öffnen** bindet TCP 41916 an die
  gewählte Adresse. Der erste TCP-Verbindungsversuch schließt den Zugang
  für alle weiteren. Nach zwei Minuten ohne Gast läuft die Einladung ab.
  Nur **Verbindung anfragen** startet einen ausgehenden Versuch, mit
  numerischer IP und eingegebenem Code. Die App sucht keine Rechner,
  speichert keine Zugangsdaten und verbindet sich nie erneut.
- [DuelLink](../Core/Network/DuelLink.cs) erzeugt für jede Einladung ein
  eigenes P-256-Zertifikat. Der 43-stellige Base64url-Code enthält die
  ersten 16 Byte seines SHA-256-Fingerabdrucks und 16 unabhängige,
  kryptografisch zufällige Bytes. Eine kurze PIN wäre hier durch
  Ausprobieren anhand eines mitgeschnittenen Nachweises angreifbar.
  Der Einmalcode gehört ausschließlich in einen vertraulichen Kanal.
- Der Einladende sendet eine zufällige Herausforderung von 32 Byte.
  Der Gast antwortet mit HMAC-SHA-256 über das Byte 1 und die
  Herausforderung, mit dem geheimen Teil als Schlüssel. Erst nach
  konstantzeitlichem Vergleich beginnt auf der einladenden Seite TLS.
  Der Gast verlangt das Zertifikat mit dem vereinbarten Prüfwert. Erst
  innerhalb dieses Kanals wiederholt er den Nachweis mit dem Byte 2.
  Eine weitergereichte erste Antwort genügt damit nicht für eine eigene
  Sitzung. Der Code selbst geht nie über die Spielverbindung.
- Die Implementierung nutzt [SslStream](https://learn.microsoft.com/en-us/dotnet/core/extensions/sslstream-best-practices)
  und prüft die ausgehandelte Cipher Suite. Zugelassen sind TLS 1.3 und
  TLS 1.2 mit ECDHE/ECDSA und authentifizierter Verschlüsselung, jeweils
  AES-GCM oder ChaCha20-Poly1305. Es gibt keinen Klartextmodus, keine
  Neuverhandlung und keine Wiederaufnahme. Die Zertifikatsprüfung ist auf
  genau diese Verbindung beschränkt. Es gibt keine Änderung am
  Vertrauensspeicher. Der temporäre Schlüsselcontainer unter Windows
  berücksichtigt die [Einschränkung von Schannel](https://learn.microsoft.com/en-us/dotnet/core/extensions/sslstream-troubleshooting#handshake-failed-with-ephemeral-keys).
  Der macOS-Export beschreibt den [lokalen Netzwerkzugriff](https://developer.apple.com/documentation/technotes/tn3179-understanding-local-network-privacy)
  im Systemdialog.
- Nach dem Verbindungsaufbau sehen beide die IP der Gegenstelle und die
  angebotene Partie. Jede Seite muss binnen zwei Minuten bestätigen und
  die Bestätigung der anderen Seite erhalten. Abbruch schließt den Socket.
  Ein Verbindungsaufbau nach Annahme oder ein vollständiger Austausch
  während der Partie hat jeweils höchstens zehn Sekunden Zeit.

## Welche Daten betreten den Spielkern?

[Version 1](../Core/Network/DuelSettings.cs) legt Ganzzahlen als Little Endian
fest. Das Angebot umfasst je ein Byte für Version, Ort, Spielweise und
Gastgeberseite sowie vier Byte für den Startwert. Nur die beiden festen
Karten und drei regulären Gefechtsarten sind zugelassen. Ressourcen,
Karten, KI-Modelle und Zugvorlagennamen bleiben lokal.

[Ein Schritt](../Core/Network/DuelFrame.cs) besteht aus zwei Byte Länge,
vier Byte Schrittnummer, gelegentlich acht Byte Prüfsumme und den
Befehlen. Es gibt keine Objekt-Deserialisierung, Kompression, RPCs,
Skripte, Dateinamen oder Freitexte. Das erste Befehlsbyte kodiert Aktion
und vorhandene Zielfelder. Es folgen zwei Argumentbytes und die Anzahl
variabel kodierter IDs. Koordinaten brauchen je ein Byte pro Achse. Nur
Zugpläne dürfen bis zu zwölf zusätzliche Trupptypen enthalten.

1. Das Lesen endet spätestens bei 1.536 Byte Nachrichteninhalt.
   Pro Seite ist nur ein Schritt unterwegs. Die Eingabeliste für den
   nächsten Schritt ist ebenfalls begrenzt.
2. [PlayerCommand](../Core/Network/PlayerCommand.cs) prüft Aufbau,
   Pflichtfelder, Werte, Koordinaten, eindeutige IDs und zulässige Typen.
   Je Schritt sind acht Befehle mit zusammen 192 IDs erlaubt. Schon ein
   ungültiger Befehl verwirft die ganze Nachricht vor der ersten Änderung.
3. [Duel](../Core/Network/Duel.cs) prüft alle IDs gegen die lokal
   zugewiesene Seite. Eine Nachricht enthält kein Feld für die
   ausführende Seite. Die Spielregeln prüfen danach Kosten, Sicht,
   Verfügbarkeit, Bauflächen und Aufträge wie im lokalen Spiel. Eine
   inzwischen unmögliche Aktion kann regulär scheitern. Die Grenze von
   je 192 mobilen Einheiten und Bauten pro Seite schließt ausstehende
   Ausbildung, geplante Zugstärken und Baulinien ein.
4. Beide führen zuerst die alliierten, dann die deutschen Befehle und
   genau einen Simulationsschritt aus. Ohne Gegenpaket wartet die Uhr.
   Die Bedienung bleibt verfügbar. Computergegner, Seitenwechsel,
   lokale Neustarts und gelernte Zielwahl sind deaktiviert.
5. Alle 16 Schritte, einschließlich Schritt null, und vor Anzeige des
   Endergebnisses vergleichen beide acht Byte eines SHA-256-Prüfwerts.
   Darin stecken unter anderem Einheiten, Befehlsarten, Bauaufträge,
   Vorräte, Punkte und die Siegerseite in fester Reihenfolge. Die
   Prüfsumme erkennt Abweichungen in diesen Daten stichprobenartig.
   Sie beweist weder einen identischen internen Zustand noch die
   Echtheit der anderen Software. Ein Unterschied beendet die Partie.

Eine manipulierte App kann auf ihrem Rechner alle Truppen auslesen,
Befehle automatisieren oder die Verbindung unterbrechen. Ein Fremder
kann eine offene Einladung durch einen einzigen Versuch verbrauchen.
Das begrenzt zugleich Rateversuche. Die Prüfung aller Nachrichten bleibt
auch für eingeladene Personen nötig. Betriebssystem und .NET-Laufzeit
müssen aktuell gehalten werden.

## Messung und Review

Die Messung zählt beide Richtungen für 240 Schritte, also eine Spielminute.
Im aktiven Fall sendet jede Seite je Sekunde einen Zielbefehl für zwei
Einheiten mit den IDs 1 und 150. Die zweite ID benötigt zwei Bytes.
Die TLS-Spalten zeigen die tatsächlich an TCP geschriebenen Bytes unter
.NET 10 über Loopback. Die Messung lief lokal auf einem Mac mit Apple
Silicon sowie auf GitHub unter [Windows](https://github.com/dr-dimitri/redoubt/actions/runs/50294581201/job/155132952233)
und [Linux](https://github.com/dr-dimitri/redoubt/actions/runs/50294581201/job/155132952411).
TCP/IP-Kopfzeilen, Bestätigungen,
Wiederholungen und die einmalige Einrichtung sind darin nicht enthalten.

| Verlauf | Spielprotokoll | TLS auf macOS | TLS auf Windows und Linux |
| --- | ---: | ---: | ---: |
| Ohne Eingaben | 3.120 B | 17.040 B | 13.680 B |
| Zwei Zielbefehle pro Sekunde | 4.200 B | 18.120 B | 14.760 B |

Der Verbindungsaufbau einschließlich beider Bestätigungen benötigte
rund 1,1 kB auf macOS, 1,3 kB auf Windows und 3,7 kB auf Linux.
Je nach TLS-Version und Betriebssystem kann der Aufwand variieren.
Die Größe des Spielfelds und die Zahl der dargestellten Einheiten
beeinflussen die Leerlaufmenge nicht.

Im Review wurden unter anderem die Folgebestellungen aus Zugplänen,
das Veralten einer geöffneten Ausbildungsliste und die Zielwahl beim
Verteidigen geprüft. Reservierte Trupps zählen zum Limit. Ändert sich
ein bearbeiteter Auftrag, schließt die Ansicht. Auch eine bereits
vorgemerkte Stornierung oder Planänderung verfällt, wenn die Liste
inzwischen gewechselt hat. So trifft sie keinen nachgerückten Auftrag.
Zum Verteidigen ermittelt der Empfänger die aktuelle Position des
eigenen Offiziers selbst.

## Prüfungen wiederholen

```sh
./pruefen.sh
dotnet run -c Release --project Checks -- --netzwerk
godot --headless --path Game -- --netzwerktest
python3 build.py macos
build/Redoubt.app/Contents/MacOS/Redoubt --headless -- --pakettest
build/Redoubt.app/Contents/MacOS/Redoubt --windowed -- --bedienung --fensterstart --klein
```

[Die Kernprüfung](../Checks/DuelChecks.cs) vergleicht feste Paketbytes,
sechs Referenzverläufe und die beiden Simulationen nach jedem Schritt.
Sie prüft alle Aktionen, abgeschnittene, übergroße und zufällige Eingaben,
fremde IDs, Mengen, Wiederholungen und abweichende Prüfsummen.
Bei einer absichtlichen Protokoll- oder Regeländerung Version und
Referenzen gemeinsam prüfen.

[Der Socket-Test](../Checks/DuelNetwork.cs) verwendet ausschließlich lokale
Testadressen, prüft falsche Codehälften, Abbruch, Ablauf, einen zweiten
Gast, Größenlimits und eine Partie bis zur gemeinsamen Ergebnisprüfung.
[Die Testmatrix](../.github/workflows/network.yml) führt dieselben
Referenzen und Verbindungen auf jedem System getrennt aus. Sie ersetzt
keinen Test zwischen physischen Rechnern in unterschiedlichen Netzen.

[Der Godot-Test](../Game/NetworkCheck.cs) ist nur im Entwicklungsbuild
enthalten. Er bedient beide Rollen über das Menü gegen eine lokale
Gegenstelle. Der Export enthält keinen Startparameter, der eine
Verbindung herstellen kann. Für einen Test mit zwei Geräten die
[Anleitung](Spielhandbuch.md#1-gegen-1-im-netzwerk) befolgen und im zweiten
Durchlauf die Rollen tauschen.
