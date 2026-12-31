using Starter._1.Model;

namespace Starter._1.Tests;

/// <summary>The model needs no window.</summary>
[TestClass]
public sealed class HabitTests
{
    private static readonly DateOnly s_today = new(2027, 1, 1);

    [TestMethod]
    public void CountRun_BeforeTodayIsDone_KeepsTheRun()
    {
        var habit = new Habit { Id = 1, Days = [s_today.AddDays(-1), s_today.AddDays(-2), s_today.AddDays(-4)] };
        Assert.AreEqual(2, habit.CountRun(s_today));

        habit.Toggle(s_today);
        Assert.AreEqual(3, habit.CountRun(s_today));
    }

    [TestMethod]
    public void CountWeek_LeavesOutOlderDays()
    {
        var habit = new Habit { Id = 1, Days = [s_today, s_today.AddDays(-6), s_today.AddDays(-7)] };
        Assert.AreEqual(2, habit.CountWeek(s_today));
    }
}
