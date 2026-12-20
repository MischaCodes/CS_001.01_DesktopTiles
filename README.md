# CS_001.01_DesktopTiles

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
- Ebenfalls im Kopfzeilen-Menü (nur auf oberster Ebene):
  „Automatisches Gruppieren neu“ (alle Kacheln nach Dateityp neu einordnen, mit Sicherung;
  bisherige Gruppen entfallen),
  „Automatisches Gruppieren erweitern“ (nur Kacheln der Gruppe „Allgemein“
  werden nach Typ einsortiert, andere Gruppen bleiben),
  „Gruppierung konfigurieren …“ (öffnet `gruppierung.json` im Datenordner:
  Gruppen mit Dateiendungen und optionalen Stichwörtern (Programme sind z. B. in Eigene Werkzeuge,
  Browser, Office, Entwicklung, Spiele … aufgeteilt) in Anzeigereihenfolge, Namen für Ordner,
  Ordner-Kacheln, Web-Links und unbekannte Endungen; wird beim nächsten
  Gruppieren neu gelesen, fehlt die Datei, wird sie mit Standardwerten angelegt) und
  „Alles löschen“ (alle Gruppen und Kacheln, mit Rückfrage; vorher wird automatisch eine
  Sicherung `tiles_<Datum>_<Uhrzeit>.json` im Datenordner unter `Sicherung`
  angelegt) und „Sicherung laden …“ (wählt eine Sicherungsdatei, der aktuelle
  Stand wird davor selbst gesichert).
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

## Einzelinstanz (Singleton)

Das Programm läuft nur einmal. Ein zweiter Start (Startmenü, Autostart, Doppelklick) holt das Fenster der laufenden Instanz
nach vorn und beendet sich sofort. Umgesetzt in `SingleInstance.cs` (benannter Mutex pro Windows-Anmeldung plus Signal-Ereignis);
der Neustart beim Wechsel Fenster/Desktop-Modus startet sich mit `--restart` und wartet kurz auf die alte Instanz.

## Desktop-Modus
„Auf Desktop“ macht das Fenster rahmenlos und durchsichtig, ohne Taskleisten-
symbol. Nach Benutzung geht es wieder hinter alle anderen Fenster, sodass die
Kacheln auf dem Desktop zu liegen scheinen. Verschieben an der Kopfzeile,
Größe ändern an der Ecke unten rechts; Position und Größe werden gemerkt.
Das Umschalten startet die App neu (Transparenz geht nur vor dem Anzeigen).
Nach Win+D (Desktop anzeigen) bleibt das Fenster sichtbar: Es legt sich dafür
vorübergehend über den Desktop und danach wieder nach hinten.

