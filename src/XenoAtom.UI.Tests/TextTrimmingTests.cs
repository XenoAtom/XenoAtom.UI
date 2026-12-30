// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A text that has less room than it needs, or more.</summary>
[TestClass]
public sealed class TextTrimmingTests
{
    private const string Path = "/Users/ada/projects/looms/notes on the engine.txt";

    [TestMethod]
    public void OneLine_EndsWithAnEllipsis()
    {
        var text = new TextBlock(Path).Wrapping(TextWrapping.NoWrap);
        using var app = Show(new VStack(text) { Width = 120 });
        Assert.AreEqual(18, text.Size.Height);
        Assert.IsTrue(text.Size.Width <= 120);
        Assert.IsTrue(text.IsTrimmed);
        Assert.IsTrue(text.Shown!.Lines[0].HasEllipsis);
        Assert.AreEqual(Path, app.Find(Role.Text).Name, "A screen reader gets all of it.");
    }

    [TestMethod]
    public void MaxLines_LimitsTheHeight()
    {
        var text = new TextBlock("one two three four five six seven eight nine ten").MaxLines(2);
        using var app = Show(new VStack(text) { Width = 100 });
        Assert.AreEqual(36, text.Size.Height);
        Assert.IsTrue(text.IsTrimmed);
        Assert.IsTrue(text.Shown!.Lines[1].HasEllipsis);
        text.MaxLines = 0;
        app.Turn();
        Assert.IsTrue(text.Size.Height > 36);
        Assert.IsFalse(text.IsTrimmed);
        text.MaxLines = -1;
        app.Turn();
        Assert.IsFalse(text.IsTrimmed, "It is no limit either.");
    }

    [TestMethod]
    public void Middle_KeepsTheStartAndTheEnd()
    {
        var text = new TextBlock(Path) { MaxLines = 1, Trimming = TextTrimming.Middle };
        var panel = new VStack(text);
        using var app = Show(panel);
        Assert.AreEqual(Path, text.Shown!.LaidOutText.ToString());
        Assert.IsFalse(text.IsTrimmed);
        var full = text.Size.Width;
        var last = Path.Length;
        for (var width = Math.Floor(full) - 1; width >= 0; width -= 7)
        {
            panel.Width = width;
            app.Turn();
            var shown = text.Shown!.LaidOutText.ToString();
            var parts = shown.Split('\u2026');
            Assert.HasCount(2, parts);
            Assert.IsTrue(text.IsTrimmed);
            Assert.IsTrue(Path.StartsWith(parts[0], StringComparison.Ordinal) && Path.EndsWith(parts[1], StringComparison.Ordinal), shown);
            Assert.IsTrue(parts[0].Length - parts[1].Length is 0 or 1, shown);
            Assert.IsTrue(shown.Length <= last, shown);
            Assert.IsTrue(shown.Length == 1 || text.Shown.Width <= width + .1, $"{shown}, {width}");
            Assert.AreEqual(Path, app.Find(Role.Text).Name);
            last = shown.Length;
        }

        panel.Width = full + 1;
        app.Turn();
        Assert.IsFalse(text.IsTrimmed);
    }

    [TestMethod]
    public void Middle_KeepsCharactersWhole()
    {
        const string Family = "\U0001F468\u200D\U0001F469\u200D\U0001F467";
        var text = new TextBlock(string.Concat(Enumerable.Repeat(Family, 8))) { MaxLines = 1, Trimming = TextTrimming.Middle };
        var panel = new VStack(text);
        using var app = Show(panel);
        for (var width = 100; width > 0; width -= 9)
        {
            panel.Width = width;
            app.Turn();
            foreach (var part in text.Shown!.LaidOutText.ToString().Split('\u2026'))
            {
                Assert.AreEqual(0, part.Length % Family.Length);
            }
        }
    }

    [TestMethod]
    public void Middle_OfSeveralLines_IsTheEnd()
    {
        var text = new TextBlock("one\ntwo") { MaxLines = 1, Trimming = TextTrimming.Middle };
        using var app = Show(new VStack(text) { Width = 100 });
        Assert.IsTrue(text.IsTrimmed);
        Assert.AreEqual("one\ntwo", text.Shown!.LaidOutText.ToString());
        Assert.IsTrue(text.Shown!.Lines[0].HasEllipsis);
    }

