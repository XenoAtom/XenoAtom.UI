// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a component says about its place counts for its content too.</summary>
[TestClass]
public sealed class StructureAlignmentTests
{
    [TestMethod]
    public void ContentOfOneThatStretches_FillsIt()
    {
        var content = new ZStack(new TextBlock("Short"));
        var part = new Part(content) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        using var app = TestApplication.Show(new ZStack(part) { Width = 200, Height = 100 });
        Assert.AreEqual(new SizeF64(200, 100), part.Size);
        Assert.AreEqual(new SizeF64(200, 100), content.Size);

        // It can change while the app runs.
        app.Run(() => part.VerticalAlignment = VerticalAlignment.Auto);
        Assert.AreEqual(200, content.Size.Width);
        Assert.IsLessThan(50, content.Size.Height);
    }

    [TestMethod]
    public void ContentWithAnAlignmentOfItsOwn_KeepsIt()
    {
        var content = new ZStack(new TextBlock("Short")) { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.End };
        using var app = TestApplication.Show(new ZStack(new Part(content) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }) { Width = 200, Height = 100 });
        Assert.IsLessThan(50, content.Size.Height);
        Assert.AreEqual(100, content.Position.Y + content.Size.Height);
        Assert.AreEqual(200, content.Position.X + content.Size.Width);
    }

    private sealed class Part(Visual content) : Component
    {
        protected override Visual Build() => content;
    }
}
