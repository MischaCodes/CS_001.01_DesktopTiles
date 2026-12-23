namespace DesktopTiles;

/// <summary>Die Erklärtexte des Infofensters (Menü „Info …“). Ohne Oberfläche, daher testbar.</summary>
public static class InfoTexts
{
    /// <summary>Die Abschnitte in Anzeigereihenfolge: Überschrift und Text.</summary>
    public static readonly IReadOnlyList<(string Heading, string Text)> Sections =
    [
        ("Kacheln",
            "Ein Klick auf eine Kachel öffnet das Programm, die Datei, den Ordner oder den Web-Link. Rechtsklick auf eine Kachel: Umbenennen, Ordner öffnen (zeigt den Speicherort) oder Entfernen."),
        ("Kachel hinzufügen",
            "Rechtsklick auf einen Gruppennamen › „+ Kachel hinzufügen“: Programm oder Datei, Ordner, Web-Link oder Ordner-Kachel. Schneller geht es per Ziehen: Dateien, Programme und Ordner aus dem Explorer oder Links aus dem Browser auf das Fenster oder eine Gruppe ziehen legt eine Kachel an."),
        ("Gruppen",
            "Kacheln sind in Gruppen geordnet, wie im Startmenü von Windows 11. Rechtsklick auf die Überschrift: „+ Gruppe“. Rechtsklick auf einen Gruppennamen: nach oben oder unten schieben, umbenennen, löschen. Eine Gruppe lässt sich auch per Ziehen des Namens auf eine andere Gruppe verschieben."),
        ("Umsortieren",
            "Kacheln lassen sich per Drag & Drop umsortieren, auch zwischen Gruppen. Auf eine freie Stelle gezogen landet die Kachel am Ende der Gruppe."),
        ("Ordner-Kacheln",
            "Eine Ordner-Kachel enthält weitere Kacheln, beliebig tief, und zeigt vier davon als kleine Vorschau. Anklicken öffnet sie, der Pfeil ← oben oder Esc geht eine Ebene zurück. Eine Kachel auf eine Ordner-Kachel zu ziehen legt sie hinein; auf den Pfeil ← gezogen kommt sie wieder heraus."),
        ("Kachelgröße und Überschrift",
            "Rechtsklick auf die Überschrift › „Kachelgröße“ (Klein, Mittel, Groß) und „Überschrift ändern …“ (Standard: „Meine Programme“)."),
        ("Automatisches Gruppieren",
            "„Automatisches Gruppieren neu“ ordnet alle Kacheln nach Dateityp neu (die bisherigen Gruppen entfallen, vorher wird gesichert). „… erweitern“ sortiert nur die Kacheln der Gruppe „Allgemein“ ein und lässt andere Gruppen stehen. „Gruppierung konfigurieren …“ öffnet gruppierung.json im Datenordner: Gruppen mit Endungen und Stichwörtern; fehlt die Datei, wird sie mit Standardwerten angelegt."),
        ("Sicherung",
            "„Alles löschen“ entfernt alle Gruppen und Kacheln nach Rückfrage; vorher entsteht automatisch eine Sicherung (tiles_<Datum>_<Uhrzeit>.json im Ordner Sicherung des Datenordners). „Sicherung laden …“ stellt eine solche Datei wieder her und sichert davor den aktuellen Stand."),
        ("Desktop-Modus",
            "„Auf Desktop“ macht das Fenster rahmenlos und durchsichtig, ohne Taskleistensymbol; es liegt hinter den anderen Fenstern, als wären die Kacheln Teil des Desktops. Verschieben an der Kopfzeile, Größe ändern an der Ecke unten rechts. „Als Fenster“ kehrt zurück. Das Umschalten startet das Programm neu."),
        ("Tastatur",
            "Esc geht eine Ebene zurück; auf der obersten Ebene schließt es das Fenster.")
    ];
}
