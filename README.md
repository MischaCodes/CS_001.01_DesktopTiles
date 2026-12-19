# C#_001.01_DesktopTiles

Kachelfenster für Programme, Ordner, Dateien und Web-Links, gruppiert wie im
Windows-11-Startmenü. C# 13 / .NET 9 / WPF, nur Windows.

## Bedienung
- Kachel anklicken: Programm, Datei, Ordner oder Link öffnen.
- Rechtsklick auf Gruppenname: Kachel hinzufügen (Programm/Datei, Ordner,
  Web-Link, Ordner-Kachel), Gruppe umbenennen, Gruppe löschen.
- Rechtsklick auf Kachel: umbenennen, Ordner öffnen, entfernen.
- Rechtsklick auf „Meine Programme“ (Kopfzeile): „+ Gruppe“, Kachelgröße
  (Klein, Mittel, Groß), „Überschrift ändern …“ (Standard: „Meine Programme“),
  „Auf Desktop“ / „Als Fenster“.
- Dateien, Programme oder Ordner aus dem Explorer sowie Web-Links aus dem
  Browser auf eine Gruppe ziehen: Kachel anlegen.
- Gruppen verschieben: Gruppennamen auf eine andere Gruppe ziehen, oder per
  Rechtsklick „Gruppe nach oben / nach unten“.
- Kacheln per Drag & Drop umsortieren, auch zwischen Gruppen (auf freie Stelle
  = ans Ende der Gruppe).
- Esc: eine Ebene zurück, auf oberster Ebene schließt es das Fenster.

## Ordner-Kacheln
Eine Ordner-Kachel enthält weitere Kacheln, beliebig tief. Sie zeigt die ersten
vier Symbole ihres Inhalts als 2×2-Vorschau.
- Anlegen: Rechtsklick auf Gruppenname → „Kachel hinzufügen“ → „Ordner-Kachel …“.
- Öffnen: anklicken. Pfeil ← oder Esc: eine Ebene zurück.
- Füllen: Kachel, Datei oder Link auf die Ordner-Kachel ziehen.
- Herausnehmen: Kachel auf den Pfeil ← ziehen, sie landet in der Ebene darüber.
- Eine Kachel auf eine Ordner-Kachel zu ziehen legt sie immer hinein; zum
  Umsortieren davor auf eine normale Nachbarkachel ablegen.

## Gruppe „Alle Programme“
Einmalig aus den Startmenü-Verknüpfungen (`C:\ProgramData\Microsoft\Windows\Start Menu\Programs`
und das Startmenü des Benutzers) erzeugt und nach Zweck in Ordner-Kacheln sortiert:
Büro, Internet, Entwicklung, Dienstprogramme, Medien & Kreativität,
Barrierefreiheit, Verwaltung. Hilfe-, Handbuch- und Deinstallations-Einträge
fehlen, ebenso Store-Apps (ohne Verknüpfungsdatei). Neu installierte Programme
kommen nicht automatisch dazu, sie lassen sich per Drag & Drop ergänzen.
„Entwicklung“ ist weiter unterteilt: Visual Studio, VS Code und Blend direkt, dazu
Unterordner Visual Studio Werkzeuge, Git, Python, PowerShell, Windows Kits, Azure
und Elektronik & Hardware.

## Desktop-Modus
„Auf Desktop“ macht das Fenster rahmenlos und durchsichtig, ohne Taskleisten-
symbol. Nach Benutzung geht es wieder hinter alle anderen Fenster, sodass die
Kacheln auf dem Desktop zu liegen scheinen. Verschieben an der Kopfzeile,
Größe ändern an der Ecke unten rechts; Position und Größe werden gemerkt.
Das Umschalten startet die App neu (Transparenz geht nur vor dem Anzeigen).
Nach Win+D (Desktop anzeigen) bleibt das Fenster sichtbar: Es legt sich dafür
vorübergehend über den Desktop und danach wieder nach hinten.

## Daten
`%MWG_DATASPACE%\C#_001.01_DesktopTiles\` (Standard `D:\Dataspace`):
- `tiles.json`: Gruppen und Kacheln (Ordner-Kacheln verschachtelt unter `Children`).
- `settings.json`: Desktop-Modus, Kachelgröße, Überschrift, Fensterposition.

## Bauen und starten
    dotnet build src\DesktopTiles
    dotnet run --project src\DesktopTiles

## Release
    dotnet publish src\DesktopTiles -c Release -o publish
Startet danach über `publish\DesktopTiles.exe`. Eine Verknüpfung auf dem Desktop
kann an die Taskleiste angeheftet werden; das App-Symbol steckt in `app.ico`.

## Offen
Tastenkürzel zum Aufklappen, Rollout/Installation, Tests.
Kacheln, deren Ziel nicht mehr existiert (z. B. gelöschte Desktop-Verknüpfungen),
zeigen nur ein Platzhalter-Symbol und lassen sich nicht starten.
