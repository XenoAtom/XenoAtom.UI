using Starter._1.Controls;
using Starter._1.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Starter._1.Views;

/// <summary>Asks for the name, the kind and the goal of a habit.</summary>
public static class HabitDialog
{
    public static async Task AddAsync(Visual owner, HabitList habits)
    {
        if (await AskAsync(owner, "New habit", "Add", "", HabitKind.Outside, 5) is var (name, kind, goal))
        {
            habits.Add(name, kind, goal);
        }
    }

    public static async Task EditAsync(Visual owner, Habit habit)
    {
        if (await AskAsync(owner, "Edit the habit", "Save", habit.Name, habit.Kind, habit.Goal) is var (name, kind, goal))
        {
            (habit.Name, habit.Kind, habit.Goal) = (name, kind, goal);
        }
    }

    private static async Task<(string Name, HabitKind Kind, int Goal)?> AskAsync(Visual owner, string title, string action, string name, HabitKind kind, int goal)
    {
        var (newName, newKind, newGoal) = (new State<string>(name), new State<HabitKind>(kind), new State<int>(goal));
        var box = new TextBox { HorizontalAlignment = HorizontalAlignment.Stretch }.Text(newName);
        var days = new NumberBox<int>(newGoal) { Minimum = 1, Maximum = HabitList.Week };
        var form = new Form(
            new Field("Name", box),
            new Field("Kind", new SegmentedControl<HabitKind>(newKind, static kind => new Chip { Icon = kind.GetIcon(), Hue = kind.GetHue(), Side = 24, Name = $"{kind}" }, Enum.GetValues<HabitKind>()) { Name = "Kind" }),
            new Field("Days a week", days)) { MinWidth = 380 };
        var save = new DialogButton(action) { IsMain = true, CanChoose = () => !string.IsNullOrWhiteSpace(newName.Value) && days.Error is null };
        var answer = new Dialog(title, form, save, DialogButton.Cancel).ShowAsync(owner);
        box.Focus();
        box.SelectAll();
        return await answer == save ? (newName.Value.Trim(), newKind.Value, newGoal.Value) : null;
    }
}
