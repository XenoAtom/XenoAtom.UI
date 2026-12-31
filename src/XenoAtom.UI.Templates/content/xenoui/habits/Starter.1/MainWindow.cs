using Starter._1.Controls;
using Starter._1.Model;
using Starter._1.Views;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Starter._1;

/// <summary>The window of the app: what can be done stands in its title bar, and the habits below.</summary>
public static class MainWindow
{
    public static Window Create()
    {
        var habits = new HabitList(Application.Current.TimeProvider);
        var window = new Window("Starter.1") { Width = 1180, Height = 800, MinWidth = 380, MinHeight = 320, PlacementKey = "main", Background = ThemeColor.Chassis };
        var settings = new ViewSettings(Application.Current);
        var palette = new CommandPalette();

        var add = new Command("New habit", () => HabitDialog.AddAsync(window, habits)) { Icon = Icons.Plus, Gesture = KeyGesture.Primary(Key.N), Importance = CommandImportance.High };
        var find = new Command("Find a command", () => palette.Open(window)) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.K) };
        window.Commands.Add(add);
        window.Commands.Add(find);
        palette.Add("Today", () => habits.Items.Select(habit => new Command($"Done today: {habit.Name}", () => habit.Toggle(habits.Today)) { Icon = habit.Kind.GetIcon(), CheckedWhen = () => habit.IsDone(habits.Today) }));
        palette.Add("View", () => settings.Commands);

        window.TitleBar = new TitleBar
        {
            Icon = new Chip { Icon = Icons.Checklist, Side = 22 },
            // The gap keeps "New habit" away from the buttons of the window.
            Content = new HStack(Button.IconOnly(find).Kind(ButtonKind.Quiet), CreateOptions(settings), new Button(add).Primary()) { Spacing = 6, Margin = new InsetsF64(0, 0, 20, 0), HorizontalAlignment = HorizontalAlignment.End, VerticalAlignment = VerticalAlignment.Center },
        };
        window.Content = new HabitsView(habits, settings);

        // The app may stay open over night, and the computer may sleep then.
        UITimer midnight = null!;
        midnight = new UITimer(TimeSpan.FromDays(1), UpdateToday);
        window.StateChanged += (_, _) => UpdateToday();
        UpdateToday();
        return window;

        void UpdateToday()
        {
            // At least once in an hour, because the clocks change on some days.
            midnight.Interval = TimeSpan.FromHours(Math.Min(1, habits.UpdateToday().TotalHours));
            midnight.Start();
        }
    }

    private static Button CreateOptions(ViewSettings settings)
    {
        Popup? popup = null;
        var button = new Button(new Icon(Icons.Faders)) { Name = "View options", Kind = ButtonKind.Quiet };
        return button.Click(() =>
        {
            popup ??= new Popup(new VStack(
                new Field("Look", settings.CreateChoice()),
                new Field("Show the last two weeks", new Switch { Name = "Show the last two weeks" }.IsOn(settings.ShowsWeeks))) { Spacing = 12 }) { Padding = new InsetsF64(16) };
            popup.Open(button);
        });
    }
}
