// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A list in a window of its own, while the keyboard stays in the field below which it opens.</summary>
internal static class ComboChecks
{
    private static readonly string[] s_names = ["Amber", "Birch", "Cedar", "Damson", "Elder", "Fennel", "Kelp", "Laurel", "Maple", "Sea kelp", "Tansy"];

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("combo", FindsWhileSomebodyWrites)];

    private static void FindsWhileSomebodyWrites(CheckOptions options)
    {
        var (value, count) = (new State<string>("Maple"), 0);
        var combo = new ComboBox<string>(value, s_names) { Name = "Plant", Width = 200 };
        var button = new Button("Count").Click(() => count++);
        CheckRun.Start(options, () => new Window("Combo") { Width = 360, Height = 100, Content = new HStack(combo, button) { Padding = new InsetsF64(24), Spacing = 12 } }, async (run, window) =>
        {
            PopupChecks.RequirePopups(window);
            if (!run.User.CanActivate)
            {
                // Nobody plays the user with Wayland, so a tool opens the list and chooses.
                var inspector = AppInspector.Get(window.Application!);
                CheckRun.IsTrue(inspector.Perform(combo.GetNodeRef(), SemanticActions.Expand, default));
                await IsOpen(run, window, combo, s_names.Length);
                CheckRun.IsTrue(inspector.Perform(Find(window, "Laurel").GetNodeRef(), SemanticActions.Select, default));
                await IsClosed(run, window);
                CheckRun.AreEqual("Laurel", value.Value);
                return;
            }

            window.Activate();
            await run.Until(() => window.IsActive);

            // The letters go to the field while the list is a window of its own.
            combo.Focus();
            combo.SelectAll();
            run.User.Type(Key.K);
            await IsOpen(run, window, combo, 2);
            run.User.Type(Key.E);
            await run.Until(() => combo.Editor.Text.ToString() == "ke");
            await IsOpen(run, window, combo, 2);
            CheckRun.AreEqual("Maple", value.Value, "Nobody has chosen yet.");
            run.User.Type(Key.Down);
            await run.Until(() => Find(window, "Sea kelp").IsCurrent);
            run.User.Type(Key.Enter);
            await IsClosed(run, window);
            CheckRun.AreEqual("Sea kelp", value.Value);

            // A click on a row takes it, and the keyboard is still in the field.
            run.User.Type(Key.Down);
            await IsOpen(run, window, combo, s_names.Length);
            run.User.Click(Find(window, "Birch"));
            await IsClosed(run, window);
            CheckRun.AreEqual("Birch", value.Value);
            CheckRun.IsTrue(combo.IsFocused && window.IsActive);

            // A click on something else closes the list, and still does what it does there.
            run.User.Type(Key.Down);
            await IsOpen(run, window, combo, s_names.Length);
            run.User.Click(button);
            await IsClosed(run, window);
            await run.Until(() => count == 1, "The click reaches the button.");
            CheckRun.AreEqual("Birch", value.Value);
        });
    }

    private static async Task IsOpen(CheckRun run, Window window, ComboBox<string> combo, int count)
    {
        await MenuChecks.IsShown(run, window, 1);
        CheckRun.AreEqual(count, FindAll(window.Layers[0].Content).Count);
        CheckRun.IsTrue(combo.IsFocused, "The keyboard stays in the field.");
        CheckRun.IsTrue(window.IsActive || !run.User.CanActivate, "The owner stays the active window.");
        var (field, list) = (combo.GetPositionInWindow(), window.Layers[0].Content.GetPositionInWindow());
        CheckRun.IsTrue(list.Y >= field.Y + combo.Size.Height || list.Y + window.Layers[0].Content.Size.Height <= field.Y, "The list does not cover the field.");
    }

    private static async Task IsClosed(CheckRun run, Window window)
    {
        await run.Until(() => window.Layers.Count == 0);
        await run.ShowsItsScene(window);
    }

    private static ComboRow Find(Window window, string name)
        => FindAll(window.Layers[0].Content).Find(row => row.Text == name) ?? throw new CheckFailedException($"There is no row {name}.");

    private static List<ComboRow> FindAll(Visual visual)
    {
        var rows = new List<ComboRow>();
        Collect(visual);
        return rows;

        void Collect(Visual part)
        {
            if (part is ComboRow row)
            {
                rows.Add(row);
                return;
            }

            foreach (var child in part.Children)
            {
                Collect(child);
            }
        }
    }
}
