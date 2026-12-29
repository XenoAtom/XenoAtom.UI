// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class InspectorVisibilityTests
{
    [TestMethod]
    public void Hidden_IsOnlyInTheVisualTree()
    {
        var button = new Button("Go");
        var stack = new VStack(button);
        using var app = Show(new VStack("a", stack));
        stack.IsVisible = false;
        app.Turn();
        Assert.AreEqual("Window \"Test\"\n  Text \"a\"", app.Inspector.Capture(default).ToString());

        var all = app.Inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual });
        foreach (var visual in (Visual[])[stack, button, (Visual)button.Content!])
        {
            Assert.IsTrue(all.TryGetNode(app.Inspector.GetNode(visual).Number, out var node));
            Assert.IsFalse(node.IsVisible, $"{visual}");
        }
    }

    [TestMethod]
    public void Hidden_TakesNoAction()
    {
        var clicks = 0;
        var button = new Button("Go").Click(() => clicks++);
        var plate = new Plate(button);
        using var app = Show(plate);
        var target = app.Inspector.GetNode(button);
        Assert.IsTrue(app.Inspector.Perform(target, SemanticActions.Press, default));
        plate.IsVisible = false;
        Assert.IsFalse(app.Inspector.Perform(target, SemanticActions.Press, default));
        plate.IsVisible = true;
        Assert.IsTrue(app.Inspector.Perform(target, SemanticActions.Press, default));
        Assert.AreEqual(2, clicks);
    }

    [TestMethod]
    public void CutOffCompletely_IsNotVisible()
    {
        var (part, gone) = (new Button("part") { Margin = new InsetsF64(0, 20, 0, 0) }, new Button("gone") { Margin = new InsetsF64(0, 60, 0, 0), MinHeight = 20 });
        var clip = new ZStack(part, gone) { Width = 50, Height = 40, ClipToBounds = true };
        using var app = Show(clip);
        Assert.AreEqual((true, false), Get());
        clip.ClipToBounds = false;
        app.Turn();
        Assert.AreEqual((true, true), Get());

        (bool Part, bool Gone) Get()
        {
            var snapshot = app.Inspector.Capture(default);
            return (snapshot.Nodes.Single(static node => node.Name == "part").IsVisible, snapshot.Nodes.Single(static node => node.Name == "gone").IsVisible);
        }
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 200, Content = content });
}
