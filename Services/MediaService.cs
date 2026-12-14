using System.IO;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace Ilot.Services;

public record MediaInfo(string Title, string Artist, bool Playing, BitmapImage? Cover);

public class MediaService
{
    GlobalSystemMediaTransportControlsSessionManager? _manager;
    GlobalSystemMediaTransportControlsSession? _session;
    int _version;

    public MediaInfo? Current { get; private set; }
    public event Action? Changed; // raised on a worker thread

    public async Task StartAsync()
    {
        _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        _manager.CurrentSessionChanged += (_, _) => Attach();
        Attach();
    }

    void Attach()
    {
        if (_session != null)
        {
            _session.MediaPropertiesChanged -= OnMedia;
            _session.PlaybackInfoChanged -= OnPlayback;
        }
        _session = _manager?.GetCurrentSession();
        if (_session != null)
        {
            _session.MediaPropertiesChanged += OnMedia;
            _session.PlaybackInfoChanged += OnPlayback;
        }
        _ = RefreshAsync();
    }

    void OnMedia(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e) => _ = RefreshAsync();
    void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) => _ = RefreshAsync();

    async Task RefreshAsync()
    {
        int version = Interlocked.Increment(ref _version);
        await Task.Delay(120); // players fire several events per track change
        if (version != _version) return;

        MediaInfo? info = null;
        try
        {
            if (_session is { } s)
            {
                var p = await s.TryGetMediaPropertiesAsync();
                bool playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                if (!string.IsNullOrWhiteSpace(p.Title)) info = new(p.Title, p.Artist, playing, await LoadCoverAsync(p));
            }
        }
        catch (Exception) { /* session vanished mid-read */ }

        if (version != _version) return;
        Current = info;
        Changed?.Invoke();
    }

    static async Task<BitmapImage?> LoadCoverAsync(GlobalSystemMediaTransportControlsSessionMediaProperties p)
    {
        if (p.Thumbnail == null) return null;
        try
        {
            using var src = await p.Thumbnail.OpenReadAsync();
            var ms = new MemoryStream();
            await src.AsStreamForRead().CopyToAsync(ms);
            ms.Position = 0;
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.DecodePixelWidth = 128;
            img.StreamSource = ms;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception) { return null; }
    }

    // Progress in [0,1], or null if the player does not report it.
    public double? Progress()
    {
        try
        {
            var t = _session?.GetTimelineProperties();
            if (t == null || t.EndTime <= TimeSpan.Zero) return null;
            var pos = t.Position;
            if (Current?.Playing == true) pos += DateTimeOffset.Now - t.LastUpdatedTime;
            return Math.Clamp(pos / t.EndTime, 0, 1);
        }
        catch (Exception) { return null; }
    }

    public async void PlayPause() { try { if (_session != null) await _session.TryTogglePlayPauseAsync(); } catch (Exception) { } }
    public async void Next() { try { if (_session != null) await _session.TrySkipNextAsync(); } catch (Exception) { } }
    public async void Previous() { try { if (_session != null) await _session.TrySkipPreviousAsync(); } catch (Exception) { } }
}
