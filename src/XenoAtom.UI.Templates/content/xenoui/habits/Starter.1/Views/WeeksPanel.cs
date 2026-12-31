using System.Globalization;
using Starter._1.Controls;
using Starter._1.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Starter._1.Views;

/// <summary>What the marks of two weeks add up to.</summary>
public sealed class WeeksPanel(HabitList habits) : Component
{
    private const int Days = 14;

    protected override Visual Build()
    {
        // A bar for each day. The functions run again when a mark changes.
        BindableList<int> ago = [.. Enumerable.Range(0, Days).Reverse()];
        var chart = new BarChart<int>(ago, i => habits.Today.AddDays(-i).ToString("%d", CultureInfo.CurrentCulture))
        {
            Name = "Done on each day",
            Header = new TextBlock("Two weeks") { Kind = TextKind.Subheading },
            Height = 220,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            IsStacked = true,
            Values = BarValues.Bars,
            ValueAxis = { Minimum = 0, Format = "0" },
            Series =
            {
                // Today is not over, so it does not look like a bad day.
                new BarSeries<int>("done", i => i > 0 ? Count(i) : double.NaN),
                new BarSeries<int>("today so far", i => i == 0 ? Count(i) : double.NaN) { Color = ThemeColor.InkFaint },
            },
        };

        var runs = new ForEach<Habit, int>(
            () => habits.Items.OrderByDescending(habit => habit.CountRun(habits.Today)),
            static habit => habit.Id,
            habit => CreateRun(habit.Value),
            new VStack { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch });
        return new Plate(new VStack(
            chart,
            new Rule(),
            new TextBlock("Days in a row") { Kind = TextKind.Subheading },
            runs) { Spacing = 14, HorizontalAlignment = HorizontalAlignment.Stretch }) { Padding = new InsetsF64(16), HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private int Count(int ago) => habits.Items.Count(habit => habit.IsDone(habits.Today.AddDays(-ago)));

    private EdgeLayout CreateRun(Habit habit) => new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
        .Left(new Chip { Side = 24, Margin = new InsetsF64(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center }.Icon(() => habit.Kind.GetIcon()).Hue(() => habit.Kind.GetHue()))
        .Center(new TextBlock(() => habit.Name) { MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center })
        .Right(new TextBlock(() => $"{habit.CountRun(habits.Today)}") { Kind = TextKind.Numeric, VerticalAlignment = VerticalAlignment.Center });
}
