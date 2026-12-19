using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Win32;

namespace DesktopTiles;

/// <summary>Hauptfenster: Gruppen mit Kacheln für Programme, Ordner, Dateien und Web-Links.</summary>
public partial class MainWindow : Window
{
    private readonly ObservableCollection<TileGroupView> _groups = [];

    public MainWindow()
    {
        InitializeComponent();
        _settings = Storage.LoadSettings();
        if (_settings.DesktopMode)
        {
            // Muss vor dem Anzeigen geschehen: durchsichtiges, rahmenloses Fenster direkt auf dem Desktop.
            AllowsTransparency = true;
            WindowStyle = WindowStyle.None;
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(1, 0, 0, 0));
            ResizeMode = ResizeMode.CanResizeWithGrip;
            LoadBounds();
        }
        foreach (var group in Storage.Load())
        {
            var view = new TileGroupView(group);
            foreach (var tile in group.Tiles)
            {
                view.Tiles.Add(new TileView(tile, view));
            }
            _groups.Add(view);
        }
        GroupList.ItemsSource = _groups;
        Deactivated += (_, _) => SendToBottom();
        ApplyTileSize();
        SourceInitialized += (_, _) => ApplyDesktopMode(_settings.DesktopMode);
        ContentRendered += (_, _) => SendToBottom();
    }

    // ---- Desktop-Modus --------------------------------------------------

    private static readonly IntPtr HwndBottom = new(1), HwndTopmost = new(-1), HwndNoTopmost = new(-2);
    private const uint SwpNoSize = 0x1, SwpNoMove = 0x2, SwpNoActivate = 0x10;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string cls, string? title);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);

    private const uint GwHwndPrev = 3;

    /// <summary>
    /// Win+D bringt das Desktop-Fenster (Progman) nach vorn und damit vor unser Fenster. Ein Zeitgeber legt
    /// uns deshalb regelmäßig wieder direkt über den Desktop, solange wir nicht gerade benutzt werden.
    /// </summary>
    private void StartDesktopWatch()
    {
        var topmost = false;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        timer.Tick += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            var desktop = FindWindow("Progman", null);
            if (IsActive || handle == IntPtr.Zero || desktop == IntPtr.Zero)
            {
                return;
            }
            // Desktop im Vordergrund (nach Win+D) = Desktop-Fenster liegt über uns und ist aktiv.
            var cls = new System.Text.StringBuilder(64);
            _ = GetClassName(GetForegroundWindow(), cls, cls.Capacity);
            var desktopActive = cls.ToString() is "Progman" or "WorkerW";
            if (!topmost)
            {
                var covered = false;
                for (var h = GetWindow(handle, GwHwndPrev); h != IntPtr.Zero; h = GetWindow(h, GwHwndPrev))
                {
                    if (h == desktop)
                    {
                        covered = true;
                        break;
                    }
                }
                if (covered && desktopActive)
                {
                    SetWindowPos(handle, HwndTopmost, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
                    topmost = true;
                }
            }
            else if (!desktopActive)
            {
                SetWindowPos(handle, HwndNoTopmost, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
                topmost = false;
                SendToBottom();
            }
        };
        timer.Start();
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder text, int count);

    private bool _desktopMode;
    private readonly Settings _settings;

    // Breite, Höhe, Symbol, Glyphe, Schrift, max. Texthöhe
    private static readonly (string Name, double W, double H, double Icon, double Glyph, double Font, double Label)[] Sizes =
    [
        ("Klein", 80, 70, 28, 24, 11, 28),
        ("Mittel", 94, 84, 34, 28, 12, 32),
        ("Groß", 108, 96, 40, 32, 12, 34),
    ];

    private void ApplyTileSize()
    {
        var s = Sizes[Math.Clamp(_settings.TileSize, 0, Sizes.Length - 1)];
        var r = Application.Current.Resources;
        r["TileW"] = s.W;
        r["TileH"] = s.H;
        r["IconSize"] = s.Icon;
        r["GlyphSize"] = s.Glyph;
        r["LabelSize"] = s.Font;
        r["LabelMaxH"] = s.Label;
        r["StackW"] = s.W * 1.5;
        r["StackH"] = s.H * 1.7;
        foreach (var item in new[] { SizeSmall, SizeMedium, SizeLarge })
        {
            item.IsChecked = item.Tag as string == _settings.TileSize.ToString();
        }
    }

    private void SizeItem_Click(object sender, RoutedEventArgs e)
    {
        _settings.TileSize = int.Parse((string)((System.Windows.Controls.MenuItem)sender).Tag);
        ApplyTileSize();
        Storage.SaveSettings(_settings);
    }

    /// <summary>Im Desktop-Modus: ohne Rahmen und Taskleistensymbol, nach Benutzung wieder hinter allen Fenstern.</summary>
    private void ApplyDesktopMode(bool on)
    {
        _desktopMode = on;
        ShowInTaskbar = !on;
        MenuDesktop.Header = on ? "Als Fenster" : "Auf Desktop";
        if (on)
        {
            StartDesktopWatch();
            SendToBottom();
        }
        else
        {
            Activate();
        }
    }

    private void SendToBottom()
    {
        if (_desktopMode && new WindowInteropHelper(this).Handle is { } handle && handle != IntPtr.Zero)
        {
            // Direkt über das Desktop-Fenster (Progman) legen, nicht ganz nach unten: HWND_BOTTOM läge
            // sonst dahinter und wäre vom Hintergrundbild verdeckt.
            var desktop = FindWindow("Progman", null);
            SetWindowPos(handle, desktop != IntPtr.Zero ? desktop : HwndBottom, 0, 0, 0, 0,
                SwpNoSize | SwpNoMove | SwpNoActivate);
        }
    }

    private void DesktopMode_Click(object sender, RoutedEventArgs e)
    {
        // Transparenz lässt sich nur vor dem Anzeigen des Fensters ändern: Einstellung speichern, neu starten.
        _settings.DesktopMode = !_desktopMode;
        SaveBounds();
        Storage.SaveSettings(_settings);
        if (Environment.ProcessPath is { } exe)
        {
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
        }
        Application.Current.Shutdown();
    }

    private void LoadBounds()
    {
        if (_settings is { Left: { } l, Top: { } t, Width: { } w, Height: { } h }
            && l + w > SystemParameters.VirtualScreenLeft + 40 && l < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 40
            && t + h > SystemParameters.VirtualScreenTop + 40 && t < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            (Left, Top, Width, Height) = (l, t, w, h);
        }
    }

    private void SaveBounds()
    {
        if (_desktopMode && WindowState == WindowState.Normal)
        {
            (_settings.Left, _settings.Top, _settings.Width, _settings.Height) = (Left, Top, Width, Height);
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        SaveBounds();
        if (_desktopMode)
        {
            Storage.SaveSettings(_settings);
        }
        base.OnClosing(e);
    }

    private void Header_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_desktopMode && e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not System.Windows.Controls.Primitives.ButtonBase)
        {
            DragMove();
        }
    }

    // ---- Ordner-Kacheln: Navigation -------------------------------------

    private readonly List<TileView> _path = [];

    private void ShowCurrent()
    {
        GroupList.ItemsSource = _path.Count == 0 ? _groups : new[] { _path[^1].Content! };
        BackButton.Visibility = _path.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var top = _path.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        MenuAddGroup.Visibility = top;
        MenuAutoSeparator.Visibility = top;
        MenuAutoNew.Visibility = top;
        MenuAutoExtend.Visibility = top;
        MenuClearAll.Visibility = top;
        MenuRestore.Visibility = top;
        HeadingText.Text = string.Join(" › ", _path.Select(t => t.Name).Prepend(_settings.Title));
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count > 0)
        {
            _path.RemoveAt(_path.Count - 1);
            ShowCurrent();
        }
    }

    /// <summary>Kachel auf den Zurück-Pfeil ziehen: in die Ebene darüber verschieben.</summary>
    private void Back_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(TileFormat) is TileView source && _path.Count > 0)
        {
            MoveTile(source, _path[^1].Group, null);
            e.Handled = true;
        }
    }

    private void Save() => Storage.Save(_groups.Select(g => g.Group));

    private static T? Context<T>(object sender) where T : class =>
        (sender as FrameworkElement)?.DataContext as T;

    // ---- Starten --------------------------------------------------------

    private void Tile_Click(object sender, RoutedEventArgs e)
    {
        if (Context<TileView>(sender) is not { } view)
        {
            return;
        }
        if (view.Content is not null)
        {
            _path.Add(view);
            ShowCurrent();
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(view.Tile.Target) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, $"„{view.Name}“ lässt sich nicht öffnen:\n{ex.Message}",
                Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (_path.Count > 0)
            {
                Back_Click(sender, e);
            }
            else
            {
                Close();
            }
        }
    }

    // ---- Gruppen --------------------------------------------------------

    private void AddGroup_Click(object sender, RoutedEventArgs e)
    {
        if (InputDialog.Ask(this, "Neue Gruppe", "Name der Gruppe:") is not { } name)
        {
            return;
        }
        _groups.Add(new TileGroupView(new TileGroup { Name = name }));
        Save();
    }

    private void Heading_Click(object sender, RoutedEventArgs e)
    {
        if (InputDialog.Ask(this, "Überschrift ändern", "Neue Überschrift:", _settings.Title) is not { } title)
        {
            return;
        }
        _settings.Title = title;
        Storage.SaveSettings(_settings);
        ShowCurrent();
    }

    private void RenameGroup_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count > 0 || Context<TileGroupView>(sender) is not { } group
            || InputDialog.Ask(this, "Gruppe umbenennen", "Neuer Name:", group.Name) is not { } name)
        {
            return;
        }
        group.Group.Name = name;
        var index = _groups.IndexOf(group);
        _groups[index] = group; // löst die Aktualisierung der Anzeige aus
        Save();
    }

    private void DeleteGroup_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count > 0 || Context<TileGroupView>(sender) is not { } group)
        {
            return;
        }
        if (group.Tiles.Count > 0 && MessageBox.Show(this,
                $"Gruppe „{group.Name}“ mit {group.Tiles.Count} Kachel(n) löschen?", Title,
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }
        _groups.Remove(group);
        if (_groups.Count == 0)
        {
            _groups.Add(new TileGroupView(new TileGroup { Name = "Allgemein" }));
        }
        Save();
    }

    // ---- Automatisch gruppieren, alles löschen ---------------------------

    private const string DefaultGroup = "Allgemein";

    private static readonly string[] ProgramExt = [".exe", ".lnk", ".bat", ".cmd", ".msi", ".ps1", ".appref-ms", ".url"];
    private static readonly string[] ImageExt = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".svg", ".webp", ".ico", ".tif", ".tiff"];
    private static readonly string[] MediaExt = [".mp3", ".wav", ".flac", ".mp4", ".mkv", ".avi", ".mov", ".wmv"];
    private static readonly string[] DocExt = [".txt", ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods", ".csv", ".md", ".rtf"];

    /// <summary>Name der Gruppe, in die eine Kachel nach ihrem Dateityp gehört.</summary>
    private static string TypeGroupName(Tile tile)
    {
        if (tile.Kind == TileKind.Stack) return "Ordner-Kacheln";
        if (tile.Kind == TileKind.Folder) return "Ordner";
        if (tile.Kind == TileKind.Url) return "Web-Links";
        var ext = Path.GetExtension(tile.Target).ToLowerInvariant();
        if (ProgramExt.Contains(ext)) return "Programme";
        if (DocExt.Contains(ext)) return "Dokumente";
        if (ImageExt.Contains(ext)) return "Bilder";
        if (MediaExt.Contains(ext)) return "Audio und Video";
        return "Sonstiges";
    }

    private static readonly string[] TypeOrder =
        ["Programme", "Dokumente", "Bilder", "Audio und Video", "Ordner", "Ordner-Kacheln", "Web-Links", "Sonstiges"];

    private void RebuildViews(List<TileGroup> groups)
    {
        if (groups.Count == 0)
        {
            groups.Add(new TileGroup { Name = DefaultGroup });
        }
        _path.Clear();
        _groups.Clear();
        foreach (var group in groups)
        {
            var view = new TileGroupView(group);
            foreach (var tile in group.Tiles)
            {
                view.Tiles.Add(new TileView(tile, view));
            }
            _groups.Add(view);
        }
        ShowCurrent();
        Save();
    }

    /// <summary>Neu: alle Kacheln der obersten Ebene werden nach Typ neu eingeordnet, die bisherigen Gruppen entfallen.</summary>
    private void AutoGroupNew_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count > 0) return;
        if (MessageBox.Show(this, "Alle Kacheln nach Dateityp neu gruppieren? Die bisherigen Gruppen entfallen.",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }
        var tiles = _groups.SelectMany(g => g.Group.Tiles).ToList();
        var result = new List<TileGroup>();
        foreach (var name in TypeOrder)
        {
            var members = tiles.Where(t => TypeGroupName(t) == name).ToList();
            if (members.Count > 0)
            {
                result.Add(new TileGroup { Name = name, Tiles = members });
            }
        }
        RebuildViews(result);
    }

    /// <summary>Erweitern: nur Kacheln der Gruppe „Allgemein“ werden nach Typ einsortiert, andere Gruppen bleiben.</summary>
    private void AutoGroupExtend_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count > 0) return;
        var groups = _groups.Select(g => g.Group).ToList();
        var pool = groups.Where(g => g.Name == DefaultGroup).ToList();
        var tiles = pool.SelectMany(g => g.Tiles).ToList();
        if (tiles.Count == 0)
        {
            MessageBox.Show(this, $"In der Gruppe „{DefaultGroup}“ liegen keine Kacheln zum Einsortieren.",
                Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        foreach (var g in pool)
        {
            g.Tiles = [];
        }
        foreach (var name in TypeOrder)
        {
            var members = tiles.Where(t => TypeGroupName(t) == name).ToList();
            if (members.Count == 0) continue;
            var target = groups.FirstOrDefault(g => g.Name == name);
            if (target is null)
            {
                target = new TileGroup { Name = name };
                groups.Add(target);
            }
            target.Tiles.AddRange(members);
        }
        groups.RemoveAll(g => g.Name == DefaultGroup && g.Tiles.Count == 0);
        RebuildViews(groups);
    }

    private void ClearAll_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count > 0) return;
        var count = _groups.Sum(g => g.Group.Tiles.Count);
        if (MessageBox.Show(this, $"Wirklich alle {_groups.Count} Gruppe(n) mit {count} Kachel(n) löschen?",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }
        string backup;
        try
        {
            backup = Storage.Backup(_groups.Select(g => g.Group));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Die Sicherung ist fehlgeschlagen, es wurde nichts gelöscht:\n{ex.Message}",
                Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        RebuildViews([]);
        MessageBox.Show(this, $"Alles gelöscht. Sicherung:\n{backup}", Title,
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>Lädt eine Sicherung; der aktuelle Stand wird vorher selbst gesichert.</summary>
    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count > 0) return;
        var dialog = new OpenFileDialog
        {
            Title = "Sicherung laden",
            Filter = "Sicherungen (*.json)|*.json",
            InitialDirectory = Directory.Exists(Storage.BackupFolder) ? Storage.BackupFolder : "",
        };
        if (dialog.ShowDialog(this) != true) return;
        var groups = Storage.ReadBackup(dialog.FileName);
        if (groups is null)
        {
            MessageBox.Show(this, "Die Datei ist keine gültige Sicherung.", Title,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (MessageBox.Show(this, $"Sicherung mit {groups.Count} Gruppe(n) laden? Der aktuelle Stand wird vorher gesichert.",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }
        try
        {
            if (_groups.Sum(g => g.Group.Tiles.Count) > 0)
            {
                Storage.Backup(_groups.Select(g => g.Group));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Die Sicherung des aktuellen Stands ist fehlgeschlagen, es wurde nichts geladen:\n{ex.Message}",
                Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        RebuildViews(groups);
    }

    // ---- Kacheln --------------------------------------------------------

    private void AddTile(TileGroupView group, string target, string? name = null)
    {
        var kind = target.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || target.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? TileKind.Url
            : Directory.Exists(target) ? TileKind.Folder : TileKind.File;
        name ??= kind switch
        {
            TileKind.Url => new Uri(target).Host,
            _ => Path.GetFileNameWithoutExtension(target.TrimEnd('\\')) is { Length: > 0 } n
                ? n
                : target,
        };
        var tile = new Tile { Name = name, Target = target, Kind = kind };
        group.Group.Tiles.Add(tile);
        group.Tiles.Add(new TileView(tile, group));
        Save();
    }

    private void AddFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Programm oder Datei wählen" };
        if (Context<TileGroupView>(sender) is { } group && dialog.ShowDialog(this) == true)
        {
            AddTile(group, dialog.FileName);
        }
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Ordner wählen" };
        if (Context<TileGroupView>(sender) is { } group && dialog.ShowDialog(this) == true)
        {
            AddTile(group, dialog.FolderName);
        }
    }

    private void AddLink_Click(object sender, RoutedEventArgs e)
    {
        if (Context<TileGroupView>(sender) is not { } group)
        {
            return;
        }
        var url = InputDialog.Ask(this, "Web-Link", "Adresse (https://…):", "https://");
        if (url is not null && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https")
        {
            AddTile(group, uri.AbsoluteUri);
        }
    }

    private void AddStack_Click(object sender, RoutedEventArgs e)
    {
        if (Context<TileGroupView>(sender) is { } group
            && InputDialog.Ask(this, "Neue Ordner-Kachel", "Name:") is { } name)
        {
            var tile = new Tile { Name = name, Kind = TileKind.Stack, Children = [] };
            group.Group.Tiles.Add(tile);
            group.Tiles.Add(new TileView(tile, group));
            Save();
        }
    }

    private void RenameTile_Click(object sender, RoutedEventArgs e)
    {
        if (Context<TileView>(sender) is not { } view
            || InputDialog.Ask(this, "Kachel umbenennen", "Neuer Name:", view.Name) is not { } name)
        {
            return;
        }
        view.Tile.Name = name;
        if (view.Content is not null)
        {
            view.Content.Group.Name = name;
        }
        var index = view.Group.Tiles.IndexOf(view);
        view.Group.Tiles[index] = new TileView(view.Tile, view.Group, view.Content);
        Save();
    }

    private void RemoveTile_Click(object sender, RoutedEventArgs e)
    {
        if (Context<TileView>(sender) is not { } view)
        {
            return;
        }
        if (view.Tile.Children is { Count: > 0 } children && MessageBox.Show(this,
                $"Ordner-Kachel „{view.Name}“ mit {children.Count} Kachel(n) entfernen?", Title,
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }
        view.Group.Group.Tiles.Remove(view.Tile);
        view.Group.Tiles.Remove(view);
        Save();
    }

    private void OpenLocation_Click(object sender, RoutedEventArgs e)
    {
        if (Context<TileView>(sender) is not { } view || view.Tile.Kind is TileKind.Url or TileKind.Stack)
        {
            return;
        }
        var target = view.Tile.Target;
        var arguments = view.Tile.Kind == TileKind.Folder ? $"\"{target}\"" : $"/select,\"{target}\"";
        Process.Start(new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = true });
    }

    // ---- Drag & Drop ----------------------------------------------------

    private void DropFiles(DragEventArgs e, TileGroupView group)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            foreach (var path in paths)
            {
                AddTile(group, path);
            }
        }
        else if ((e.Data.GetData(DataFormats.UnicodeText) ?? e.Data.GetData(DataFormats.Text)) is string text
            && Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            // Link aus der Adresszeile oder von einer Webseite.
            AddTile(group, uri.AbsoluteUri);
        }
    }

    private const string TileFormat = "DesktopTiles.TileView";
    private Point _dragStart;

    private void Tile_PreviewMouseDown(object sender, MouseButtonEventArgs e) =>
        _dragStart = e.GetPosition(null);

    private void Tile_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || Context<TileView>(sender) is not { } view)
        {
            return;
        }
        var delta = e.GetPosition(null) - _dragStart;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }
        DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(TileFormat, view), DragDropEffects.Move);
    }

    /// <summary>Verschiebt eine Kachel an die Position <paramref name="index"/> der Zielgruppe (null = Ende).</summary>
    private void MoveTile(TileView source, TileGroupView target, int? index)
    {
        var oldIndex = source.Group.Tiles.IndexOf(source);
        if (oldIndex < 0)
        {
            return;
        }
        source.Group.Group.Tiles.Remove(source.Tile);
        source.Group.Tiles.RemoveAt(oldIndex);
        var newIndex = Math.Clamp(index ?? target.Tiles.Count, 0, target.Tiles.Count);
        target.Group.Tiles.Insert(newIndex, source.Tile);
        target.Tiles.Insert(newIndex, new TileView(source.Tile, target, source.Content));
        Save();
    }

    private void Tile_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(TileFormat) is TileView source && Context<TileView>(sender) is { } target)
        {
            if (source != target)
            {
                if (target.Content is not null)
                {
                    MoveTile(source, target.Content, null); // auf Ordner-Kachel: hineinlegen
                }
                else
                {
                    MoveTile(source, target.Group, target.Group.Tiles.IndexOf(target));
                }
            }
            e.Handled = true;
        }
        else if (Context<TileView>(sender) is { Content: { } content })
        {
            DropFiles(e, content); // Dateien/Links direkt in eine Ordner-Kachel
            e.Handled = true;
        }
    }

    private const string GroupFormat = "DesktopTiles.GroupView";
    private Point _groupDragStart;

    private void GroupName_PreviewMouseDown(object sender, MouseButtonEventArgs e) =>
        _groupDragStart = e.GetPosition(null);

    private void GroupName_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _path.Count > 0
            || Context<TileGroupView>(sender) is not { } group)
        {
            return;
        }
        var delta = e.GetPosition(null) - _groupDragStart;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }
        DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(GroupFormat, group), DragDropEffects.Move);
    }

    private void MoveGroup(TileGroupView group, int newIndex)
    {
        var oldIndex = _groups.IndexOf(group);
        if (oldIndex < 0 || newIndex < 0 || newIndex >= _groups.Count || newIndex == oldIndex)
        {
            return;
        }
        _groups.Move(oldIndex, newIndex);
        Save();
    }

    private void MoveGroupUp_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count == 0 && Context<TileGroupView>(sender) is { } group)
        {
            MoveGroup(group, _groups.IndexOf(group) - 1);
        }
    }

    private void MoveGroupDown_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count == 0 && Context<TileGroupView>(sender) is { } group)
        {
            MoveGroup(group, _groups.IndexOf(group) + 1);
        }
    }

    private void Group_Drop(object sender, DragEventArgs e)
    {
        if (Context<TileGroupView>(sender) is not { } group)
        {
            return;
        }
        if (e.Data.GetData(GroupFormat) is TileGroupView movedGroup)
        {
            if (_path.Count == 0)
            {
                MoveGroup(movedGroup, _groups.IndexOf(group));
            }
        }
        else if (e.Data.GetData(TileFormat) is TileView source)
        {
            MoveTile(source, group, null);
        }
        else
        {
            DropFiles(e, group);
        }
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (_path.Count > 0)
        {
            DropFiles(e, _path[^1].Content!);
        }
        else if (_groups.Count > 0)
        {
            DropFiles(e, _groups[0]);
        }
    }
}
