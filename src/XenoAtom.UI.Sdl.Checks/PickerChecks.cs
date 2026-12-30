// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Somebody chooses a day, a time and a color in what opens below their fields, each in a window of its own.</summary>
internal static class PickerChecks
{
    private static readonly DateOnly s_day = new(2027, 1, 15);
    private static readonly TimeOnly s_time = new(10, 30);

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("pickers", ChoosesValues)];

    private static void ChoosesValues(CheckOptions options)
    {
        var (day, time, color, commits) = (new State<DateOnly>(new DateOnly(2027, 1, 7)), new State<TimeOnly>(new TimeOnly(9, 30)), new State<Color>(Color.FromSrgb(0x4B, 0xB6, 0xFF)), 0);
        var date = new DatePicker(day) { Name = "Day" };
        var start = new TimePicker(time) { Name = "Start", Minimum = new TimeOnly(8, 0), Maximum = new TimeOnly(18, 0) };
        var accent = new ColorPicker(color) { Name = "Accent" }.OnValueCommitted(_ => commits++);
        CheckRun.Start(options, () => new Window("Pickers") { Width = 520, Height = 100, Content = new HStack(date, start, accent) { Padding = new InsetsF64(24), Spacing = 12 } }, async (run, window) =>
        {
            PopupChecks.RequirePopups(window);
            if (!run.User.CanActivate)
            {
                // Nobody plays the user with Wayland, so a tool opens each one and chooses.
                await Act(date, SemanticActions.Expand);
                await Act(FindDay(window), SemanticActions.Press);
                CheckRun.AreEqual(s_day, day.Value);
                await Act(start, SemanticActions.Expand);
                await Act(FindTime(window, start), SemanticActions.Press);
                CheckRun.AreEqual(s_time, time.Value);
                await Act(accent, SemanticActions.Expand);
                var last = color.Value;
                await Act(FindHue(window), SemanticActions.SetValue, 120.0.ToString(CultureInfo.InvariantCulture), layers: 1);
                CheckRun.IsTrue(color.Value != last && commits == 1);
                await Act(accent, SemanticActions.Collapse);
                return;
            }

            window.Activate();
            await run.Until(() => window.IsActive);

            // The icon opens the month, and a click on a day takes it.
            run.User.Click(Find<FieldButton>(date));
            await IsOpen(run, window, date);
            run.User.Click(FindDay(window));
            await IsClosed(run, window);
            CheckRun.AreEqual(s_day, day.Value);
            CheckRun.IsTrue(date.IsFocused, "The keyboard is in the field again.");

            run.User.Click(Find<FieldButton>(start));
            await IsOpen(run, window, start);
            run.User.Click(FindTime(window, start));
            await IsClosed(run, window);
            CheckRun.AreEqual(s_time, time.Value);
            CheckRun.IsTrue(start.IsFocused, "The keyboard is in the field again.");

            // The color follows the hand, which has not let go of the fader.
            run.User.Click(accent);
            await IsOpen(run, window, accent);
            var fader = FindHue(window);
            run.User.Move(window, GetPlace(fader, fader.Value));
            await run.Until(() => fader.IsHovered);
            run.User.Press(PointerButton.Left);
            await run.Until(() => fader.IsPressed);
            foreach (var hue in new[] { 180.0, 120, 30 })
            {
                var before = color.Value;
                run.User.Move(window, GetPlace(fader, hue));
                await run.Until(() => Math.Abs(fader.Value - hue) < 4, $"The fader comes to {hue}.");
                CheckRun.IsTrue(color.Value != before, "The color is there while the fader moves.");
                CheckRun.AreEqual(0, commits, "The change has not ended.");
                await MenuChecks.IsShown(run, window, 1);
            }

            run.User.Release(PointerButton.Left);
            await run.Until(() => !fader.IsPressed);
            CheckRun.AreEqual(1, commits);
            var chosen = color.Value;
            run.User.Type(Key.Escape);
            await IsClosed(run, window);
            CheckRun.IsTrue(!accent.IsOpen && accent.IsFocused, "The keyboard is on the button again.");
            CheckRun.AreEqual(chosen, color.Value, "Escape closes the panel, and the color stays.");
            CheckRun.AreEqual(1, commits);

            async Task Act(Visual visual, SemanticActions action, string? value = null, int? layers = null)
            {
                CheckRun.IsTrue(AppInspector.Get(window.Application!).Perform(visual.GetNodeRef(), action, value, default), $"{action} works.");
                if ((layers ?? (action == SemanticActions.Expand ? 1 : 0)) == 1)
                {
                    await MenuChecks.IsShown(run, window, 1);
                }
                else
                {
                    await IsClosed(run, window);
                }
            }
        });
    }

    private static async Task IsOpen(CheckRun run, Window window, Control control)
    {
        await MenuChecks.IsShown(run, window, 1);
        CheckRun.IsTrue(window.IsActive, "The owner stays the active window.");
        var (field, content) = (control.GetPositionInWindow(), window.Layers[0].Content);
        var top = content.GetPositionInWindow().Y;
        CheckRun.IsTrue(top >= field.Y + control.Size.Height || top + content.Size.Height <= field.Y, "What opens does not cover its field.");
    }

    private static async Task IsClosed(CheckRun run, Window window)
    {
        await run.Until(() => window.Layers.Count == 0);
        await run.ShowsItsScene(window);
    }

    /// <summary>Gets where the center of the cap is for a value.</summary>
    private static PointF64 GetPlace(ColorFader fader, double value)
    {
        var position = fader.GetPositionInWindow();
        return new PointF64(position.X + fader.GetPlace(value), position.Y + (fader.Size.Height / 2));
    }

    private static CalendarDay FindDay(Window window) => Find<CalendarDay>(window.Layers[0].Content, static day => day.Date == s_day);

    private static ItemRow FindTime(Window window, TimePicker picker)
    {
        var index = (int)((s_time - picker.Minimum) / picker.Step);
        return Find<ItemRow>(window.Layers[0].Content, row => row.Index == index);
    }

    private static ColorFader FindHue(Window window) => Find<ColorFader>(window.Layers[0].Content, static fader => fader.Kind == ColorFaderKind.Hue);

    private static T Find<T>(Visual visual, Func<T, bool>? isWanted = null) where T : Visual => Search(visual, isWanted) ?? throw new CheckFailedException($"There is no {typeof(T).Name}.");

    private static T? Search<T>(Visual visual, Func<T, bool>? isWanted) where T : Visual
    {
        if (visual is T found && isWanted?.Invoke(found) != false)
        {
            return found;
        }

        foreach (var child in visual.Children)
        {
            if (Search(child, isWanted) is { } inside)
            {
                return inside;
            }
        }

        return null;
    }
}
