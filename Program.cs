using System.Windows;
using System.Windows.Threading;
using Ilot.Services;
using Ilot.SettingsUi;
using Microsoft.Win32;

namespace Ilot;

public static class Program
{
    const string QuitSignal = @"Local\Ilot.Quit", SettingsSignal = @"Local\Ilot.Settings";

    [STAThread]
    public static void Main(string[] args)
    {
        // --quit: close the running instance. --restore: repair the taskbar after a hard kill.
        if (args.Contains("--quit"))
        {
            if (EventWaitHandle.TryOpenExisting(QuitSignal, out var running)) running.Set();
            return;
        }
        if (args.Contains("--restore")) { TaskbarStyler.Restore(); return; }
        if (args.Contains("--enable-startup")) { StartupEntry.Enabled = true; return; } // used by the installer

        using var mutex = new Mutex(true, @"Local\Ilot.Instance", out bool first);
        if (!first) // already running: just bring up its settings
        {
            if (EventWaitHandle.TryOpenExisting(SettingsSignal, out var show)) show.Set();
            return;
        }
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitSignal);
        using var openSettings = new EventWaitHandle(false, EventResetMode.AutoReset, SettingsSignal);

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        // Normally set by Run: without it, async work started by the constructors would resume on another thread.
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.Dark.xaml"),
        });
        // A display glitch must not close the app.
        app.DispatcherUnhandledException += (_, e) => { Log.Write(e.Exception); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { TaskbarStyler.Restore(); Log.Write(e.ExceptionObject); };

        StartupEntry.Repair();
        var settings = SettingsStore.Default.Load();
        Lang.Use(settings.Language);
        var media = new MediaService();
        var notifications = new NotificationService();
        using var cts = new CancellationTokenSource();

        using var taskbar = new TaskbarStyler(settings);
        var island = new IslandWindow(settings, media, notifications);
        SettingsWindow? window = null;

        island.QuitRequested += app.Shutdown;
        island.SettingsRequested += () =>
        {
            if (window != null)
            {
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Activate();
                return;
            }
            window = new SettingsWindow(settings, () =>
            {
                SettingsStore.Default.Save(settings);
                taskbar.ApplySettings();
                island.ApplySettings();
            }, app.Shutdown);
            window.Closed += (_, _) => window = null;
            window.Show();
            window.Activate();
        };
        if (args.Contains("--settings")) app.Dispatcher.BeginInvoke(island.OpenSettings);

        ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => app.Dispatcher.BeginInvoke(() => app.Shutdown()), null, -1, true);
        ThreadPool.RegisterWaitForSingleObject(openSettings, (_, _) => app.Dispatcher.BeginInvoke(island.OpenSettings), null, -1, false);
        SystemEvents.SessionEnding += (_, _) => TaskbarStyler.Restore();
        _ = Task.Run(media.StartAsync).ContinueWith(t => Log.Write(t.Exception), TaskContinuationOptions.OnlyOnFaulted);
        _ = Task.Run(() => notifications.RunAsync(() => settings.ShowNotifications, cts.Token))
            .ContinueWith(t => Log.Write(t.Exception), TaskContinuationOptions.OnlyOnFaulted);

        try { app.Run(); }
        finally { cts.Cancel(); }
    }
}
