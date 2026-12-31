namespace Starter._1.Model;

/// <summary>All habits, and what they add up to. It knows nothing of windows, so a test needs none.</summary>
public sealed partial class HabitList
{
    public const int Week = 7;

    private readonly TimeProvider _time;
    private int _lastId;

    /// <summary>Starts with some samples. An app with a file reads it here.</summary>
    public HabitList(TimeProvider time)
    {
        _time = time;
        Today = GetToday();
        AddSample("Walk outside", HabitKind.Outside, 5, "x.xxx.x.xx.xxxx");
        AddSample("Read 20 pages", HabitKind.Reading, 7, ".xxxxxxxxxxxxx.");
        AddSample("Practice the piano", HabitKind.Music, 4, "x..x.x..xx..x.x");
        AddSample("Water the plants", HabitKind.Plants, 3, ".x..x..x..x..xx");
        AddSample("Draw something", HabitKind.Making, 3, "...x..xx....x..");
        AddSample("Learn ten words of Spanish", HabitKind.Reading, 5, "xx.xx..xxxx.xx.");
        AddSample("Run in the park", HabitKind.Outside, 2, "..x...x..x...x.");
        AddSample("In bed before eleven", HabitKind.Rest, 6, "xxx.xxxx.xxxxx.");
    }

    public BindableList<Habit> Items { get; } = [];

    /// <summary>Gets the day that it is.</summary>
    [Bindable]
    public partial DateOnly Today { get; private set; }

    /// <summary>Gets how many habits are done today.</summary>
    public int DoneToday => Items.Count(habit => habit.IsDone(Today));

    /// <summary>Looks at the clock again, such as after a night in which the app was open.</summary>
    /// <returns>The time until the next day.</returns>
    public TimeSpan UpdateToday()
    {
        Today = GetToday();
        return TimeSpan.FromDays(1) - _time.GetLocalNow().TimeOfDay;
    }

    public Habit Add(string name, HabitKind kind, int goal)
    {
        var habit = new Habit { Id = ++_lastId, Name = name, Kind = kind, Goal = goal };
        Items.Add(habit);
        return habit;
    }

    /// <summary>Removes a habit.</summary>
    /// <returns>What brings it back to its place.</returns>
    public Action Remove(Habit habit)
    {
        var index = Items.IndexOf(habit);
        Items.RemoveAt(index);
        return () => Items.Insert(Math.Min(index, Items.Count), habit);
    }

    private DateOnly GetToday() => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    // The last sign is today.
    private void AddSample(string name, HabitKind kind, int goal, string days)
    {
        var habit = Add(name, kind, goal);
        habit.Days = [.. Enumerable.Range(0, days.Length).Where(i => days[i] == 'x').Select(i => Today.AddDays(i + 1 - days.Length))];
    }
}
