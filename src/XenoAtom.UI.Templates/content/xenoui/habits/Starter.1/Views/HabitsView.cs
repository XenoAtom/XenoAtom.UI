using System.Globalization;
using Starter._1.Controls;
using Starter._1.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Starter._1.Views;

/// <summary>All that is below the title bar. A wide window has the two weeks beside the habits, and a narrow one below them.</summary>
public sealed class HabitsView(HabitList habits, ViewSettings settings) : Component
{
    // In units with texts of 100 %.
    private const double RoomForSide = 940;
    private const double SideWidth = 340;
    private const double SmallestCard = 380;
    private const double Gap = 12;
    private const double Edge = 12;

    private readonly ScrollViewer _viewer = new() { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };

    private double Scale => Application.Current.Theme.TextScale;

    // Without the scroll bar. Who reads it runs again when the window gets another size.
    private double Room => Math.Max(0, _viewer.Viewport.Width - (2 * Edge));

    private bool IsWide => Room >= RoomForSide * Scale;

    private bool ShowsWeeks => settings.ShowsWeeks.Value && habits.Items.Count > 0;

    private double CardRoom => IsWide && ShowsWeeks ? Room - (SideWidth * Scale) - Gap : Room;

    private double CardWidth
    {
        get
        {
            var columns = Math.Max(1, Math.Floor((CardRoom + Gap) / ((SmallestCard * Scale) + Gap)));
            return Math.Floor((Math.Max(CardRoom, 0) - ((columns - 1) * Gap)) / columns);
        }
    }

    protected override Visual Build()
    {
        var cards = new ForEach<Habit, int>(
            habits.Items,
            static habit => habit.Id,
            habit => new HabitCard(habits, habit.Value).Width(() => CardWidth),
            new WrapStack { Spacing = Gap, LineSpacing = Gap });
        _viewer.Content = new VStack(
            CreateHead(),
            new HStack(
                cards.Width(() => CardRoom).VerticalAlignment(VerticalAlignment.Top),
                new If(() => IsWide && ShowsWeeks, () => new WeeksPanel(habits).Width(() => SideWidth * Scale)) { VerticalAlignment = VerticalAlignment.Top }) { Spacing = Gap },
            new If(() => !IsWide && ShowsWeeks, () => new WeeksPanel(habits)) { HorizontalAlignment = HorizontalAlignment.Stretch }) { Spacing = Gap, Padding = new InsetsF64(Edge), HorizontalAlignment = HorizontalAlignment.Stretch };
        return _viewer;
    }

    private ZStack CreateHead() => new(
        new Tinted { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch },
        new VStack(
            new TextBlock(() => habits.Today.ToString("D", CultureInfo.CurrentCulture)) { Kind = TextKind.Overline, Color = ThemeColor.AccentInk },
            new TextBlock(() => habits.Items.Count == 0 ? "No habits yet" : $"{habits.DoneToday} of {habits.Items.Count} done today") { Kind = TextKind.Headline },
            new TextBlock(() => GetOpen()) { Color = ThemeColor.InkSoft, MaxLines = 2 },
            new GoalBar { Name = "Done today", HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new InsetsF64(0, 8, 0, 0) }.Value(() => habits.Items.Count == 0 ? 0 : (double)habits.DoneToday / habits.Items.Count)) { Spacing = 4, Margin = new InsetsF64(20, 16), HorizontalAlignment = HorizontalAlignment.Stretch }) { HorizontalAlignment = HorizontalAlignment.Stretch };

    private string GetOpen()
    {
        if (habits.Items.Count == 0)
        {
            return "“New habit” is at the top.";
        }

        var open = habits.Items.Where(habit => !habit.IsDone(habits.Today)).Select(static habit => habit.Name).ToArray();
        return open.Length == 0 ? "That is all for today." : $"Still open: {string.Join(", ", open)}";
    }
}
