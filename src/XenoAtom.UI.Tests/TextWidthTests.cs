// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class TextWidthTests
{
    /// <summary>The width of a text ends on a pixel, and the text must keep its line in it, also when its width is only the last bit of a number larger.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(1.75)]
    [DataRow(3)]
    public void Text_KeepsItsLineInItsOwnWidth(double scale)
    {
        var kinds = Enum.GetValues<TextKind>();
        for (var length = 1; length < 60; length += 6)
        {
            var texts = kinds.SelectMany(kind => Enumerable.Range(length, 6).Select(count => new TextBlock(string.Concat(Enumerable.Repeat("i m", count))) { Kind = kind })).ToArray();
            using var app = new TestApplication(() => new Window("Test") { Width = 9000, Height = 9000, Content = new VStack([.. texts]) }, scale);
            foreach (var text in texts)
            {
                Assert.AreEqual(1, text.Bind.Layout.Peek()!.Lines.Length, $"{text.Kind}, {text.Text}, {text.Size}");
            }
        }
    }
}
