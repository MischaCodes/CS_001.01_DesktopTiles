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
