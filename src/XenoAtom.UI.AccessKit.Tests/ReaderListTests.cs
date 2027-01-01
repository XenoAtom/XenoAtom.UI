// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit.Tests;

/// <summary>A list that keeps the keyboard, and has rows only for what can be seen.</summary>
[TestClass]
public class ReaderListTests
{
    [TestMethod]
    public void TheRowOfTheKeys_HasTheKeyboardForAReader()
    {
        var (bridge, app, _) = Create();
        using (app)
        {
            app.PressKey(Key.Tab);
            app.Turn();
            Assert.AreEqual(bridge.Window.Model.Find("Numbers").Id, bridge.Window.Model.Focus);
            AssertActive(bridge, "0", 0);
            app.PressKey(Key.Down);
            app.Turn();
            AssertActive(bridge, "1", 1);

            // Its row is made in the same turn, and one that was scrolled away goes to it.
            app.PressKey(Key.End);
            app.Turn();
            AssertActive(bridge, "99999", 99_999);
            app.PressKey(Key.PageUp);
            app.Turn();
            app.PressKey(Key.Home);
            app.Turn();
            AssertActive(bridge, "0", 0);
        }
    }

    [TestMethod]
    public void AListWithoutItems_HasTheKeyboardItself()
    {
        var (bridge, app, items) = Create();
        using (app)
        {
            app.PressKey(Key.Tab);
            app.Turn();
            app.Run(items.Clear);
            app.Turn();
            var list = bridge.Window.Model.Find("Numbers");
            Assert.AreEqual(list.Id, bridge.Window.Model.Focus);
            Assert.IsNull(list.ActiveDescendant);
            Assert.AreEqual(0, list.SizeOfSet);
        }
    }

    [TestMethod]
    public void TheRowOfAnItemThatGoes_IsNotTheOneOfTheKeysAnyMore()
    {
        var (bridge, app, items) = Create();
        using (app)
        {
            app.PressKey(Key.Tab);
            app.PressKey(Key.Down);
            app.Turn();
            app.Run(() => items.RemoveAt(1));
            app.Turn();
            var list = bridge.Window.Model.Find("Numbers");
            Assert.AreEqual(99_999, list.SizeOfSet);
            Assert.AreEqual("2", bridge.Window.Model[list.ActiveDescendant!.Value].Label);
        }
    }

    /// <summary>A click of a reader does what one of a person does: it selects the row, and does not open it.</summary>
    [TestMethod]
    [DataRow(SelectionMode.One, "3", null)]
    [DataRow(SelectionMode.None, null, "3")]
    public void AClickOfAReader_SelectsTheRow(SelectionMode mode, string? selected, string? opened)
    {
        string? last = null;
        var selection = new ItemSelection<int>();
        var (bridge, app, _) = Create(list =>
        {
            (list.SelectionMode, list.Selection) = (mode, selection);
            list.OnActivated(e => last = e.Value.ToString(CultureInfo.InvariantCulture));
        });
        using (app)
        {
            var row = bridge.Window.Model.Find("3");
            Assert.IsTrue(row.Has(accesskit_action.ACCESSKIT_ACTION_CLICK));
            Assert.IsTrue(row.Has(accesskit_action.ACCESSKIT_ACTION_SCROLL_INTO_VIEW));
            bridge.Window.Reader!.Act(new ReaderAction(row.Id, SemanticActions.Press | SemanticActions.Toggle | SemanticActions.Select | SemanticActions.Focus));
            app.Turn();
            Assert.AreEqual(selected is not null, selection.Contains(3));
            Assert.AreEqual(opened, last);
        }
    }

    /// <summary>A reader with a cursor of its own goes from row to row. There is always a next one, because it asks to see the one where it is.</summary>
    [TestMethod]
    public void AReaderThatGoesFromRowToRow_ComesPastTheLastOneThatWasThere()
    {
        var (bridge, app, _) = Create();
        using (app)
        {
            for (var i = 0; i < 100; i++)
            {
                var row = bridge.Window.Model.Find(i.ToString(CultureInfo.InvariantCulture));
                bridge.Window.Reader!.Act(new ReaderAction(row.Id, SemanticActions.ScrollIntoView));
                app.Turn();
                var positions = GetRows(bridge).Select(static row => row.PositionInSet).OfType<int>().ToArray();
                Assert.IsGreaterThan(5, positions.Length);
                Assert.AreSequenceEqual(positions.Order(), positions);
            }
        }
    }

    /// <summary>The header of a group is a heading between the rows, and is not counted as one of them.</summary>
    [TestMethod]
    public void TheHeaders_AreHeadingsBetweenTheRows()
    {
        var (bridge, app, items) = Create(static list =>
        {
            list.RowHeight = 28;
            list.ItemGroup = static item => (item / 3).ToString("00000", CultureInfo.InvariantCulture);
            list.GroupHeader = static group => new TextBlock(() => $"Group {group.Value.Name}") { Kind = TextKind.Body };
        });
        using (app)
        {
            app.PressKey(Key.Tab);
            app.Turn();
            AssertActive(bridge, "0", 0);
            for (var i = 1; i < 8; i++)
            {
                app.PressKey(Key.Down);
                app.Turn();
                AssertActive(bridge, i.ToString(CultureInfo.InvariantCulture), i);
            }

            var children = GetRows(bridge);
            var heading = Array.FindIndex(children, static node => node.Label == "Group 00001");
            Assert.AreEqual(accesskit_role.ACCESSKIT_ROLE_HEADING, children[heading].Role);
            Assert.IsNull(children[heading].PositionInSet);
            Assert.AreEqual(("2", "3"), (children[heading - 1].Label, children[heading + 1].Label));

            // The header of a group that ends goes, and the one at the top belongs to rows that are far away.
            app.PressKey(Key.End);
            app.Turn();
            AssertActive(bridge, "99999", 99_999);
            app.Run(() => items.RemoveAt(99_999));
            app.Turn();
            Assert.IsFalse(bridge.Window.Model.Nodes.Any(static node => node.Label == "Group 33333"));
        }
    }

    /// <summary>Gets what is in the scroll area of the list, in the order in which a reader goes through it.</summary>
    private static AccessNode[] GetRows(ModelBridge bridge)
    {
        var model = bridge.Window.Model;
        return [.. model.Find("Numbers").Children.Select(id => model[id]).Single(static node => node.Role == accesskit_role.ACCESSKIT_ROLE_SCROLL_VIEW).Children.Select(id => model[id])];
    }

    private static void AssertActive(ModelBridge bridge, string name, int index)
    {
        var model = bridge.Window.Model;
        var list = model.Find("Numbers");
        var row = model[list.ActiveDescendant!.Value];
        Assert.AreEqual((name, index, 100_000), (row.Label, row.PositionInSet, list.SizeOfSet));
    }

    private static (ModelBridge Bridge, TestApplication App, BindableList<int> Items) Create(Action<ListView<int, int>>? set = null)
    {
        var items = new BindableList<int>(Enumerable.Range(0, 100_000));
        var bridge = new ModelBridge();
        var app = new TestApplication(
            () =>
            {
                var list = new ListView<int, int>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value.ToString(CultureInfo.InvariantCulture)), Name = "Numbers", Width = 200, Height = 200 };
                set?.Invoke(list);
                return new Window("Test") { Content = list };
            },
            new TestOptions { Culture = CultureInfo.InvariantCulture, ScreenReaders = bridge });
        app.Turn();
        return (bridge, app, items);
    }
}