## Daten
`%MWG_DATASPACE%\CS_001.01_DesktopTiles\` (Standard `D:\Dataspace`):
- `tiles.json`: Gruppen und Kacheln (Ordner-Kacheln verschachtelt unter `Children`).
- `settings.json`: Desktop-Modus, Kachelgröße, Überschrift, Fensterposition.

## Installation

**Voraussetzungen**

- Windows 10 oder 11 (64 Bit). Die App ist eine WPF-Anwendung und läuft nur unter Windows.
- Die **.NET-9-Desktop-Runtime** (`Microsoft.WindowsDesktop.App 9.x`) zum Ausführen. Prüfen mit
  `dotnet --list-runtimes`. Fehlt sie, startet das Programm nicht. Download: dotnet.microsoft.com
  („.NET 9 Desktop Runtime“, x64). Zum Selbstbauen braucht man statt der Runtime das **.NET-9-SDK**.

**Mit Skript (empfohlen)**

`install.ps1` im Projektordner erledigt Bauen, Kopieren und Verknüpfungen in einem Schritt, ohne Administratorrechte:

```powershell
.\install.ps1                                   # bauen, nach %LOCALAPPDATA%\Programs\DesktopTiles, Startmenü-Verknüpfung
.\install.ps1 -DesktopShortcut -Autostart -Start  # zusätzlich Desktop-Verknüpfung, Autostart, Programmstart
.\install.ps1 -Uninstall                         # entfernen (Daten bleiben), mit -RemoveData auch die Daten
.\install.ps1 -WhatIf                            # nur anzeigen, was passieren würde
```

Weitere Schalter: `-InstallDir <Pfad>` (anderer Zielordner), `-NoBuild` (vorhandenen Ordner `publish` verwenden),
`-NoStartMenu`, `-SelfContained`, `-NoAutoInstall`, `-DotnetInstallDir <Pfad>`. Das Skript prüft die .NET-9-Desktop-Runtime
und das SDK (siehe unten). Es beendet nur Instanzen, die aus dem Installationsordner laufen, löscht einen Zielordner nur, wenn
er leer ist oder `DesktopTiles.exe` enthält, und entfernt nur Verknüpfungen, die auf diese Installation zeigen.
`-Autostart` legt eine Verknüpfung im Autostart-Ordner an (DesktopTiles hat keine eigene Autostart-Einstellung).

**Fehlendes .NET wird automatisch installiert.** Fehlt die Desktop-Runtime (oder zum Bauen das SDK), versucht das
Skript es selbst zu beschaffen:

1. `winget install` (systemweit; Windows fragt dabei einmal nach Administratorrechten).
2. Sonst das offizielle `dotnet-install.ps1` von Microsoft, nur für Ihr Konto und ohne Administratorrechte.
   Das Skript setzt dann `DOTNET_ROOT` für Ihr Konto, **aber nur, wenn es sonst kein .NET auf dem PC gibt**
   (sonst würden andere .NET-Programme ihre Runtimes nicht mehr finden). Startmenü-Verknüpfungen sehen die
   neue Variable erst nach einer erneuten Windows-Anmeldung.
3. Gibt es ein systemweites .NET ohne Desktop-Runtime und weder winget noch Administratorrechte, bricht das Skript
   mit einer Erklärung ab. Dann hilft `-SelfContained`: Die Runtime wird in die App eingebaut (ca. 170 MB statt
   2 MB), der PC braucht keine Runtime.

`-NoAutoInstall` schaltet das Nachinstallieren ab, das Skript meldet dann nur, was fehlt.

Bei „Skript wird nicht ausgeführt“: einmal `powershell -ExecutionPolicy Bypass -File .\install.ps1` aufrufen.

**Von Hand**

Die Schritte, die das Skript abnimmt:

1. Bauen: `dotnet publish src\DesktopTiles -c Release -o publish`
2. Den Ordner `publish\` an einen festen Ort kopieren, zum Beispiel
   `%LOCALAPPDATA%\Programs\DesktopTiles\`. Die App läuft auch direkt aus `publish\` im Projektordner, dann darf
   der Ordner später nicht verschoben werden.
3. `DesktopTiles.exe` starten. Beim ersten Start legt die App ihren Datenordner und die Dateien selbst an.
4. Verknüpfung: Rechtsklick auf `DesktopTiles.exe` › „Weitere Optionen anzeigen“ › „Verknüpfung erstellen“, auf den Desktop
   legen, dann Rechtsklick auf die Verknüpfung › „An Taskleiste anheften“ (und bei Bedarf „An Start anheften“).
   Windows 11 erlaubt das Anheften nur über die Oberfläche, ein Programm kann es nicht selbst erledigen.
5. Optional Autostart: `Win+R` › `shell:startup` öffnen und dort eine Verknüpfung auf `DesktopTiles.exe` ablegen.
   DesktopTiles hat keine eigene Autostart-Einstellung. Im Desktop-Modus startet die App mit dem gespeicherten
   Fensterplatz hinter allen Fenstern.

**Datenordner**

Die Daten liegen getrennt vom Programm unter `%MWG_DATASPACE%\CS_001.01_DesktopTiles\`. Ist die Umgebungsvariable
`MWG_DATASPACE` nicht gesetzt, gilt `D:\Dataspace`. Existiert Laufwerk D: nicht, vorher `MWG_DATASPACE` auf einen
vorhandenen Ordner setzen (Systemsteuerung › Umgebungsvariablen für dieses Konto), sonst kann die App nichts
speichern. Beim Update bleibt der Datenordner unberührt, es genügt, den Programmordner zu ersetzen.

**Aktualisieren**

Laufende App beenden, neu bauen (`dotnet publish …`), den Programmordner ersetzen, App starten.
Die Daten bleiben erhalten.

**Deinstallieren**

1. App beenden.
2. Programmordner löschen und die Verknüpfungen (Desktop, Taskleiste, Autostart-Ordner) entfernen.
3. Wer auch die Kacheln loswerden will: den Datenordner `CS_001.01_DesktopTiles` unter `MWG_DATASPACE` löschen.
   Sonst bleiben `tiles.json` und `settings.json` für eine spätere Neuinstallation erhalten.
4. Die App schreibt nichts in die Registrierung.


## Bauen und starten
    dotnet build src\DesktopTiles
    dotnet run --project src\DesktopTiles

## Release
    dotnet publish src\DesktopTiles -c Release -o publish
Startet danach über `publish\DesktopTiles.exe`. Eine Verknüpfung auf dem Desktop
kann an die Taskleiste angeheftet werden.

## Symbol
Das Programmsymbol (vier bunte Kacheln) steckt in `src\DesktopTiles\app.ico` mit den Größen 16 bis 256 Pixel. Es ist zweifach
eingebunden: als Symbol der EXE-Datei (`ApplicationIcon`, für Explorer, Startmenü und Verknüpfungen) und als eingebettete Ressource, die
jedes Fenster als Fenster- und Taskleistensymbol setzt (`Icon="/DesktopTiles;component/app.ico"`). Die Verknüpfungen, die
`install.ps1` anlegt, tragen das Symbol ausdrücklich ein, damit Windows nicht ein altes aus seinem Symbolcache zeigt. Zeigt die
Taskleiste trotzdem ein altes Symbol, hilft es, die angeheftete Verknüpfung zu lösen und neu anzuheften.

## Quelltext
GitHub: `MischaCodes/CS_001.01_DesktopTiles` (Zweig `main`).

## Offen
Tastenkürzel zum Aufklappen, Tests.
Kacheln, deren Ziel nicht mehr existiert (z. B. gelöschte Desktop-Verknüpfungen),
zeigen nur ein Platzhalter-Symbol und lassen sich nicht starten.
