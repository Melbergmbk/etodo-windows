namespace Etodo.Core;

public enum UpdateBadgeState { Hidden, UpdateAvailable, CheckOverdue }

public static class UpdateSchedule
{
    public static readonly TimeSpan Interval = TimeSpan.FromDays(2);

    public static bool ShouldCheck(DateTimeOffset? lastCheck, DateTimeOffset now) =>
        lastCheck is not { } last || now - last >= Interval;

    /// Hiç başarılı kontrol yoksa (ilk kurulum) rozet gösterilmez; ilk kontrol zaten hemen yapılır.
    public static UpdateBadgeState Badge(bool appUpdateAvailable, DateTimeOffset? lastSuccessfulCheck, DateTimeOffset now)
    {
        if (appUpdateAvailable) return UpdateBadgeState.UpdateAvailable;
        if (lastSuccessfulCheck is not { } last) return UpdateBadgeState.Hidden;
        return now - last >= Interval ? UpdateBadgeState.CheckOverdue : UpdateBadgeState.Hidden;
    }
}
