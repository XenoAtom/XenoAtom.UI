// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Somebody writes values, brings a default back, and moves the line between the names and the values.</summary>
internal static class PropertyChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("properties", ChangesValues)];

    private static void ChangesValues(CheckOptions options)
    {
        var (memory, restarts) = (new State<int>(8), new State<bool>(false));
        var grid = new PropertyGrid(
            new NumberProperty<int>("Memory", memory) { Group = "Limits", Default = 8 },
            new SwitchProperty("Restart", restarts) { Group = "Limits" }) { ShowsSearch = true };
        CheckRun.Start(options, () => new Window("Properties") { Width = 360, Height = 220, Content = new HStack(grid.Grow(1)) { Padding = new InsetsF64(12) } }, async (run, window) =>
        {
            if (!run.User.CanActivate)
            {
                throw new CheckSkippedException("Nobody plays the user here.");
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            var number = Find<NumberBox<int>>(grid);
            run.User.Click(number);
            await run.Until(() => number.IsFocused);
            run.User.Type(Key.Up);
            await run.Until(() => memory.Value == 9);
            run.User.Click(Find<Switch>(grid));
            await run.Until(() => restarts.Value);

            // The dot is there since the first change.
            await run.ShowsItsScene(window);
            run.User.Click(Find<PropertyReset>(grid));
            await run.Until(() => memory.Value == 8);
            await run.ShowsItsScene(window);

            // The line follows the pointer.
            var (handle, width) = (Find<SplitterHandle>(grid), number.Size.Width);
            var place = RealUser.GetCenter(handle);
            run.User.Move(window, place);
            await run.Until(() => handle.IsHovered);
            run.User.Press(PointerButton.Left);
            await run.Until(() => handle.IsPressed);
            run.User.Move(window, new PointF64(place.X + 40, place.Y));
            await run.Until(() => number.Size.Width < width - 38);
            run.User.Release(PointerButton.Left);
            await run.Until(() => !handle.IsPressed);
            CheckRun.IsTrue(number.Size.Width > width - 42, "It goes as far as the pointer.");

            // A search has only what fits.
            run.User.Click(grid.SearchPart);
            await run.Until(() => grid.SearchPart.IsFocused);
            run.User.Type(Key.R);
            run.User.Type(Key.E);
            await run.Until(() => grid.SearchPart.Term == "re");
            await run.ShowsItsScene(window);
            CheckRun.IsTrue(number.Window is null, "Memory does not fit.");
        });
    }

    private static T Find<T>(Visual visual) where T : Visual => Search<T>(visual) ?? throw new CheckFailedException($"There is no {typeof(T).Name}.");

    private static T? Search<T>(Visual visual) where T : Visual
    {
        if (visual is T found)
        {
            return found;
        }

        foreach (var child in visual.Children)
        {
            if (Search<T>(child) is { } inside)
            {
                return inside;
            }
        }

        return null;
    }
}
