using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Ilot.Services;

public class NotificationService
{
    HashSet<uint>? _seen;

    public string Status { get; private set; } = "non démarré";
    public event Action<string, string>? Received; // raised on a worker thread

    public async Task RunAsync(Func<bool> enabled, CancellationToken ct)
    {
        try
        {
            var listener = UserNotificationListener.Current;
            var access = await listener.RequestAccessAsync();
            Status = access.ToString();
            if (access != UserNotificationListenerAccessStatus.Allowed) return;

            // Polling: the change event needs package identity.
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1.5));
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (!enabled()) { _seen = null; continue; }
                var list = await listener.GetNotificationsAsync(NotificationKinds.Toast);
                var fresh = _seen == null ? [] : list.Where(n => !_seen.Contains(n.Id)).ToList();
                _seen = [.. list.Select(n => n.Id)];
                if (fresh.MaxBy(n => n.CreationTime) is { } last) Publish(last);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Status = "indisponible : " + e.Message; }
    }

    void Publish(UserNotification n)
    {
        string app = "Notification";
        try { app = n.AppInfo.DisplayInfo.DisplayName; } catch (Exception) { /* unpackaged sender */ }
        var texts = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements()
            .Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).ToList() ?? [];
        Received?.Invoke(app, string.Join(" · ", texts));
    }
}
