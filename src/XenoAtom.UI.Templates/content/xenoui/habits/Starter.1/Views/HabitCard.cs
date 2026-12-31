using System.Globalization;
using Starter._1.Controls;
using Starter._1.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Starter._1.Views;

/// <summary>One habit: its last seven days to mark, and how far it is from its goal.</summary>
public sealed class HabitCard(HabitList habits, Habit habit) : Component
{
    protected override Visual Build()
    {
        var more = new Button(new Icon(Icons.More)) { Kind = ButtonKind.Quiet }.Name(() => $"More for {habit.Name}");
        var menu = new Menu(
            new MenuItem(new Command("Edit…", () => HabitDialog.EditAsync(this, habit)) { Icon = Icons.Edit }),
            new MenuSeparator(),
            new MenuItem(new Command("Remove", Remove) { Icon = Icons.Trash }) { IsDanger = true });

        var head = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Left(new Chip { Margin = new InsetsF64(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center }.Icon(() => habit.Kind.GetIcon()).Hue(() => habit.Kind.GetHue()))
            .Center(new VStack(
                new TextBlock(() => habit.Name) { Kind = TextKind.Subheading, MaxLines = 1, Trimming = TextTrimming.End },
                new TextBlock(() => GetRun()) { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft }))
            .Right(more.Click(() => menu.Open(more)));

        // One stop of the Tab key. The arrow keys go from day to day.
        var days = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch }.Columns([.. Enumerable.Repeat(Track.Share(1), HabitList.Week)]).FocusScope(FocusScope.Group);
        for (var i = 0; i < HabitList.Week; i++)
        {
            days.Cell(0, i, CreateDay(HabitList.Week - 1 - i));
        }

        var goal = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Center(new GoalBar { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Stretch }.Name(() => $"Goal of {habit.Name}").Hue(() => habit.Kind.GetHue()).Value(() => (double)habit.CountWeek(habits.Today) / habit.Goal))
            .Right(new TextBlock(() => GetGoal()) { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft, Margin = new InsetsF64(12, 0, 0, 0) });

        return new Plate(new VStack(head, days, goal) { Spacing = 14, HorizontalAlignment = HorizontalAlignment.Stretch }) { Padding = new InsetsF64(16) };
    }

    private string GetRun() => habit.CountRun(habits.Today) switch
    {
        0 => "Starts again today",
        1 => "1 day",
        var count => $"{count} days in a row",
    };

    private string GetGoal() => habit.CountWeek(habits.Today) is var count && count >= habit.Goal ? "Goal reached" : $"{count} of {habit.Goal} days";

    private VStack CreateDay(int ago)
    {
        var day = new Computed<DateOnly>(() => habits.Today.AddDays(-ago));
        var mark = new DayMark { IsMain = ago == 0, HorizontalAlignment = HorizontalAlignment.Center }
            .Name(() => $"{habit.Name}, {day.Value.ToString("dddd", CultureInfo.CurrentCulture)}")
            .Hue(() => habit.Kind.GetHue())
            .IsOn(() => habit.IsDone(day.Value))
            .OnToggled(_ => habit.Toggle(day.Value));
        var label = new TextBlock(() => ago == 0 ? "Today" : day.Value.ToString("ddd", CultureInfo.CurrentCulture)) { Kind = TextKind.Caption, Color = ago == 0 ? ThemeColor.Ink : ThemeColor.InkSoft, HorizontalAlignment = HorizontalAlignment.Center };
        return new VStack(mark, label) { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private void Remove()
    {
        // The card goes, so the window shows the message.
        var window = Window!;
        var undo = habits.Remove(habit);
        Toast.Show(window, $"“{habit.Name}” is removed", new Command("Undo", undo));
    }
}
