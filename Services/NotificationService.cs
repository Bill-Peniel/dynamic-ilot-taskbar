using Ilot.Core;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Ilot.Services;

public class NotificationService
{
    static readonly TimeSpan Period = TimeSpan.FromSeconds(1.5), AfterFailure = TimeSpan.FromSeconds(15);

    HashSet<uint>? _seen;

    public event Action<string, string>? Received; // raised on a worker thread

    public async Task RunAsync(Func<bool> enabled, CancellationToken ct)
    {
        UserNotificationListener? listener = null;
        using var denied = CancellationTokenSource.CreateLinkedTokenSource(ct);
        // Polling: the change event needs package identity.
        await RetryLoop.RunAsync(async () =>
        {
            if (listener == null)
            {
                var candidate = UserNotificationListener.Current;
                var access = await candidate.RequestAccessAsync();
                Log.Write("Notifications : " + access);
                if (access != UserNotificationListenerAccessStatus.Allowed) { denied.Cancel(); return; }
                listener = candidate;
            }
            if (!enabled()) { _seen = null; return; }
            var list = await listener.GetNotificationsAsync(NotificationKinds.Toast);
            var fresh = _seen == null ? [] : list.Where(n => !_seen.Contains(n.Id)).ToList();
            _seen = [.. list.Select(n => n.Id)];
            if (fresh.MaxBy(n => n.CreationTime) is { } last) Publish(last);
        }, Period, AfterFailure, e => { Log.Write(e); listener = null; }, denied.Token);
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
