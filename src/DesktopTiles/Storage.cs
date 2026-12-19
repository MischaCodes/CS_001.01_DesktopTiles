using System.IO;
using System.Text.Json;

namespace DesktopTiles;

/// <summary>Speichert die Kacheln als JSON im Datenordner (MWG_DATASPACE).</summary>
public static class Storage
{
    private const string ProjectName = "C#_001.01_DesktopTiles";
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
    };

    public static string DataFile
    {
        get
        {
            var root = Environment.GetEnvironmentVariable("MWG_DATASPACE");
            if (string.IsNullOrWhiteSpace(root))
            {
                root = @"D:\Dataspace";
            }
            return Path.Combine(root, ProjectName, "tiles.json");
        }
    }

    public static List<TileGroup> Load(string? path = null)
    {
        path ??= DataFile;
        if (!File.Exists(path))
        {
            return [new TileGroup { Name = "Allgemein" }];
        }
        try
        {
            var groups = JsonSerializer.Deserialize<List<TileGroup>>(File.ReadAllText(path), Options);
            return groups is { Count: > 0 } ? groups : [new TileGroup { Name = "Allgemein" }];
        }
        catch (JsonException)
        {
            // Defekte Datei nicht überschreiben, sondern beiseitelegen.
            File.Move(path, path + ".defekt", overwrite: true);
            return [new TileGroup { Name = "Allgemein" }];
        }
    }

    public static void Save(IEnumerable<TileGroup> groups, string? path = null)
    {
        path ??= DataFile;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(groups, Options));
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Legt eine Sicherung der Kacheln im Unterordner „Sicherung“ an und liefert ihren Pfad.</summary>
    public static string Backup(IEnumerable<TileGroup> groups)
    {
        var folder = BackupFolder;
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"tiles_{DateTime.Now:yyyyMMdd_HHmmss}.json");
        File.WriteAllText(file, JsonSerializer.Serialize(groups, Options));
        return file;
    }

    public static string BackupFolder => Path.Combine(Path.GetDirectoryName(DataFile)!, "Sicherung");

    /// <summary>Liest eine Sicherung, ohne die Datei zu verändern; null bei ungültigem Inhalt.</summary>
    public static List<TileGroup>? ReadBackup(string path)
    {
        try
        {
            var groups = JsonSerializer.Deserialize<List<TileGroup>>(File.ReadAllText(path), Options);
            return groups is { Count: > 0 } ? groups : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return null;
        }
    }

    public static string GroupingFile => Path.Combine(Path.GetDirectoryName(DataFile)!, "gruppierung.json");

    /// <summary>Liest die Gruppierregeln; fehlt die Datei, wird sie mit den Standardwerten angelegt.</summary>
    public static GroupingRules LoadGrouping()
    {
        try
        {
            if (!File.Exists(GroupingFile))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(GroupingFile)!);
                File.WriteAllText(GroupingFile, JsonSerializer.Serialize(new GroupingRules(), Options));
            }
            return JsonSerializer.Deserialize<GroupingRules>(File.ReadAllText(GroupingFile), Options) ?? new();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return new(); // defekte Datei: Standardwerte, Datei bleibt zur Korrektur erhalten
        }
    }

    private static string SettingsFile => Path.Combine(Path.GetDirectoryName(DataFile)!, "settings.json");

    public static Settings LoadSettings()
    {
        try
        {
            return File.Exists(SettingsFile)
                ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsFile), Options) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return new();
        }
    }

    public static void SaveSettings(Settings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(settings, Options));
    }
}

/// <summary>Benutzereinstellungen (settings.json).</summary>
public class Settings
{
    /// <summary>Fenster auf der Desktop-Ebene (hinter allen Fenstern) anzeigen.</summary>
    public bool DesktopMode { get; set; }

    /// <summary>Kachelgröße: 0 = Klein, 1 = Mittel, 2 = Groß.</summary>
    public int TileSize { get; set; } = 1;

    /// <summary>Überschrift des Fensters (oberste Ebene).</summary>
    public string Title { get; set; } = "Meine Programme";

    /// <summary>Position und Größe des Fensters im Desktop-Modus.</summary>
    public double? Left { get; set; }
    public double? Top { get; set; }
    public double? Width { get; set; }
    public double? Height { get; set; }
}

/// <summary>Regeln des automatischen Gruppierens (gruppierung.json).</summary>
public class GroupingRules
{
    public class Rule
    {
        public string Name { get; set; } = "";
        public List<string> Endungen { get; set; } = [];

        /// <summary>Optional: Die Regel gilt nur, wenn einer dieser Begriffe im Kachelnamen oder Ziel vorkommt.</summary>
        public List<string> Stichwörter { get; set; } = [];
    }

    private static readonly List<string> Launchable = [".exe", ".lnk", ".msi", ".appref-ms", ".appx", ".msix"];

