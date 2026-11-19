namespace Etodo.Core.Tests;

public class UpdateScheduleTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
    private static DateTimeOffset Ago(double hours) => Now.AddHours(-hours);

    [Fact]
    public void FortySevenHoursIsNotDue()
    {
        Assert.False(UpdateSchedule.ShouldCheck(Ago(47), Now));
        Assert.Equal(UpdateBadgeState.Hidden, UpdateSchedule.Badge(false, Ago(47), Now));
    }

    [Fact]
    public void FortyNineHoursIsOverdue()
    {
        Assert.True(UpdateSchedule.ShouldCheck(Ago(49), Now));
        Assert.Equal(UpdateBadgeState.CheckOverdue, UpdateSchedule.Badge(false, Ago(49), Now));
    }

    [Fact]
    public void AppUpdateWinsAlways()
    {
        Assert.Equal(UpdateBadgeState.UpdateAvailable, UpdateSchedule.Badge(true, Ago(1), Now));
        Assert.Equal(UpdateBadgeState.UpdateAvailable, UpdateSchedule.Badge(true, Ago(100), Now));
        Assert.Equal(UpdateBadgeState.UpdateAvailable, UpdateSchedule.Badge(true, null, Now));
    }

    [Fact]
    public void NeverCheckedMeansCheckNow() => Assert.True(UpdateSchedule.ShouldCheck(null, Now));
}
