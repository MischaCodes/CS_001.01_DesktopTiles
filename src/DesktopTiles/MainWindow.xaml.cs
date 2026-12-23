// Hauptfenster von DesktopTiles. Es zeigt Gruppen mit Kacheln, startet Programme, Dateien, Ordner und Web-Links
// und kann als Fenster oder fest auf dem Desktop (hinter allen anderen Fenstern) laufen.
// Aufbau der Datei: Desktop-Modus · Ordner-Kacheln (Navigation) · Starten · Gruppen · Automatisch gruppieren ·
// Kacheln · Drag & Drop.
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
    // Die angezeigten Gruppen auf der obersten Ebene. Änderungen an der Liste erscheinen sofort in der Oberfläche.
    private readonly ObservableCollection<TileGroupView> _groups = [];

    /// <summary>
    /// Lädt Einstellungen und Kacheln und baut die Anzeige auf. Im Desktop-Modus wird das Fenster vor dem
    /// Anzeigen durchsichtig und rahmenlos gemacht, denn das lässt sich danach nicht mehr ändern.
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();
        _settings = Storage.LoadSettings();
        if (_settings.DesktopMode)
        {
            // Muss vor dem Anzeigen geschehen: durchsichtiges, rahmenloses Fenster direkt auf dem Desktop.
            // (Nur ein fast durchsichtiger Hintergrund – Alpha 1 – fängt Mausklicks ab; ein völlig durchsichtiger würde sie durchlassen.)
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
        // Verliert das Fenster den Fokus, geht es im Desktop-Modus wieder hinter alle anderen Fenster.
        Deactivated += (_, _) => SendToBottom();
        ApplyTileSize();
        // Der Desktop-Modus braucht das Fenster-Handle, das erst nach SourceInitialized existiert.
        SourceInitialized += (_, _) => ApplyDesktopMode(_settings.DesktopMode);
        ContentRendered += (_, _) => SendToBottom();
    }

    // ---- Desktop-Modus --------------------------------------------------

    // Konstanten der Windows-Funktion SetWindowPos: Zielposition in der Fensterreihenfolge (ganz unten, immer oben,
    // nicht mehr immer oben) und Schalter (Größe/Position nicht ändern, nicht aktivieren).
    private static readonly IntPtr HwndBottom = new(1), HwndTopmost = new(-1), HwndNoTopmost = new(-2);
    private const uint SwpNoSize = 0x1, SwpNoMove = 0x2, SwpNoActivate = 0x10;

    // FindWindow: sucht ein Fenster nach Klassenname (hier das Desktop-Fenster „Progman“).
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string cls, string? title);

    // SetWindowPos: ändert Position in der Fensterreihenfolge (Z-Reihenfolge) und Größe.
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    // GetWindow: liefert das Nachbarfenster in der Z-Reihenfolge (GwHwndPrev = das darüberliegende).
    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);

    private const uint GwHwndPrev = 3;

    /// <summary>
    /// Win+D bringt das Desktop-Fenster (Progman) nach vorn und damit vor unser Fenster. Ein Zeitgeber legt
    /// uns deshalb regelmäßig wieder direkt über den Desktop, solange wir nicht gerade benutzt werden.
    /// </summary>
    // Zeitgeber alle 300 ms; „topmost“ merkt sich, ob wir gerade bewusst über allem liegen.
    private void StartDesktopWatch()
    {
        var topmost = false;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        timer.Tick += (_, _) =>
        {
            // Nichts tun, solange wir benutzt werden, das Fenster noch nicht existiert oder es kein Desktop-Fenster gibt.
            var handle = new WindowInteropHelper(this).Handle;
            var desktop = FindWindow("Progman", null);
            if (IsActive || handle == IntPtr.Zero || desktop == IntPtr.Zero)
            {
                return;
            }
            // Desktop im Vordergrund (nach Win+D) = Desktop-Fenster liegt über uns und ist aktiv.
            // Klassenname des Vordergrundfensters: „Progman“ oder „WorkerW“ bedeutet, dass der Desktop selbst aktiv ist.
            var cls = new System.Text.StringBuilder(64);
            _ = GetClassName(GetForegroundWindow(), cls, cls.Capacity);
            var desktopActive = cls.ToString() is "Progman" or "WorkerW";
            if (!topmost)
            {
                // Prüfen, ob das Desktop-Fenster über uns liegt, indem wir in der Z-Reihenfolge nach oben wandern.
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
                    // Desktop wurde nach vorn geholt (Win+D): vorübergehend ganz nach oben, damit die Kacheln sichtbar bleiben.
                    SetWindowPos(handle, HwndTopmost, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
                    topmost = true;
                }
            }
            else if (!desktopActive)
            {
                // Der Desktop ist nicht mehr im Vordergrund: Sonderstellung aufheben und wieder hinter die Fenster legen.
                SetWindowPos(handle, HwndNoTopmost, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
                topmost = false;
                SendToBottom();
            }
        };
        timer.Start();
    }

    // GetForegroundWindow / GetClassName: Das aktive Fenster und dessen Klassenname.
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder text, int count);

    // Läuft das Fenster im Desktop-Modus? Und die geladenen Einstellungen.
    private bool _desktopMode;
    private readonly Settings _settings;

    // Die drei Kachelgrößen (Wert „TileSize“ in den Einstellungen = Index in dieser Liste).
    // Breite, Höhe, Symbol, Glyphe, Schrift, max. Texthöhe
    private static readonly (string Name, double W, double H, double Icon, double Glyph, double Font, double Label)[] Sizes =
    [
        ("Klein", 80, 70, 28, 24, 11, 28),
        ("Mittel", 94, 84, 34, 28, 12, 32),
        ("Groß", 108, 96, 40, 32, 12, 34),
    ];

    /// <summary>Überträgt die gewählte Kachelgröße als Ressourcen in die Oberfläche und setzt die Häkchen im Menü.</summary>
    private void ApplyTileSize()
    {
        // Index absichern, falls in den Einstellungen ein ungültiger Wert steht.
        var s = Sizes[Math.Clamp(_settings.TileSize, 0, Sizes.Length - 1)];
        var r = Application.Current.Resources;
        r["TileW"] = s.W;
        r["TileH"] = s.H;
        r["IconSize"] = s.Icon;
        r["GlyphSize"] = s.Glyph;
        r["LabelSize"] = s.Font;
        r["LabelMaxH"] = s.Label;
        // Ordner-Kacheln sind größer, damit die 2x2-Vorschau Platz hat.
        r["StackW"] = s.W * 1.5;
        r["StackH"] = s.H * 1.7;
        foreach (var item in new[] { SizeSmall, SizeMedium, SizeLarge })
        {
            item.IsChecked = item.Tag as string == _settings.TileSize.ToString();
        }
    }

    /// <summary>Menü „Kachelgröße“: Größe merken, anwenden und speichern. Die Größe steht im Tag des Menüeintrags.</summary>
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

    /// <summary>Legt das Fenster im Desktop-Modus direkt über das Desktop-Fenster, also hinter alle normalen Fenster.</summary>
    private void SendToBottom()
    {
        if (_desktopMode && new WindowInteropHelper(this).Handle is { } handle && handle != IntPtr.Zero)
        {
            // Direkt über das Desktop-Fenster (Progman) legen, nicht ganz nach unten: HWND_BOTTOM läge
            // sonst dahinter und wäre vom Hintergrundbild verdeckt.
            // (Falls das Desktop-Fenster nicht gefunden wird, ganz nach unten.)
            var desktop = FindWindow("Progman", null);
            SetWindowPos(handle, desktop != IntPtr.Zero ? desktop : HwndBottom, 0, 0, 0, 0,
                SwpNoSize | SwpNoMove | SwpNoActivate);
        }
    }

    /// <summary>Das Infofenster, solange es offen ist.</summary>
    private InfoWindow? _info;

    /// <summary>Menü „Info …“: öffnet die Erklärungen; ist das Fenster schon offen, kommt es nach vorn.</summary>
    private void Info_Click(object sender, RoutedEventArgs e)
    {
        if (_info is not null)
        {
            _info.Activate();
            return;
        }
        // Mit Besitzer: Schließt das Hauptfenster, schließt sich das Infofenster mit.
        _info = new InfoWindow { Owner = this };
        _info.Closed += (_, _) => _info = null;
        _info.Show();
    }

    /// <summary>Menü „Auf Desktop“ / „Als Fenster“: Einstellung ändern und das Programm neu starten.</summary>
    private void DesktopMode_Click(object sender, RoutedEventArgs e)
    {
        // Transparenz lässt sich nur vor dem Anzeigen des Fensters ändern: Einstellung speichern, neu starten.
        _settings.DesktopMode = !_desktopMode;
        SaveBounds();
        Storage.SaveSettings(_settings);
        // Neue Instanz starten und diese beenden; die neue liest die geänderte Einstellung beim Start.
        if (Environment.ProcessPath is { } exe)
        {
            // „--restart“: Die neue Instanz wartet kurz, bis diese die Einzelinstanz-Sperre freigegeben hat.
            Process.Start(new ProcessStartInfo(exe, "--restart") { UseShellExecute = true });
        }
        Application.Current.Shutdown();
    }

    /// <summary>Stellt gespeicherte Position und Größe wieder her – nur, wenn sie noch auf einem vorhandenen Bildschirm liegt.</summary>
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

    /// <summary>Merkt sich Position und Größe (nur im Desktop-Modus und nur bei normalem Fenster, nicht minimiert).</summary>
    private void SaveBounds()
    {
        if (_desktopMode && WindowState == WindowState.Normal)
        {
            (_settings.Left, _settings.Top, _settings.Width, _settings.Height) = (Left, Top, Width, Height);
        }
    }

    /// <summary>Beim Schließen die Fensterposition sichern.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        SaveBounds();
        if (_desktopMode)
        {
            Storage.SaveSettings(_settings);
        }
        base.OnClosing(e);
    }

    /// <summary>Im Desktop-Modus lässt sich das rahmenlose Fenster an der Überschrift verschieben (nicht über Knöpfen).</summary>
    private void Header_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_desktopMode && e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not System.Windows.Controls.Primitives.ButtonBase)
        {
            DragMove();
        }
    }

    // ---- Ordner-Kacheln: Navigation -------------------------------------

    // Der Weg durch verschachtelte Ordner-Kacheln: leer = oberste Ebene, sonst die geöffneten Ordner-Kacheln nacheinander.
    private readonly List<TileView> _path = [];

    /// <summary>
    /// Zeigt die aktuelle Ebene an: die Gruppen der obersten Ebene oder den Inhalt der zuletzt geöffneten Ordner-Kachel.
    /// Menüpunkte für Gruppen sind nur auf der obersten Ebene sichtbar.
    /// </summary>
    private void ShowCurrent()
    {
        GroupList.ItemsSource = _path.Count == 0 ? _groups : new[] { _path[^1].Content! };
        BackButton.Visibility = _path.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var top = _path.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        MenuAddGroup.Visibility = top;
        MenuAutoSeparator.Visibility = top;
        MenuAutoNew.Visibility = top;
        MenuAutoExtend.Visibility = top;
        MenuGrouping.Visibility = top;
        MenuClearAll.Visibility = top;
        MenuRestore.Visibility = top;
        // Überschrift als Pfad, z. B. „Meine Programme › Büro › Office“.
        HeadingText.Text = string.Join(" › ", _path.Select(t => t.Name).Prepend(_settings.Title));
    }

    /// <summary>Eine Ebene zurück (Zurück-Pfeil).</summary>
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

    /// <summary>Speichert alle Gruppen mit ihren Kacheln.</summary>
    private void Save() => Storage.Save(_groups.Select(g => g.Group));

    /// <summary>Liefert das Datenobjekt, das hinter dem angeklickten Element steht (z. B. die Kachel hinter einer Schaltfläche).</summary>
    private static T? Context<T>(object sender) where T : class =>
        (sender as FrameworkElement)?.DataContext as T;

    // ---- Starten --------------------------------------------------------

    /// <summary>Klick auf eine Kachel: Ordner-Kacheln öffnen, alles andere mit dem zugeordneten Programm starten.</summary>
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
            // UseShellExecute: Windows öffnet Dateien, Ordner und Web-Adressen mit dem dafür eingestellten Programm.
            Process.Start(new ProcessStartInfo(view.Tile.Target) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, $"„{view.Name}“ lässt sich nicht öffnen:\n{ex.Message}",
                Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Esc: eine Ebene zurück, auf der obersten Ebene das Fenster schließen.</summary>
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

    /// <summary>Menü „Neue Gruppe“.</summary>
    private void AddGroup_Click(object sender, RoutedEventArgs e)
    {
        if (InputDialog.Ask(this, "Neue Gruppe", "Name der Gruppe:") is not { } name)
        {
            return;
        }
        _groups.Add(new TileGroupView(new TileGroup { Name = name }));
        Save();
    }

    /// <summary>Klick auf die Überschrift: Titel des Fensters ändern.</summary>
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

    /// <summary>Gruppe umbenennen (nur auf der obersten Ebene).</summary>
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

    /// <summary>Gruppe löschen; bei Gruppen mit Kacheln wird vorher nachgefragt. Es bleibt immer mindestens eine Gruppe.</summary>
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

    /// <summary>Name der Standardgruppe, in die neue Kacheln und leere Bestände kommen.</summary>
    private const string DefaultGroup = "Allgemein";

    // Die Regeln stehen in gruppierung.json (Datenordner) und werden bei jedem Gruppieren neu gelesen.
    private GroupingRules _rules = new();

    /// <summary>Gruppenname einer Kachel nach den aktuellen Regeln.</summary>
    private string TypeGroupName(Tile tile) => _rules.GroupFor(tile);

    /// <summary>Namen aller Gruppen, die für die Kacheln gebraucht werden: ohne Doppelte, in der Reihenfolge der Regeln.</summary>
    private IEnumerable<string> GroupNamesFor(IEnumerable<Tile> tiles) =>
        tiles.Select(TypeGroupName).Distinct().OrderBy(_rules.Rank).ThenBy(n => n, StringComparer.CurrentCultureIgnoreCase);

    /// <summary>Öffnet die Datei mit den Gruppierregeln im Standardeditor.</summary>
    private void EditGrouping_Click(object sender, RoutedEventArgs e)
    {
        Storage.LoadGrouping(); // legt die Datei mit den Standardwerten an, falls sie fehlt
        Process.Start(new ProcessStartInfo(Storage.GroupingFile) { UseShellExecute = true });
    }

    /// <summary>Ersetzt den gesamten Bestand durch die übergebenen Gruppen: Anzeige neu aufbauen und speichern.</summary>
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
        _rules = Storage.LoadGrouping();
        // Sicherheitsabfrage; danach wird vor jeder Änderung eine Sicherung angelegt. Schlägt sie fehl, bleibt alles unverändert.
        if (MessageBox.Show(this, "Alle Kacheln nach Dateityp neu gruppieren? Die bisherigen Gruppen entfallen, vorher wird eine Sicherung angelegt.",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }
        try
        {
            Storage.Backup(_groups.Select(g => g.Group));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Die Sicherung ist fehlgeschlagen, es wurde nichts geändert:\n{ex.Message}",
                Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        // Alle Kacheln einsammeln und je Gruppenname (in Regelreihenfolge) zu neuen Gruppen zusammenfassen.
        var tiles = _groups.SelectMany(g => g.Group.Tiles).ToList();
        var result = new List<TileGroup>();
        foreach (var name in GroupNamesFor(tiles))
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
        _rules = Storage.LoadGrouping();
        var groups = _groups.Select(g => g.Group).ToList();
        // „Erweitern“ fasst nur die Gruppe „Allgemein“ an; die anderen Gruppen bleiben unverändert.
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
        foreach (var name in GroupNamesFor(tiles))
        {
            var members = tiles.Where(t => TypeGroupName(t) == name).ToList();
            if (members.Count == 0) continue;
            // Gibt es die Zielgruppe schon, werden die Kacheln dort angehängt, sonst entsteht sie neu.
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

    /// <summary>Menü „Alles löschen“: nach Rückfrage und Sicherung alle Gruppen und Kacheln entfernen.</summary>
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

    /// <summary>
    /// Legt eine Kachel an. Die Art ergibt sich aus dem Ziel: http(s) = Web-Link, vorhandener Ordner = Ordner, sonst Datei.
    /// </summary>
    /// <param name="group">Zielgruppe.</param>
    /// <param name="target">Pfad oder Web-Adresse.</param>
    /// <param name="name">Anzeigename; null = aus dem Ziel ableiten (Dateiname bzw. Host der Adresse).</param>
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

    /// <summary>Menü „Programm oder Datei hinzufügen“.</summary>
    private void AddFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Programm oder Datei wählen" };
        if (Context<TileGroupView>(sender) is { } group && dialog.ShowDialog(this) == true)
        {
            AddTile(group, dialog.FileName);
        }
    }

    /// <summary>Menü „Ordner hinzufügen“.</summary>
    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Ordner wählen" };
        if (Context<TileGroupView>(sender) is { } group && dialog.ShowDialog(this) == true)
        {
            AddTile(group, dialog.FolderName);
        }
    }

    /// <summary>Menü „Web-Link hinzufügen“; es werden nur http- und https-Adressen akzeptiert.</summary>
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

    /// <summary>Menü „Ordner-Kachel hinzufügen“: eine Kachel, die weitere Kacheln enthält.</summary>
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

    /// <summary>Kachel umbenennen; die Anzeige wird durch eine neue Ansicht ersetzt, damit sich der Name aktualisiert.</summary>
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

    /// <summary>Kachel entfernen; bei Ordner-Kacheln mit Inhalt wird vorher nachgefragt.</summary>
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

    /// <summary>Zeigt die Datei im Explorer (markiert) bzw. öffnet den Ordner. Für Web-Links und Ordner-Kacheln gibt es nichts zu zeigen.</summary>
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

    /// <summary>Verarbeitet etwas, das auf eine Gruppe fallengelassen wurde: Dateien/Ordner oder ein Web-Link.</summary>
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

    // Eigene Datenformate für das Ziehen: Kachel bzw. Gruppe; sie unterscheiden internes Verschieben von Dateien von außen.
    private const string TileFormat = "DesktopTiles.TileView";
    // Position beim Drücken der Maustaste; erst ab einer Mindestdistanz beginnt das Ziehen (sonst wäre jeder Klick ein Ziehen).
    private Point _dragStart;

    private void Tile_PreviewMouseDown(object sender, MouseButtonEventArgs e) =>
        _dragStart = e.GetPosition(null);

    /// <summary>Beginnt das Ziehen einer Kachel, sobald die Maus bei gedrückter Taste weit genug bewegt wurde.</summary>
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

    /// <summary>Kachel oder Datei auf eine Kachel fallengelassen: auf Ordner-Kachel hineinlegen, sonst vor die Kachel einsortieren.</summary>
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

    // Dasselbe Verfahren zum Verschieben ganzer Gruppen (Ziehen am Gruppennamen).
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

    /// <summary>Verschiebt eine Gruppe an eine neue Position; ungültige Ziele werden ignoriert.</summary>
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

    /// <summary>Menü „Gruppe nach oben“.</summary>
    private void MoveGroupUp_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count == 0 && Context<TileGroupView>(sender) is { } group)
        {
            MoveGroup(group, _groups.IndexOf(group) - 1);
        }
    }

    /// <summary>Menü „Gruppe nach unten“.</summary>
    private void MoveGroupDown_Click(object sender, RoutedEventArgs e)
    {
        if (_path.Count == 0 && Context<TileGroupView>(sender) is { } group)
        {
            MoveGroup(group, _groups.IndexOf(group) + 1);
        }
    }

    /// <summary>Etwas auf eine Gruppe fallengelassen: eine Gruppe (verschieben), eine Kachel (umsortieren) oder Dateien/Links (neu anlegen).</summary>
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

    /// <summary>Dateien auf das Fenster: in die geöffnete Ordner-Kachel, sonst in die erste Gruppe.</summary>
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
