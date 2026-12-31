using System.Collections.Immutable;
using XenoAtom.UI;

namespace Starter._1.Model;

/// <summary>Something that a person wants to do on most days. Each property tells the views when it changes.</summary>
public sealed partial class Habit
{
    /// <summary>Gets the number that no other habit has.</summary>
    public required int Id { get; init; }

    [Bindable]
    public partial string Name { get; set; } = "";

    [Bindable]
    public partial HabitKind Kind { get; set; }

    /// <summary>Gets or sets on how many of seven days it should be done.</summary>
    [Bindable]
    public partial int Goal { get; set; } = 7;

    /// <summary>Gets or sets the days on which it was done.</summary>
    [Bindable]
    public partial ImmutableHashSet<DateOnly> Days { get; set; } = [];

    public bool IsDone(DateOnly day) => Days.Contains(day);

    public void Toggle(DateOnly day) => Days = IsDone(day) ? Days.Remove(day) : Days.Add(day);

    /// <summary>Counts how often it was done on the seven days that end with this one.</summary>
    public int CountWeek(DateOnly last) => Enumerable.Range(0, HabitList.Week).Count(i => IsDone(last.AddDays(-i)));

    /// <summary>Counts the days without a gap. Today only counts when it is done: until then, nothing is lost.</summary>
    public int CountRun(DateOnly today)
    {
        var day = IsDone(today) ? today : today.AddDays(-1);
        var count = 0;
        while (IsDone(day))
        {
            day = day.AddDays(-1);
            count++;
        }

        return count;
    }
}
