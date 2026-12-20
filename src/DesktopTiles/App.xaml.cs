using System.Windows;

namespace DesktopTiles;

/// <summary>
/// Einstiegspunkt der Anwendung. Das Programm läuft nur einmal (Singleton): Ein zweiter Start holt das Fenster der
/// laufenden Instanz nach vorn und beendet sich sofort. Deshalb öffnet diese Klasse das Hauptfenster selbst,
/// statt es über StartupUri im XAML zu öffnen.
/// </summary>
public partial class App : Application
{
    /// <summary>Eindeutiger Name der Einzelinstanz-Sperre.</summary>
    private const string InstanceName = "CS_001.01_DesktopTiles";

    /// <summary>Hält die Sperre, solange das Programm läuft.</summary>
    private SingleInstance? _single;

    /// <summary>Prüft, ob schon eine Instanz läuft; wenn nicht, wird das Hauptfenster geöffnet.</summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Beim Neustart durch das Programm selbst („--restart“, z. B. beim Wechsel zwischen Fenster und Desktop-Modus)
        // kurz auf das Ende der alten Instanz warten.
        var wait = e.Args.Contains("--restart") ? TimeSpan.FromSeconds(10) : (TimeSpan?)null;
        _single = SingleInstance.TryAcquire(InstanceName, wait);
        if (_single is null)
        {
            Shutdown();   // Es läuft schon eine Instanz; sie wurde benachrichtigt.
            return;
        }
        _single.ShowRequested += () => Dispatcher.BeginInvoke(ShowExisting);

        new MainWindow().Show();
    }

    /// <summary>Holt das Fenster dieser Instanz nach vorn, wenn ein zweiter Start darum bittet.</summary>
    private void ShowExisting()
    {
        if (MainWindow is not { } window)
        {
            return;
        }
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }
        window.Show();
        window.Activate();
    }

    /// <summary>Gibt die Einzelinstanz-Sperre frei.</summary>
    protected override void OnExit(ExitEventArgs e)
    {
        _single?.Dispose();
        base.OnExit(e);
    }
}
