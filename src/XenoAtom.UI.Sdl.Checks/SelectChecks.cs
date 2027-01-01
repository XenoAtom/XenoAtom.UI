// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A list that opens over its control, in a window of its own.</summary>
internal static class SelectChecks
{
    private static readonly string[] s_names =
    [
        "Amber", "Birch", "Cedar", "Damson", "Elder", "Fennel", "Ginger", "Hazel", "Iris", "Juniper",
        "Kelp", "Laurel", "Maple", "Nettle", "Olive", "Poplar", "Quince", "Rowan", "Sorrel", "Tansy",
    ];

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("select", ChoosesFromAList), ("select-edge", KeepsItsRowAtTheEdge), ("cell-choice", ChoosesInACell)];

    private static void ChoosesFromAList(CheckOptions options)
    {
        var value = new State<string>("Kelp");
        var select = new Select<string>(value, s_names);
        var log = new List<string>();
        select.OnChosen(e => log.Add($"{value.Value} {e.IsFromProgram}"));
        CheckRun.Start(options, () => Create(select), async (run, window) =>
        {
            PopupChecks.RequirePopups(window);
            if (!run.User.CanActivate)
            {
                // Nobody plays the user with Wayland, so a tool opens the list and chooses.
                var inspector = AppInspector.Get(window.Application!);
                CheckRun.IsTrue(inspector.Perform(select.GetNodeRef(), SemanticActions.Expand, default));
                await IsOver(run, window, select, "Kelp");
                CheckRun.IsTrue(inspector.Perform(Find(window, "Laurel").GetNodeRef(), SemanticActions.Select, default));
                await IsClosed(run, window);
                CheckRun.AreEqual("Laurel True", string.Join(", ", log));
                return;
            }

            // With a click, which leaves the list open.
            window.Activate();
            await run.Until(() => window.IsActive);
            run.User.Click(select);
            await IsOver(run, window, select, "Kelp");
            CheckRun.IsTrue(window.IsActive, "The owner stays the active window.");
            run.User.Click(Find(window, "Maple"));
            await IsClosed(run, window);
            CheckRun.AreEqual("Maple False", string.Join(", ", log));

            // With the button down from the control to a row.
            run.User.Move(window, RealUser.GetCenter(select));
            run.User.Press(PointerButton.Left);
            await IsOver(run, window, select, "Maple");
            run.User.Move(window, RealUser.GetCenter(Find(window, "Laurel")));
            await run.Until(() => Find(window, "Laurel").IsFocused);
            run.User.Release(PointerButton.Left);
            await IsClosed(run, window);
            CheckRun.AreEqual("Laurel", value.Value);

            // With the keys, which go to the owner.
            CheckRun.IsTrue(select.IsFocused);
            run.User.Type(Key.Down);
            await IsOver(run, window, select, "Laurel");
            run.User.Type(Key.Down);
            await run.Until(() => Find(window, "Maple").IsFocused);
            run.User.Type(Key.T);
            await run.Until(() => Find(window, "Tansy").IsFocused, "A letter finds a row.");
            await MenuChecks.IsShown(run, window, 1);
            run.User.Type(Key.Escape);
            await IsClosed(run, window);
            CheckRun.AreEqual("Laurel", value.Value);

            // Two keys at once. The second one comes before the list is shown, and the pointer rests where the list opens.
            run.User.Type(Key.Space);
            run.User.Type(Key.Home);
            await MenuChecks.IsShown(run, window, 1);
            CheckRun.IsTrue(Find(window, "Amber").IsFocused);
            run.User.Type(Key.Enter);
            await IsClosed(run, window);
            CheckRun.AreEqual("Maple False, Laurel False, Amber False", string.Join(", ", log));
        });
    }

    /// <summary>In both grids a choice ends the edit of a cell, and the keyboard is in the grid again.</summary>
    private static void ChoosesInACell(CheckOptions options)
    {
        var items = new BindableList<Plant>([new(1, "Kelp"), new(2, "Iris")]);
        var grid = new DataGrid<Plant, int>(items, static plant => plant.Key)
        {
            Name = "Plants",
            Height = 120,
            Columns = { new TextColumn<Plant>("Name", static plant => plant.Name) { Width = Track.Fixed(160), Write = (plant, name) => items[items.IndexOf(plant)] = plant with { Name = name }, Editor = static name => new Select<string>(name, s_names) } },
        };
        var source = new ChoiceSource { Text = "Kelp" };
        var cells = new CellGrid(source) { Name = "Sheet" };
        // The window is lower than the list. A list that fits into its window has none of its own.
        CheckRun.Start(options, () => new Window("Choices in cells") { Width = 420, Height = 300, Content = new VStack(grid, cells) }, async (run, window) =>
        {
            PopupChecks.RequirePopups(window);
            await run.ShowsItsScene(window);
            if (run.User.CanActivate)
            {
                window.Activate();
                await run.Until(() => window.IsActive);
            }

            await Choose(grid, () => grid.GoTo(0), grid.BeginEdit, () => grid.IsEditing, () => items[0].Name);
            await Choose(cells, () => cells.Selection.Set(new CellRange(0, 0, 1, 1)), cells.BeginEdit, () => cells.IsEditing, () => source.Text);

            async Task Choose(Control owner, Action select, Func<bool> begin, Func<bool> isEditing, Func<string> getText)
            {
                owner.Focus();
                select();
                CheckRun.IsTrue(begin());
                await run.ShowsItsScene(window);
                var editor = ListChecks.Find<Select<string>>(owner).Single();
                if (!run.User.CanActivate)
                {
                    var inspector = AppInspector.Get(window.Application!);
                    CheckRun.IsTrue(inspector.Perform(editor.GetNodeRef(), SemanticActions.Expand, default));
                    await IsOver(run, window, editor, "Kelp");
                    CheckRun.IsTrue(inspector.Perform(Find(window, "Laurel").GetNodeRef(), SemanticActions.Select, default));
                }
                else
                {
                    // Escape closes only the list.
                    run.User.Type(Key.Space);
                    await IsOver(run, window, editor, "Kelp");
                    run.User.Type(Key.Escape);
                    await IsClosed(run, window);
                    CheckRun.IsTrue(isEditing());
                    run.User.Click(editor);
                    await IsOver(run, window, editor, "Kelp");
                    run.User.Click(Find(window, "Laurel"));
                }

                await IsClosed(run, window);
                await run.Until(() => !isEditing());
                CheckRun.AreEqual("Laurel", getText());
                CheckRun.IsTrue(owner.IsFocused, "The grid has the keyboard again.");
                await run.ShowsItsScene(window);
            }
        });
    }

    private static void KeepsItsRowAtTheEdge(CheckOptions options)
    {
        var select = new Select<string>(new State<string>("Kelp"), s_names);
        CheckRun.Start(options, () => Create(select), async (run, window) =>
        {
            PopupChecks.RequirePopups(window);
            if (run.Platform.Driver == "wayland")
            {
                throw new CheckSkippedException("Nobody knows with Wayland where a window is.");
            }

            var handle = run.Platform.Get(window).Inner.NativeWindow;
            var room = await run.Platform.Do(() =>
            {
                SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(handle), out var bounds);
                return bounds;
            });
            await Open(room.y + 300);
            var height = window.Layers[0].Content.Size.Height;
            Close();
            await IsClosed(run, window);

            // The edges cut the list, and the row stays where it is.
            foreach (var top in new[] { room.y, room.y + room.h - 100 })
            {
                await Open(top);
                CheckRun.IsTrue(window.Layers[0].Content.Size.Height < height - 20, $"{top}: the edge cuts {window.Layers[0].Content.Size.Height} of {height}.");
                Close();
                await IsClosed(run, window);
            }

            async Task Open(int top)
            {
                await run.Platform.Do(() => SDL_SetWindowPosition(handle, room.x + 300, top));
                await run.Settle();
                select.Open();
                await IsOver(run, window, select, "Kelp");
            }

            void Close() => select.Close();
        });
    }

    private static Window Create(Select select) => new("Select") { Width = 240, Height = 100, Content = new VStack(select).Padding(24) };

    /// <summary>Waits for the list, and checks that a row has its text where the control has it.</summary>
    private static async Task IsOver(CheckRun run, Window window, Select select, string name)
    {
        await MenuChecks.IsShown(run, window, 1);
        var row = Find(window, name);
        CheckRun.IsTrue(row.IsFocused);
        var (expected, actual) = (select.Label.GetPositionInWindow(), row.Label.GetPositionInWindow());
        CheckRun.IsTrue(Math.Abs(expected.X - actual.X) <= 1 && Math.Abs(expected.Y - actual.Y) <= 1, $"The text of the row is at {actual}, and the one of the control at {expected}.");
        var (list, top) = (window.Layers[0].Content, row.GetPositionInWindow().Y - window.Layers[0].Content.GetPositionInWindow().Y);
        CheckRun.IsTrue(top >= 0 && top + row.Size.Height <= list.Size.Height, "The row is in view.");
    }

    private static async Task IsClosed(CheckRun run, Window window)
    {
        await run.Until(() => window.Layers.Count == 0);
        await run.ShowsItsScene(window);
    }

    private static SelectItem Find(Window window, string name) => Find(window.Layers[0].Content, name) ?? throw new CheckFailedException($"There is no row {name}.");

    private static SelectItem? Find(Visual visual, string name)
    {
        if (visual is SelectItem item)
        {
            return item.Label.Text == name ? item : null;
        }

        foreach (var child in visual.Children)
        {
            if (Find(child, name) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private sealed record Plant(int Key, string Name);

    private sealed class ChoiceSource() : CellSource(new CellAxis(20, 24), new CellAxis(4, 140))
    {
        public string Text { get; set; } = "";

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));

        public override string GetText(CellPosition cell) => cell == default ? Text : "";

        public override bool CanWrite(CellPosition cell) => cell == default;

        public override CellEditor CreateEditor(CellPosition cell, CellEditStart start) => new ChoiceEditor(new State<string>(Text));

        public override string? SetText(CellPosition cell, string text)
        {
            Text = text;
            return null;
        }
    }

    private sealed class ChoiceEditor(State<string> text) : CellEditor(new Select<string>(text, s_names))
    {
        public override object? Value => text.Value;
    }
}
