// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Splitters in splitters, as the docked parts of a large app have them.</summary>
[TestClass]
public sealed class NestedSplitterTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ManySplittersInEachOther_AskThePartsForFewSizes(bool turns)
    {
        var leaf = new Leaf();
        Visual content = leaf;
        for (var i = 0; i < 8; i++)
        {
            content = new Splitter(content, new TextBlock($"Part {i}")) { IsVertical = turns && i % 2 == 0, Share = .7 };
        }

        using var app = new TestApplication(() => new Window("Splitters") { Width = 1200, Height = 900, MinSize = default, Content = content }, scale: 1);
        Assert.IsLessThanOrEqualTo(8, leaf.Sizes.Count, string.Join(", ", leaf.Sizes));

        // The next sizes come beside those of the frame before.
        for (var height = 880; height > 800; height -= 20)
        {
            leaf.Sizes.Clear();
            app.Resize(new SizeF64(1200, height));
            app.Turn();
            Assert.IsLessThanOrEqualTo(8, leaf.Sizes.Count, string.Join(", ", leaf.Sizes));
        }
    }

    // It takes the room that it gets, and tells which questions it has heard.
    private sealed class Leaf : Visual
    {
        public HashSet<LayoutConstraints> Sizes { get; } = [];

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            Sizes.Add(context.Constraints);
            return new SizeHints { Natural = new SizeF64(2000, 2000), GrowX = 1, GrowY = 1, ShrinkX = 1, ShrinkY = 1 };
        }
    }
}
