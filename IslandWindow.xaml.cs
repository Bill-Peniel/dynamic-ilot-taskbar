using System.Globalization;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Ilot.Services;
using Forms = System.Windows.Forms;

namespace Ilot;

public partial class IslandWindow : Window
{
    enum View { Compact, Toast, Expanded }

    static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    readonly Settings _settings;
    readonly MediaService _media;
    readonly VolumeService _volume = new();
    readonly GameService _games = new();
    readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly DispatcherTimer _toastTimer = new();
    readonly DispatcherTimer _leaveTimer = new() { Interval = TimeSpan.FromMilliseconds(280) };

    View _view = View.Compact;
    Size _size;
    int _ticks;
    MediaInfo? _shownMedia;
    Forms.PowerLineStatus? _power;
    bool _lowWarned;
    DateTime? _timerEnd;
    TimeSpan? _timerPaused;

    public event Action? SettingsRequested;
    public event Action? QuitRequested;

    public IslandWindow(Settings settings, MediaService media, NotificationService notifications)
    {
        InitializeComponent();
        _settings = settings;
        _media = media;

        var handle = new WindowInteropHelper(this).EnsureHandle();
        Native.AddExStyle(handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
        BuildBars();
        InitPages();

        _media.Changed += () => Dispatcher.BeginInvoke(RefreshContent);
        notifications.Received += (app, text) => Dispatcher.BeginInvoke(() =>
        {
            if (_settings.ShowNotifications) ShowToast("\uEA8F", app, text, null, 5);
        });
        _volume.Changed += (level, muted) =>
        {
            ShowToast(VolumeService.Glyph(level, muted), null, null, muted ? 0 : level, 1.6);
        };

        Island.MouseEnter += (_, _) => { _leaveTimer.Stop(); SetView(View.Expanded); };
        Island.MouseLeave += (_, _) => { _leaveTimer.Stop(); _leaveTimer.Start(); };
        _leaveTimer.Tick += (_, _) =>
        {
            _leaveTimer.Stop();
            if (!Island.IsMouseOver && !_dragging && !Island.ContextMenu!.IsOpen && _view == View.Expanded) SetView(View.Compact);
        };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); if (_view == View.Toast) SetView(View.Compact); };
        _clock.Tick += (_, _) => Tick();

        var menu = new ContextMenu();
        menu.Items.Add(MenuEntry("Réglages…", OpenSettings));
        menu.Items.Add(MenuEntry("Quitter Ilot", () => QuitRequested?.Invoke()));
        menu.Closed += (_, _) => _leaveTimer.Start();
        Island.ContextMenu = menu;

