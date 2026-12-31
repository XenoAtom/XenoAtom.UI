// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The bar of an editor is higher where it is narrow. Who lays out an editor can ask for several widths.</summary>
[TestClass]
public sealed class EditorBarWidthTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void EditorInSplitters_HasTheSpaceForItsBar(int depth)
    {
        var editor = new CodeEditor { Document = new(string.Join('\n', Enumerable.Range(1, 60).Select(static number => $"Line {number} of the text"))) };
        Visual content = editor;
        for (var i = 0; i < depth; i++)
        {
            content = new Splitter(content, new TextBlock("Beside")) { IsVertical = i % 2 == 1, Share = .7 };
        }

        using var app = new TestApplication(() => new Window("Bar") { Width = 900, Height = 400, MinSize = default, Content = content }, scale: 1);
        app.Run(editor.ShowLineBar);
        app.FinishMotion();
        var heights = new HashSet<double>();
        for (var width = 900; width > 200; width -= 35)
        {
            app.Resize(new SizeF64(width, 400));
            app.Type("1");
            app.FinishMotion();
            var bar = editor.CornerPart!;
            heights.Add(bar.Size.Height);
            Assert.AreEqual(bar.Size.Height + 16, editor.Surface.Padding.Top, 1, $"{width}");
        }

        Assert.IsGreaterThan(1, heights.Count, "The bar has other heights where it is narrow.");
    }
}
