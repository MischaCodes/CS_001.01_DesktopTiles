// Datenmodell von DesktopTiles. Zwei Ebenen:
//  - Speicherobjekte (Tile, TileGroup): werden als JSON gespeichert, enthalten nur Daten.
//  - Anzeigeobjekte (TileView, TileGroupView): umhüllen die Speicherobjekte für die Oberfläche (Symbol, Vorschau, Änderungsmeldungen).
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json.Serialization;
using System.Windows.Media;

namespace DesktopTiles;

/// <summary>Art des Ziels einer Kachel.</summary>
public enum TileKind
{
    // Programm oder Datei; wird mit dem zugeordneten Windows-Programm geöffnet.
    File,
    // Ordner im Dateisystem; wird im Explorer geöffnet.
    Folder,
    // Web-Link; wird im Standardbrowser geöffnet.
    Url,
    /// <summary>Ordner-Kachel: enthält weitere Kacheln (beliebig tief).</summary>
    Stack,
}

/// <summary>Eine Kachel: Programm, Datei, Ordner oder Web-Link.</summary>
public class Tile
{
    /// <summary>Anzeigename der Kachel.</summary>
    public string Name { get; set; } = "";
    /// <summary>Ziel: Dateipfad, Ordnerpfad oder Web-Adresse (bei Ordner-Kacheln leer).</summary>
    public string Target { get; set; } = "";
    /// <summary>Art des Ziels.</summary>
    public TileKind Kind { get; set; }

    /// <summary>Unterkacheln einer Ordner-Kachel.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Tile>? Children { get; set; }
}

/// <summary>Eine Gruppe von Kacheln, wie im Startmenü eine Kategorie.</summary>
public class TileGroup
{
    /// <summary>Name der Gruppe (Überschrift).</summary>
    public string Name { get; set; } = "";
    /// <summary>Die Kacheln dieser Gruppe in Anzeigereihenfolge.</summary>
    public List<Tile> Tiles { get; set; } = [];
}

/// <summary>Anzeigeobjekt einer Kachel mit Symbol.</summary>
public class TileView : INotifyPropertyChanged
{
    /// <summary>Erstellt die Anzeige einer Kachel samt Symbol; bei Ordner-Kacheln auch die Anzeige des Inhalts.</summary>
    /// <param name="tile">Die Kachel.</param>
    /// <param name="group">Die Gruppe, in der die Kachel angezeigt wird.</param>
    /// <param name="content">Bereits vorhandene Anzeige des Inhalts (Ordner-Kachel); null = neu aufbauen.</param>
    public TileView(Tile tile, TileGroupView group, TileGroupView? content = null)
    {
        Tile = tile;
        Group = group;
        // Das Symbol wird einmalig beim Erstellen geladen (nur für Dateien; sonst null und es erscheint ein Zeichen).
        Icon = IconLoader.Load(tile);
        if (tile.Kind == TileKind.Stack)
        {
            // Der Inhalt teilt sich die Liste Tile.Children, so speichert er sich automatisch mit.
            tile.Children ??= [];
            Content = content ?? new TileGroupView(new TileGroup { Name = tile.Name, Tiles = tile.Children });
            if (content is null)
            {
                foreach (var child in tile.Children)
                {
                    Content.Tiles.Add(new TileView(child, Content));
                }
            }
            // Vorschau und Tooltip aktuell halten, wenn der Inhalt sich ändert.
            Content.Tiles.CollectionChanged += (_, _) =>
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PreviewTiles)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Hint)));
            };
        }
    }

    /// <summary>Die zugrunde liegende Kachel.</summary>
    public Tile Tile { get; }
    /// <summary>Die Gruppe, in der die Kachel angezeigt wird.</summary>
    public TileGroupView Group { get; }

    /// <summary>Nur bei Ordner-Kacheln: der Inhalt als Gruppe.</summary>
    public TileGroupView? Content { get; }
    /// <summary>Ist es eine Ordner-Kachel?</summary>
    public bool IsStack => Content is not null;

    /// <summary>Die ersten vier Unterkacheln für die 2x2-Vorschau.</summary>
    public IEnumerable<TileView> PreviewTiles => Content?.Tiles.Take(4) ?? [];

    /// <summary>Meldet der Oberfläche Änderungen (Vorschau und Tooltip einer Ordner-Kachel).</summary>
    public event PropertyChangedEventHandler? PropertyChanged;
    /// <summary>Tooltip: bei Ordner-Kacheln die Anzahl der Einträge, sonst das Ziel.</summary>
    public string Hint => Tile.Kind == TileKind.Stack
        ? $"Ordner-Kachel ({Tile.Children?.Count ?? 0})"
        : Tile.Target;
    /// <summary>Anzeigename.</summary>
    public string Name => Tile.Name;
    /// <summary>Windows-Symbol der Datei, oder null, wenn es keines gibt.</summary>
    public ImageSource? Icon { get; }
    /// <summary>Ersatzzeichen (Emoji), wenn die Kachel kein Windows-Symbol hat.</summary>
    public string Glyph => Tile.Kind switch
    {
        TileKind.Folder => "📁",
        TileKind.Url => "🌐",
        TileKind.Stack => "🗂",
        _ => "▫",
    };
    // Hilfswerte für die Oberfläche: Symbol anzeigen bzw. Ersatzzeichen anzeigen.
    public bool HasIcon => Icon is not null;
    public bool HasNoIcon => Icon is null;
}

/// <summary>Anzeigeobjekt einer Gruppe.</summary>
// Primärkonstruktor: Die Gruppe wird beim Erstellen übergeben und steht unverändert zur Verfügung.
public class TileGroupView(TileGroup group)
{
    /// <summary>Die zugrunde liegende Gruppe.</summary>
    public TileGroup Group { get; } = group;
    public string Name => Group.Name;
    /// <summary>Die angezeigten Kacheln; die Liste meldet Änderungen automatisch an die Oberfläche.</summary>
    public ObservableCollection<TileView> Tiles { get; } = [];
}