    [TestMethod]
    public void None_ShowsNoSign()
    {
        var text = new TextBlock(Path) { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.None };
        using var app = Show(new VStack(text) { Width = 100 });
        Assert.IsFalse(text.IsTrimmed);
        Assert.IsTrue(text.Shown!.Width > 100);
        Assert.IsFalse(text.Shown.Lines[0].HasEllipsis);
    }

    [TestMethod]
    public void NewWidths_GiveWhatANewWindowGives()
    {
        foreach (var trimming in Enum.GetValues<TextTrimming>())
        {
            foreach (var wrapping in Enum.GetValues<TextWrapping>())
            {
                foreach (var maxLines in (int[])[0, 1, 2])
                {
                    double[] widths = [90, 80, 200, 60, 61, 400, 30, 150];
                    var shown = new List<(SizeF64 Size, byte[] Picture)>();
                    var panel = new VStack(Create());
                    using (var app = Show(panel))
                    {
                        foreach (var width in widths)
                        {
                            panel.Width = width;
                            app.Turn();
                            shown.Add((panel.Size, app.Capture().Pixels.ToArray()));
                        }
                    }

                    for (var i = 0; i < widths.Length; i++)
                    {
                        using var app = Show(new VStack(Create()) { Width = widths[i] });
                        var name = string.Create(CultureInfo.InvariantCulture, $"{trimming}, {wrapping}, {maxLines}, {widths[i]}");
                        Assert.AreEqual(app.Window.Content!.Size, shown[i].Size, name);
                        Assert.IsTrue(app.Capture().Pixels.SequenceEqual(shown[i].Picture), name);
                    }

                    TextBlock Create() => new("Pneumonoultramicroscopic is a long word\nin a text") { Trimming = trimming, Wrapping = wrapping, MaxLines = maxLines };
                }
            }
        }
    }

    /// <summary>The first and the last column with a letter say where the lines are.</summary>
    [TestMethod]
    [DataRow("Text")]
    [DataRow("Several lines that are not equally long")]
    public void Lines_StandAtTheirSide(string words)
    {
        var text = new TextBlock(words) { HorizontalAlignment = HorizontalAlignment.Stretch };
        var panel = new VStack(text) { Width = 100 };
        using var app = Show(panel);
        foreach (var direction in (FlowDirection[])[FlowDirection.LeftToRight, FlowDirection.RightToLeft, FlowDirection.LeftToRight])
        {
            panel.FlowDirection = direction;
            foreach (var align in Enum.GetValues<TextAlign>())
            {
                text.TextAlign = align;
                app.Turn();
                Assert.AreEqual(100, text.Size.Width);
                var (first, last) = FindInk(app, panel);
                var isAtLeft = align == (direction == FlowDirection.LeftToRight ? TextAlign.Start : TextAlign.End);
                var name = $"{align}, {direction}: {first} to {last}";
                if (align == TextAlign.Center)
                {
                    Assert.AreEqual(first, 99 - last, 2, name);
                    Assert.IsTrue(first > 2, name);
                }
                else
                {
                    Assert.IsTrue(isAtLeft ? first <= 2 && last < 97 : first > 2 && last >= 97, name);
                }
            }
        }
    }

    private static (int First, int Last) FindInk(TestApplication app, Visual visual)
    {
        var picture = app.Capture();
        var place = visual.GetPositionInWindow();
        var (first, last) = (int.MaxValue, -1);
        for (var y = 0; y < (int)visual.Size.Height; y++)
        {
            for (var x = 0; x < (int)visual.Size.Width; x++)
            {
                if (!GetPixel((int)place.X + x, (int)place.Y + y).SequenceEqual(GetPixel(picture.Width - 1, picture.Height - 1)))
                {
                    (first, last) = (Math.Min(first, x), Math.Max(last, x));
                }
            }
        }

        return (first, last);

        ReadOnlySpan<byte> GetPixel(int x, int y) => picture.Pixels.Slice((y * picture.Stride) + (x * 4), 4);
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 500, Height = 200, Content = content });
}
