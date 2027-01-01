// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A field for what somebody searches, whose term waits for the last key.</summary>
[TestClass]
public sealed class SearchBoxTests
{
    private static readonly string[] s_names = ["Ash", "Birch", "Cedar", "Elm", "Fir"];

    [TestMethod]
    public void SearchBox_KeepsTheContract() => ControlContract.Verify(
        static probe => new SearchBox { Name = "Search", ResultCount = 2, TotalCount = 48 }.OnCommitted(probe.Acted),
        new ContractOptions { Change = static control => ((SearchBox)control).Text = ((SearchBox)control).Text == "a" ? "b" : "a" });

    [TestMethod]
    public void SearchBox_LooksLikeTimbre() => StateSheet.Capture(static () => new SearchBox { Name = "Search", Width = 210, ResultCount = 12, TotalCount = 480 }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Focused", static (_, box) => box.Focus()),
            new("With results", static (_, box) => Get(box).Text = "melody"),
            new("Without a total", static (_, box) => (Get(box).Text, Get(box).TotalCount) = ("melody", null)),
            new("Disabled", static (_, box) => (Get(box).Text, Get(box).IsEnabled) = ("melody", false)),
            new("From right to left", static (app, box) =>
            {
                app.Window.FlowDirection = FlowDirection.RightToLeft;
                Get(box).Text = "melody";
            }),
        ],
    }).Verify();

    [TestMethod]
    public void TheTerm_WaitsUntilTheLastKeyIsAMomentAgo()
    {
        var box = new SearchBox { Name = "Search" };
        var terms = new List<string>();
        using var app = Show(new VStack(box, new TextBlock(() =>
        {
            terms.Add(box.Term);
            return "";
        })));
        app.Run(() => box.Focus());
        app.Type("a");
        app.Advance(TimeSpan.FromMilliseconds(100));
        app.Type("b");
        app.Advance(TimeSpan.FromMilliseconds(100));
        Assert.AreEqual("ab", box.Text);
        Assert.AreSequenceEqual([""], terms);
        app.Advance(TimeSpan.FromMilliseconds(30));
        Assert.AreSequenceEqual(["", "ab"], terms);

        // The next keys begin with this term, and an empty field does not wait.
        app.Type("c");
        Assert.AreEqual("ab", box.Term);
        app.PressKey(Key.Escape);
        Assert.AreSequenceEqual(["", "ab", ""], terms);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreSequenceEqual(["", "ab", ""], terms);
    }

    [TestMethod]
    public void TheTerm_IsThereAtOnce_AfterEnter_AndFromTheApp()
    {
        var text = new State<string>("first");
        var box = new SearchBox { Name = "Search" }.Text(text);
        var terms = new List<string>();
        using var app = Show(new VStack(box, new TextBlock(() =>
        {
            terms.Add(box.Term);
            return "";
        })));
        app.Run(() => box.Focus());
        app.PressKey(Key.End);
        app.Type("x");
        Assert.AreEqual("firstx", text.Value);
        Assert.AreEqual("first", box.Term);
        app.PressKey(Key.Enter);
        app.Run(() => text.Value = "other");
        Assert.AreSequenceEqual(["first", "firstx", "other"], terms);

        app.Find(Role.SearchBox, "Search").Fill("filled");
        Assert.AreEqual("filled", box.Term);
        app.Run(() => box.Delay = TimeSpan.Zero);
        app.Type("y");
        Assert.AreEqual(text.Value, box.Term);
    }

    [TestMethod]
    public void AList_ShowsWhatIsFound_AndGetsTheKeyboard()
    {
        var names = new BindableList<string>(s_names);
        var box = new SearchBox { Name = "Search" };
        var list = new ListView<string, string>(names, static name => name) { ItemContent = static (name, _) => new TextBlock(() => name.Value), Name = "Trees" }.Filter(() =>
        {
            var term = box.Term;
            return name => name.Contains(term, StringComparison.OrdinalIgnoreCase);
        });
        box.ResultCount(() => list.ItemCount).TotalCount(() => names.Count).Results = list;
        using var app = Show(new VStack(box, list));
        app.Find(Role.SearchBox, "Search").Click();
        app.Type("r");
        app.Advance(TimeSpan.FromMilliseconds(200));
        Assert.AreEqual(3, app.FindAll(Role.ListItem).Count);
        Assert.AreEqual("3 of 5", app.Find(Role.Status).Name);
        app.PressKey(Key.Down);
        Assert.IsTrue(list.IsFocused);

        app.Run(() => box.Focus());
        app.PressKey(Key.Escape);
        Assert.IsTrue(box.IsFocused);
        Assert.AreEqual(5, app.FindAll(Role.ListItem).Count);
        Assert.IsEmpty(app.FindAll(Role.Status));
        app.PressKey(Key.Escape);
        Assert.IsTrue(list.IsFocused);
    }

    [TestMethod]
    public void ThePlaceholder_CanBeAnother()
    {
        var box = new SearchBox { Name = "Trees" };
        using var app = Show(box);
        Assert.AreEqual("Search", app.Find(Role.SearchBox, "Trees").Help);
        app.Run(() => box.Placeholder = "Filter");
        Assert.AreEqual("Filter", app.Find(Role.SearchBox, "Trees").Help);
        app.Run(() => box.Placeholder = "");
        Assert.AreEqual("", app.Find(Role.SearchBox, "Trees").Help ?? "");
        app.Run(() => box.Placeholder = null);
        Assert.AreEqual("Search", app.Find(Role.SearchBox, "Trees").Help);
    }

    private static SearchBox Get(TestNode node) => node.As<SearchBox>().Visual;

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 240, Content = content });
}
