// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the bars of a window and its places show after a change.</summary>
[TestClass]
public sealed class BarEdgeTests
{
    [TestMethod]
    public void Groups_FollowTheOrderOfThePlaces_WhenOneComesOrGoes()
    {
        var places = new BindableList<string>(["ABC", "DEF", "GHI"]);
        var list = new NavigationList<string>(new State<string>("ABC"), places) { Name = "Places", ItemGroup = static name => $"Group {name[..1]}" };
        using var app = Show(list);
        AssertGroups("A D G");
        app.Run(() => places.Insert(0, "GJJ"));
        AssertGroups("G A D");
        app.Run(() => places.RemoveAt(0));
        AssertGroups("A D G");
        app.Run(() => places.Add("AKK"));
        AssertGroups("A D G");

        void AssertGroups(string expected)
        {
            app.Turn();
            var headings = app.FindAll(Role.Heading).OrderBy(static node => node.Bounds.Top).Select(static node => node.Name![^1..]);
            Assert.AreEqual(expected, string.Join(' ', headings));
        }
    }

    [TestMethod]
    public void ANumberWithoutRoom_IsNotThere()
    {
        var names = new State<bool>(true);
        var list = new NavigationList<string>(new State<string>("Mail"), "Mail", "News") { Name = "Places", ItemNumber = static _ => 42 }.ShowsNames(() => names.Value);
        using var app = Show(list);
        var row = app.FindAll<NavigationRow>()[0].Visual;
        Assert.IsTrue(row.NumberPart.IsEffectivelyVisible);
        names.Value = false;
        app.Turn();
        Assert.IsFalse(row.NumberPart.IsEffectivelyVisible);
        Assert.AreEqual("42", app.Find(Role.ListItem, "Mail").Value);
        names.Value = true;
        app.Turn();
        Assert.IsTrue(row.NumberPart.IsEffectivelyVisible && row.NumberPart.Size.Width > 0);
    }

    [TestMethod]
    [DataRow("Ctrl+K", "Ctrl+K", "")]
    [DataRow("Ctrl+K", "Ctrl+K, S", "", DisplayName = "The first key does something already")]
    [DataRow("Ctrl+K, S", "Ctrl+K", "", DisplayName = "The key begins the other one")]
    [DataRow("Ctrl+K, S", "Ctrl+K, S", "")]
    [DataRow("Ctrl+K, S", "Ctrl+K, L", "Outer")]
    [DataRow("Ctrl+L", "Ctrl+K", "Outer")]
    public void AKeyThatAnInnerCommandHas_IsNotShown(string inner, string outer, string expected)
    {
        var bar = new StatusBar { ShowsKeys = true };
        var box = new TextBox { Name = "Box" };
        box.Commands(new Command("Inner", static () => { }) { Gesture = Parse(inner), CanExecute = static () => false });
        using var app = new TestApplication(() => new Window("Test") { Width = 600, Height = 200, Content = new VStack(box, bar) }
            .Commands(new Command("Outer", static () => { }) { Gesture = Parse(outer), Importance = CommandImportance.High }));
        app.Turn();
        Assert.AreEqual("Outer", GetKeys(bar));
        box.Focus();
        app.Turn();
        Assert.AreEqual(expected, GetKeys(bar));

        static KeySequence Parse(string text)
        {
            var keys = text.Split(", ").Select(static part => part.StartsWith("Ctrl+", StringComparison.Ordinal) ? KeyGesture.Primary(GetKey(part[5..])) : new KeyGesture(GetKey(part))).ToArray();
            return keys.Length == 1 ? keys[0] : keys[0].Then(keys[1]);
        }

        static Key GetKey(string name) => Enum.Parse<Key>(name);
    }

    [TestMethod]
    [DoNotParallelize]
    public void GoingFromOneToTheOther_AllocatesNothing()
    {
        var bar = new StatusBar { ShowsKeys = true };
        var (one, two) = (new Button("One"), new Button("Two"));
        using var app = new TestApplication(() => new Window("Test") { Width = 600, Height = 200, Content = new VStack(one, two, bar) }
            .Commands(new Command("Save", static () => { }) { Gesture = KeyGesture.Primary(Key.S), Importance = CommandImportance.High }));
        one.Focus();
        app.Turn();
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.PressKey(Key.Tab);
            app.PressKey(Key.Tab, KeyModifiers.Shift);
        }));
        Assert.AreEqual("Save", GetKeys(bar));
    }

    [TestMethod]
    public void AToolBar_HasNoMenuWithNothingInIt()
    {
        var width = new State<double>(70);
        var bar = new ToolBar();
        bar.Add(new TextBox { Name = "Search", Width = 120 });
        bar.Add(new TextBox { Name = "Other", Width = 60 });
        using var app = Show(new HStack(bar).Width(() => width.Value));
        Assert.IsFalse(bar.HasMore);
        Assert.IsFalse(app.Exists(Role.Button, "More"));
        width.Value = 130;
        app.Turn();
        Assert.IsTrue(app.Exists(Role.TextBox, "Search"), "Nobody needs the room of the button.");

        // A command can go into the menu.
        bar.Add(new Command("Save", static () => { }) { Icon = Icons.Save });
        app.Turn();
        Assert.IsTrue(bar.HasMore);
        app.Find(Role.Button, "More").Click();
        app.Turn();
        Assert.IsTrue(app.Exists(Role.MenuItem, "Save"));
    }

    private static string GetKeys(StatusBar bar)
    {
        var row = bar.KeysPart!.UntrackedChildren[0];
        return string.Join(' ', row.UntrackedChildren.ToArray().OfType<StatusItem>().Where(static item => item.IsEffectivelyVisible).Select(static item => item.Text));
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 420, Content = new VStack(content) });
}
