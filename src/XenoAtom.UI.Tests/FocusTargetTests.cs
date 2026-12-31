// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Which control of a tab gets the keyboard when the user has not worked there yet.</summary>
[TestClass]
public sealed class FocusTargetTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADocumentWithTools_GivesItToItsText(bool comesLater)
    {
        var (tool, text, isThere) = (new Button(new TextBlock("Find")), new TextBox(), new State<bool>(true));
        DockView dock = null!;
        using var app = new TestApplication(() =>
        {
            dock = new DockView(key =>
            {
                DockPane pane = null!;
                return pane = new DockPane(key.Name, () =>
                {
                    if (key.Name != "a")
                    {
                        return new Button(new TextBlock("Other"));
                    }

                    pane.FocusTarget = text;
                    return new VStack(tool, comesLater ? new If(isThere, () => text) : text);
                }) { IsDocument = true };
            }) { Layout = new DockLayout(new DockGroup("b", "a")) };
            return new Window("Docks") { Content = dock, Width = 600, Height = 400 };
        });
        app.Activate();
        app.Run(() => dock.Show("a"));
        app.Turn();
        Assert.IsTrue(text.IsFocused);

        // From then on it is the one that had it last.
        app.Run(() => tool.Focus());
        app.Run(() => dock.Show("b"));
        app.Turn();
        Assert.IsFalse(tool.IsFocused);
        app.Run(() => dock.Show("a"));
        app.Turn();
        Assert.IsTrue(tool.IsFocused);
    }

    [TestMethod]
    public void OneThatIsNotThere_LeavesItToTheFirst()
    {
        var tool = new Button(new TextBlock("Find"));
        TabView view = null!;
        using var app = new TestApplication(() => new Window("Tabs")
        {
            Content = view = new TabView(new Tab("a", new TextBlock("A")), new Tab("b", new VStack(tool)) { FocusTarget = new TextBox() }), Width = 400, Height = 300,
        });
        app.Activate();
        app.Run(() =>
        {
            view.SelectedTab = view.Tabs[1];
            view.FocusContent();
        });
        app.Turn();
        Assert.IsTrue(tool.IsFocused);
    }
}
