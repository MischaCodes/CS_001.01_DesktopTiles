using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopTiles;

/// <summary>Holt das Windows-Symbol zu einer Datei für die Kachel.</summary>
public static class IconLoader
{
    public static ImageSource? Load(Tile tile)
    {
        if (tile.Kind != TileKind.File || !File.Exists(tile.Target))
        {
            return null;
        }
        try
        {
            using var icon = IsShortcut(tile.Target) ? ShortcutIcon(tile.Target) : Icon.ExtractAssociatedIcon(tile.Target);
            if (icon is null)
            {
                return null;
            }
            var source = Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static bool IsShortcut(string path) =>
        path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string file, int index, IntPtr[]? large, IntPtr[]? small, uint count);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    /// <summary>
    /// Symbol einer Verknüpfung ohne den Verknüpfungspfeil: erst das in der Verknüpfung hinterlegte Symbol,
    /// dann das des Ziels, zuletzt das der .lnk-Datei selbst.
    /// </summary>
    private static Icon? ShortcutIcon(string lnk)
    {
        try
        {
            if (Type.GetTypeFromProgID("WScript.Shell") is { } type
                && Activator.CreateInstance(type) is { } shell)
            {
                dynamic link = ((dynamic)shell).CreateShortcut(lnk);
                string location = link.IconLocation ?? "";
                string target = link.TargetPath ?? "";
                var comma = location.LastIndexOf(',');
                var file = Environment.ExpandEnvironmentVariables(comma > 0 ? location[..comma] : location).Trim('"');
                _ = int.TryParse(comma > 0 ? location[(comma + 1)..] : "0", out var index);
                if (file.Length > 0 && File.Exists(file) && FromFile(file, index) is { } own)
                {
                    return own;
                }
                if (target.Length > 0 && File.Exists(target))
                {
                    return Icon.ExtractAssociatedIcon(target);
                }
            }
        }
        catch (Exception)
        {
            // Fällt auf die .lnk-Datei zurück.
        }
        return Icon.ExtractAssociatedIcon(lnk);
    }

    private static Icon? FromFile(string file, int index)
    {
        var large = new IntPtr[1];
        if (ExtractIconEx(file, index, large, null, 1) < 1 || large[0] == IntPtr.Zero)
        {
            return null;
        }
        try
        {
            return (Icon)Icon.FromHandle(large[0]).Clone();
        }
        finally
        {
            DestroyIcon(large[0]);
        }
    }
}
