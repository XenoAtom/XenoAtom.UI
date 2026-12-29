// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class SemanticTests
{
    [TestMethod]
    public void Tree_HasWhatCounts()
    {
        var button = new Button(new HStack("Save", "all"));
        using var app = new TestApplication(() => new Window("Editor")
        {
            Content = new Plate(new VStack("Hello", button, new Button("X") { Name = "Close", IsEnabled = false }, new HStack("in a group") { Name = "Status" })),
        });
        app.Find(Role.Button, "Save all").Focus();
        Assert.AreEqual("""
            Window "Editor"
              Text "Hello"
              Button "Save all" (Focused)
              Button "Close" (Disabled)
              Group "Status"
                Text "in a group"
            """.ReplaceLineEndings("\n"), app.Window.GetSemanticTree().ToString());
        var node = app.Window.GetSemanticTree().Children[1];
        Assert.AreSame(button, node.Visual);
        Assert.AreEqual(SemanticActions.Press | SemanticActions.Focus, node.Actions);
        Assert.AreEqual(button.GetPositionInWindow(), node.Bounds.TopLeft);
    }

    [TestMethod]
    public void Find_SaysWhatIsThere()
    {
        using var app = new TestApplication(CounterTests.CreateCounter);
        var none = Assert.ThrowsExactly<InvalidOperationException>(() => app.Find(Role.Button, "Klick"));
        Assert.Contains("Button \"Click\"", none.Message);
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Find(Role.Button));
    }

    [TestMethod]
    public void Perform_TakesOnlyItsActions()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = "text" });
        var node = app.Window.GetSemanticTree().Children[0];
        Assert.ThrowsExactly<ArgumentException>(() => node.Perform(SemanticActions.Press));
        Assert.ThrowsExactly<ArgumentException>(() => node.Perform(SemanticActions.None));
        app.Window.Content = new Button("Go");
        app.Turn();
        node = app.Window.GetSemanticTree().Children[0];
        Assert.ThrowsExactly<ArgumentException>(() => node.Perform(SemanticActions.Press | SemanticActions.Focus));
        app.Window.Content = null;
        Assert.IsFalse(node.Perform(SemanticActions.Press), "The button has left the window.");
    }
}
