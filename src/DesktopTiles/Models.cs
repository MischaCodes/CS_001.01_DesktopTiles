using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json.Serialization;
using System.Windows.Media;

namespace DesktopTiles;

/// <summary>Art des Ziels einer Kachel.</summary>
public enum TileKind
{
    File,
    Folder,
    Url,
    /// <summary>Ordner-Kachel: enthält weitere Kacheln (beliebig tief).</summary>
    Stack,
}

/// <summary>Eine Kachel: Programm, Datei, Ordner oder Web-Link.</summary>
public class Tile
{
    public string Name { get; set; } = "";
    public string Target { get; set; } = "";
    public TileKind Kind { get; set; }

    /// <summary>Unterkacheln einer Ordner-Kachel.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Tile>? Children { get; set; }
}

/// <summary>Eine Gruppe von Kacheln, wie im Startmenü eine Kategorie.</summary>
public class TileGroup
{
    public string Name { get; set; } = "";
    public List<Tile> Tiles { get; set; } = [];
}

/// <summary>Anzeigeobjekt einer Kachel mit Symbol.</summary>
public class TileView : INotifyPropertyChanged
{
    public TileView(Tile tile, TileGroupView group, TileGroupView? content = null)
    {
        Tile = tile;
        Group = group;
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

    public Tile Tile { get; }
    public TileGroupView Group { get; }

    /// <summary>Nur bei Ordner-Kacheln: der Inhalt als Gruppe.</summary>
    public TileGroupView? Content { get; }
    public bool IsStack => Content is not null;

    /// <summary>Die ersten vier Unterkacheln für die 2x2-Vorschau.</summary>
    public IEnumerable<TileView> PreviewTiles => Content?.Tiles.Take(4) ?? [];

    public event PropertyChangedEventHandler? PropertyChanged;
    public string Hint => Tile.Kind == TileKind.Stack
        ? $"Ordner-Kachel ({Tile.Children?.Count ?? 0})"
        : Tile.Target;
    public string Name => Tile.Name;
    public ImageSource? Icon { get; }
    public string Glyph => Tile.Kind switch
    {
        TileKind.Folder => "📁",
        TileKind.Url => "🌐",
        TileKind.Stack => "🗂",
        _ => "▫",
    };
    public bool HasIcon => Icon is not null;
    public bool HasNoIcon => Icon is null;
}

/// <summary>Anzeigeobjekt einer Gruppe.</summary>
public class TileGroupView(TileGroup group)
{
    public TileGroup Group { get; } = group;
    public string Name => Group.Name;
    public ObservableCollection<TileView> Tiles { get; } = [];
}