        ApplySettings();
        _clock.Start();
    }

    public void OpenSettings() => SettingsRequested?.Invoke();

    static MenuItem MenuEntry(string text, Action action)
    {
        var item = new MenuItem { Header = text };
        item.Click += (_, _) => action();
        return item;
    }

    public void ApplySettings()
    {
        var accent = Ui.Brush(Ui.ReadableOnBlack(Ui.Color(_settings.Accent, Colors.MediumPurple)));
        ToastFill.Background = MediaFill.Background = accent;
        foreach (Rectangle r in Bars.Children) r.Fill = accent;
        ApplyPageSettings();
        RefreshContent();
        UpdateVisibility();
    }

    void BuildBars()
    {
        double[] speeds = [0.42, 0.31, 0.5, 0.37];
        for (int i = 0; i < speeds.Length; i++)
            Bars.Children.Add(new Rectangle
            {
                Width = 3, Height = 14, RadiusX = 1.5, RadiusY = 1.5, Margin = new Thickness(i == 0 ? 0 : 2, 0, 0, 0),
                RenderTransformOrigin = new(0.5, 0.5), RenderTransform = new ScaleTransform(1, 0.3), Tag = speeds[i],
            });
    }

    void AnimateBars(bool on)
    {
        foreach (Rectangle r in Bars.Children)
            r.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, on ? Ui.Loop(0.25, 1, (double)r.Tag, true) : null);
    }

    // ---- Periodic work ----

    void Tick()
    {
        _ticks++;
        if (_settings.ShowVolume && _settings.IslandEnabled) _volume.Poll();
        if (_ticks % 4 != 0) return; // everything below runs once per second

        if (_settings.ShowGames) _games.Poll();
        PollBattery();
        PollTimer();
        UpdateVisibility();
        RefreshContent();
    }

    void UpdateVisibility()
    {
        bool show = _settings.IslandEnabled && (!_shaken || _leaving) && !(_settings.HideInFullscreen && Native.IsPrimaryFullscreen());
        if (!show)
        {
            if (IsVisible) { Hide(); UpdateActivity(); }
            return;
        }
        if (!IsVisible) Show();
        Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
        Top = 6;
        if (_ticks % 8 == 0)
            Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    void PollBattery()
    {
        var s = Forms.SystemInformation.PowerStatus;
        bool present = (s.BatteryChargeStatus & Forms.BatteryChargeStatus.NoSystemBattery) == 0 && s.BatteryLifePercent <= 1;
        Battery.Visibility = If(present && _settings.ShowBattery);
        if (!present) return;

        int pct = (int)Math.Round(s.BatteryLifePercent * 100);
        bool plugged = s.PowerLineStatus == Forms.PowerLineStatus.Online;
        BatteryText.Text = $"{pct} %";
        BatteryIcon.Text = plugged ? "\uEBB5" : pct <= 20 ? "\uEBA2" : pct <= 60 ? "\uEBA5" : "\uEBAA";
        BatteryIcon.Foreground = plugged ? Brushes.LightGreen : pct <= 20 ? Brushes.Tomato : Brushes.White;

        if (_settings.ShowBattery)
        {
            if (_power != null && _power != s.PowerLineStatus)
                ShowToast(BatteryIcon.Text, plugged ? "En charge" : "Sur batterie", null, null, 2.5, $"{pct} %");
            if (!plugged && pct <= 20 && !_lowWarned)
            {
                _lowWarned = true;
                ShowToast(BatteryIcon.Text, "Batterie faible", null, null, 4, $"{pct} %");
            }
        }
        if (plugged) _lowWarned = false;
        _power = s.PowerLineStatus;
    }

    // ---- Timer ----

    TimeSpan? Remaining => _timerPaused ?? (_timerEnd is { } end ? end - DateTime.Now : null);

    void PollTimer()
    {
        if (_timerPaused != null || _timerEnd is not { } end || end > DateTime.Now) return;
        _timerEnd = null;
        SystemSounds.Exclamation.Play();
        ShowToast("\uE916", "Minuteur terminé", null, null, 6);
    }

    void OnTimerStart(object sender, RoutedEventArgs e)
    {
        _timerPaused = null;
        _timerEnd = DateTime.Now.AddMinutes(int.Parse((string)((Button)sender).Tag));
        RefreshContent();
    }

    void OnTimerPause(object sender, RoutedEventArgs e)
    {
        if (_timerPaused is { } left) { _timerEnd = DateTime.Now + left; _timerPaused = null; }
        else _timerPaused = Remaining;
        RefreshContent();
    }

    void OnTimerAdd(object sender, RoutedEventArgs e)
    {
        if (_timerPaused != null) _timerPaused += TimeSpan.FromMinutes(1);
        else _timerEnd = _timerEnd?.AddMinutes(1);
        RefreshContent();
    }

    void OnTimerStop(object sender, RoutedEventArgs e)
    {
        _timerEnd = null;
        _timerPaused = null;
        RefreshContent();
    }

    void OnPrevious(object sender, RoutedEventArgs e) => _media.Previous();
    void OnPlayPause(object sender, RoutedEventArgs e) => _media.PlayPause();
    void OnNext(object sender, RoutedEventArgs e) => _media.Next();

    // ---- Content ----

    static Visibility If(bool b) => b ? Visibility.Visible : Visibility.Collapsed;
    static string Clock(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t:mm\\:ss}" : $"{t:mm\\:ss}";
    static string Elapsed(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00}" : $"{Math.Max(0, (int)t.TotalMinutes)} min";

    static Brush CoverBrush(MediaInfo m) => m.Cover == null
        ? Ui.Brush(Color.FromRgb(0x27, 0x27, 0x2A))
        : new ImageBrush(m.Cover) { Stretch = Stretch.UniformToFill };

    void RefreshContent()
    {
        var now = DateTime.Now;
        CompactTime.Text = BigTime.Text = now.ToString("HH:mm");
        DateText.Text = now.ToString("dddd d MMMM", Fr);
        RefreshMedia();
        _calendar.Refresh();

        var left = Remaining;
        TimerPresets.Visibility = If(left == null);
        TimerRunning.Visibility = CompactTimer.Visibility = If(left != null);
        if (left is { } l)
        {
            TimerText.Text = CompactTimerText.Text = Clock(l < TimeSpan.Zero ? TimeSpan.Zero : l);
            TimerPauseButton.Content = _timerPaused != null ? "Reprendre" : "Pause";
        }

        var game = _settings.ShowGames ? _games.Current : null;
        GamePanel.Visibility = CompactGame.Visibility = If(game != null);
        if (game != null)
        {
            GameName.Text = game.Name;
            GameTime.Text = CompactGameText.Text = Elapsed(now - game.Since);
        }
        Resize();
    }

    void RefreshMedia()
    {
        var media = _settings.ShowMedia ? _media.Current : null;
        bool playing = media?.Playing == true;
        MediaPanel.Visibility = If(media != null);
        MiniCover.Visibility = Bars.Visibility = If(playing);

        if (!ReferenceEquals(media, _shownMedia))
        {
            if (playing != (_shownMedia?.Playing == true)) AnimateBars(playing);
            if (media != null)
            {
                MiniCover.Background = Cover.Background = CoverBrush(media);
                MediaTitle.Text = media.Title;
                MediaArtist.Text = media.Artist;
                PlayButton.Content = playing ? "\uE769" : "\uE768";
            }
            _shownMedia = media;
        }
        if (_view == View.Expanded && media != null)
        {
            var progress = _media.Progress();
            MediaTrack.Visibility = If(progress != null);
            MediaFill.Width = (progress ?? 0) * MediaTrack.ActualWidth;
        }
    }

    void ShowToast(string icon, string? title, string? text, int? level, double seconds, string? value = null)
    {
        if (_view == View.Expanded || !IsVisible) return;
        ToastIcon.Text = icon;
        ToastTitle.Text = title;
        ToastText.Text = text;
        ToastTitle.Visibility = If(title != null);
        ToastText.Visibility = If(!string.IsNullOrEmpty(text));
        ToastTrack.Visibility = If(level != null);
        ToastValue.Text = value ?? (level != null ? $"{level}" : "");
        ToastValue.Visibility = If(ToastValue.Text != "");
        ToastValue.MinWidth = level != null ? 26 : 0; // keeps the track steady from 9 to 100
        ToastFill.Width = (level ?? 0) / 100.0 * ToastTrackWidth;
        ToastTrack.Width = ToastTrackWidth;
        _toastTimer.Interval = TimeSpan.FromSeconds(seconds);
        _toastTimer.Stop();
        _toastTimer.Start();
        SetView(View.Toast);
    }

    const double ToastTrackWidth = 186;

    // ---- Morphing ----

    void SetView(View view)
    {
        if (_view != view)
        {
            Fade(PanelOf(_view), false);
            Fade(PanelOf(view), true);
            _view = view;
            if (view == View.Expanded) _calendar.ShowToday();
            UpdateActivity();
        }
        RefreshContent();
    }

    FrameworkElement PanelOf(View v) => v switch { View.Toast => Toast, View.Expanded => Expanded, _ => Compact };

    void Fade(FrameworkElement e, bool show)
    {
        if (show) e.Visibility = Visibility.Visible;
        var a = new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(show ? 220 : 90))
        {
            BeginTime = TimeSpan.FromMilliseconds(show ? 90 : 0),
        };
        // Skip if the same panel was shown again meanwhile.
        if (!show) a.Completed += (_, _) => { if (PanelOf(_view) != e) e.Visibility = Visibility.Collapsed; };
        e.BeginAnimation(OpacityProperty, a);
    }

    void Resize()
    {
        var infinite = new Size(double.PositiveInfinity, double.PositiveInfinity);
        Size target;
        switch (_view)
        {
            case View.Toast:
                bool tall = ToastText.Visibility == Visibility.Visible;
                target = new(tall ? 360 : 290, tall ? 58 : 40);
                break;
            case View.Expanded:
                CurrentPage.Measure(infinite);
                Dots.Measure(infinite);
                target = new(PageWidth + 2, CurrentPage.DesiredSize.Height + Math.Max(8, Dots.DesiredSize.Height) + 2);
                break;
            default:
                Compact.Measure(infinite);
                target = new(Math.Ceiling(Compact.DesiredSize.Width) + 32, 34);
                break;
        }
        if (Math.Abs(target.Width - _size.Width) < 1.5 && Math.Abs(target.Height - _size.Height) < 1.5) return;
        _size = target;

        var ease = new BackEase { Amplitude = 0.25, EasingMode = EasingMode.EaseOut };
        var time = TimeSpan.FromMilliseconds(360);
        Island.BeginAnimation(WidthProperty, new DoubleAnimation(target.Width, time) { EasingFunction = ease });
        Island.BeginAnimation(HeightProperty, new DoubleAnimation(target.Height, time) { EasingFunction = ease });
        Island.CornerRadius = new CornerRadius(_view == View.Expanded ? 26 : target.Height / 2);
    }
}