    /// <summary>Gruppen in Anzeigereihenfolge; die erste Regel gewinnt, bei der Endung (und ggf. Stichwort) passt.</summary>
    public List<Rule> Gruppen { get; set; } =
    [
        new() { Name = "Eigene Werkzeuge", Endungen = [".cmd", ".bat", ".ps1", ".py"], Stichwörter = ["\\MWG\\"] },
        new() { Name = "Browser", Endungen = Launchable, Stichwörter = ["chrome", "firefox", "edge", "opera", "brave", "vivaldi", "browser"] },
        new() { Name = "Office", Endungen = Launchable, Stichwörter = ["word", "excel", "powerpoint", "outlook", "onenote", "access", "libreoffice", "openoffice", "office", "acrobat", "draw.io", "diagram"] },
        new() { Name = "Entwicklung", Endungen = Launchable, Stichwörter = ["visual studio", "devenv", "code", "git", "rider", "jetbrains", "android studio", "python", "node", "dotnet", "terminal", "powershell", "putty", "winscp", "sql", "docker"] },
        new() { Name = "Spiele", Endungen = Launchable, Stichwörter = ["steam", "epic games", "gog", "battle.net", "ubisoft", "origin", "game", "spiel"] },
        new() { Name = "Multimedia", Endungen = Launchable, Stichwörter = ["vlc", "spotify", "obs", "audacity", "photoshop", "gimp", "premiere", "handbrake", "media player", "video", "itunes", "irfanview", "paint"] },
        new() { Name = "Kommunikation", Endungen = Launchable, Stichwörter = ["teams", "zoom", "skype", "discord", "slack", "whatsapp", "telegram", "thunderbird", "signal"] },
        new() { Name = "Hardware und Elektronik", Endungen = Launchable, Stichwörter = ["raspberry", "fritzing", "arduino", "imager", "kicad", "balena", "flash", "vmware", "virtualbox"] },
        new() { Name = "System und Tools", Endungen = Launchable, Stichwörter = ["regedit", "task", "systemsteuerung", "control", "7-zip", "winrar", "notepad", "rechner", "calc", "explorer", "cleaner", "treiber", "defender", "einstellungen"] },
        new() { Name = "Programme", Endungen = [".exe", ".msi", ".appref-ms", ".appx", ".msix"] },
        new() { Name = "Verknüpfungen", Endungen = [".lnk"] },
        new() { Name = "Skripte", Endungen = [".bat", ".cmd", ".ps1", ".vbs", ".py", ".js", ".sh"] },
        new() { Name = "Textdokumente", Endungen = [".txt", ".doc", ".docx", ".odt", ".rtf", ".md", ".log"] },
        new() { Name = "PDF", Endungen = [".pdf"] },
        new() { Name = "Tabellen", Endungen = [".xls", ".xlsx", ".ods", ".csv"] },
        new() { Name = "Präsentationen", Endungen = [".ppt", ".pptx", ".odp"] },
        new() { Name = "Bilder", Endungen = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".ico", ".tif", ".tiff"] },
        new() { Name = "Grafiken", Endungen = [".svg", ".psd", ".ai", ".xcf", ".dwg", ".dxf"] },
        new() { Name = "Audio", Endungen = [".mp3", ".wav", ".flac", ".ogg", ".m4a", ".aac"] },
        new() { Name = "Video", Endungen = [".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm"] },
        new() { Name = "Archive", Endungen = [".zip", ".7z", ".rar", ".tar", ".gz", ".iso"] },
        new() { Name = "Webseiten", Endungen = [".url", ".html", ".htm"] },
        new() { Name = "Quellcode und Projekte", Endungen = [".cs", ".sln", ".csproj", ".cpp", ".h", ".java", ".json", ".xml", ".yml", ".yaml"] },
    ];

    /// <summary>Gruppennamen für Ordner, Ordner-Kacheln und Web-Links (leer = Gruppe nicht verwenden: dann „Sonstiges“).</summary>
    public string Ordner { get; set; } = "Ordner";
    public string OrdnerKacheln { get; set; } = "Ordner-Kacheln";
    public string WebLinks { get; set; } = "Web-Links";

    /// <summary>Unbekannte Endung; {0} wird durch die Endung ersetzt. Ohne {0} landen alle in einer Gruppe.</summary>
    public string UnbekannteEndung { get; set; } = "Sonstige ({0})";
    public string OhneEndung { get; set; } = "Sonstiges";

    public string GroupFor(Tile tile)
    {
        var name = tile.Kind switch
        {
            TileKind.Stack => OrdnerKacheln,
            TileKind.Folder => Ordner,
            TileKind.Url => WebLinks,
            _ => null,
        };
        if (tile.Kind is TileKind.Stack or TileKind.Folder or TileKind.Url)
        {
            return string.IsNullOrWhiteSpace(name) ? OhneEndung : name;
        }
        var ext = Path.GetExtension(tile.Target).ToLowerInvariant();
        foreach (var rule in Gruppen)
        {
            var keywordOk = rule.Stichwörter.Count == 0
                || rule.Stichwörter.Any(k => tile.Name.Contains(k, StringComparison.OrdinalIgnoreCase)
                    || tile.Target.Contains(k, StringComparison.OrdinalIgnoreCase));
            if (keywordOk && rule.Endungen.Any(x => string.Equals(x.StartsWith('.') ? x : "." + x, ext, StringComparison.OrdinalIgnoreCase)))
            {
                return rule.Name;
            }
        }
        return ext.Length > 1 ? string.Format(UnbekannteEndung, ext) : OhneEndung;
    }

    /// <summary>Sortierschlüssel: Regeln in Dateireihenfolge, dann Ordner, Ordner-Kacheln, Web-Links, Rest.</summary>
    public int Rank(string name)
    {
        var index = Gruppen.FindIndex(r => r.Name == name);
        if (index >= 0) return index;
        index = Array.IndexOf([Ordner, OrdnerKacheln, WebLinks], name);
        return index >= 0 ? Gruppen.Count + index : Gruppen.Count + 3;
    }
}
