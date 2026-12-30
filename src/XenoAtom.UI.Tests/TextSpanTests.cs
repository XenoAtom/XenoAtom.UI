// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class TextSpanTests
{
    [TestMethod]
    public void Spans_HaveTheirOwnLook()
    {
        var text = new TextBlock("one two three");
        using var app = Show(text);
        var (width, plain) = (text.Size.Width, Capture(app));
        text.Spans = [new TextSpan(4, 3) { Weight = 700 }];
        app.Turn();
        Assert.AreEqual(width, text.Size.Width, "A bold letter of Recursive has the width of a light one.");
        Assert.IsFalse(plain.SequenceEqual(Capture(app)));
        text.Spans = [new TextSpan(4, 3) { IsMono = true }];
        app.Turn();
        Assert.AreNotEqual(width, text.Size.Width);
        text.Spans = [new TextSpan(4, 3) { Color = ThemeColor.Fault }];
        app.Turn();
        Assert.AreEqual(width, text.Size.Width);
        var red = Capture(app);
        Assert.IsFalse(plain.SequenceEqual(red));
        text.Spans = [new TextSpan(4, 3) { Color = ThemeColor.Fault, Decorations = TextDecorations.Underline }];
        app.Turn();
        Assert.AreEqual(width, text.Size.Width);
        Assert.IsFalse(red.SequenceEqual(Capture(app)));
        text.Spans = [new TextSpan(4, 3)];
        app.Turn();
        Assert.IsTrue(plain.SequenceEqual(Capture(app)), "A span that says nothing changes nothing.");
        text.Spans = null;
        app.Turn();
        Assert.IsTrue(plain.SequenceEqual(Capture(app)));
    }

    /// <summary>The colors are looked up when the text is drawn, so they follow the theme and the ink without new lines.</summary>
    [TestMethod]
    public void Colors_FollowTheTheme()
    {
        var text = Create();
        byte[] shown;
        using (var app = Show(text))
        {
            var lines = text.Shown;
            app.Application.Use(Theme.Aubade);
            text.Color = ThemeColor.InkSoft;
            app.Turn();
            app.Advance(TimeSpan.FromSeconds(1));
            Assert.AreSame(lines, text.Shown);
            shown = Capture(app);
        }

        using var other = new TestApplication(() =>
        {
            Application.Current.Use(Theme.Aubade);
            var same = Create();
            same.Color = ThemeColor.InkSoft;
            return new Window("Test") { Width = 300, Height = 80, Content = new VStack(same) };
        });
        Assert.IsTrue(shown.SequenceEqual(Capture(other)));

        static TextBlock Create() => new("one two three") { Spans = [new TextSpan(0, 3) { Color = ThemeColor.AccentInk }, new TextSpan(8, 5) { Color = Colors.Red }] };
    }

    [TestMethod]
    public void Trimming_KeepsTheSpans()
    {
        const string Path = "/Users/ada/projects/looms/engine.txt";
        var text = new TextBlock(Path) { MaxLines = 1, Trimming = TextTrimming.Middle, Spans = [new TextSpan(Path.Length - 10, 10) { Weight = 700, Color = ThemeColor.Fault }] };
        byte[] shown;
        string seen;
        using (var app = Show(new VStack(text) { Width = 180 }))
        {
            seen = text.Shown!.LaidOutText.ToString();
            Assert.EndsWith("engine.txt", seen);
            Assert.Contains('\u2026', seen);
            shown = Capture(app);
        }

        using var other = Show(new TextBlock(seen) { Spans = [new TextSpan(seen.Length - 10, 10) { Weight = 700, Color = ThemeColor.Fault }] });
        Assert.IsTrue(shown.SequenceEqual(Capture(other)));
    }

    /// <summary>Spans can be wrong, for example for a moment in which the text has changed already.</summary>
    [TestMethod]
    public void WrongSpans_AreCut()
    {
        var random = new Random(1);
        var text = new TextBlock();
        var panel = new VStack(text);
        using var app = Show(panel);
        for (var i = 0; i < 400; i++)
        {
            // An emoji of several characters can be cut too.
            text.Text = string.Concat(Enumerable.Range(0, random.Next(12)).Select(_ => random.Next(4) switch { 0 => "\U0001F468\u200D\U0001F469", 1 => " ", 2 => "e\u0301", _ => "word" }));
            text.Spans = [.. Enumerable.Range(0, random.Next(5)).Select(_ => new TextSpan(random.Next(-3, 40), random.Next(-2, 20))
            {
                Weight = random.Next(2) * 700,
                Color = random.Next(2) == 0 ? ThemeColor.Fault : default,
                Decorations = (TextDecorations)random.Next(4),
            })];
            (text.MaxLines, text.Trimming, panel.Width) = (random.Next(3), (TextTrimming)random.Next(3), random.Next(200));
            app.Turn();
            Assert.AreEqual(text.Text, text.Shown!.Text.ToString());
        }

        text.Spans = [new TextSpan(int.MaxValue, int.MaxValue), new TextSpan(int.MinValue, int.MaxValue), new TextSpan(1, int.MaxValue) { Weight = 700 }];
        app.Turn();
    }

    [TestMethod]
    public void Overlap_IsCut()
    {
        using var texts = new TextService();
        var style = Theme.Nocturne.Sizes.GetText(TextKind.Body);
        var layout = texts.Build(
            new TextParts("abcdefgh", style) { Colors = new SpanColors(), Spans = [new TextSpan(1, 4) { Color = Colors.Red }, new TextSpan(3, 3) { Color = Colors.Blue }] },
            texts.GetOptions(style, double.PositiveInfinity, default));
        Assert.AreEqual("0..1 0, 1..5 1, 5..6 2, 6..8 0", string.Join(", ", layout.Runs.ToArray().Select(static run => $"{run.Range.Start}..{run.Range.End} {(int)run.Style.Color.R}")));
    }

    [TestMethod]
    [DoNotParallelize]
    public void LiveTextWithSpans_AllocatesNothing()
    {
        var count = new State<int>(1000);
        var text = new TextBlock(() => $"{count.Value} files in /projects/looms/of/ada") { MaxLines = 1, Trimming = TextTrimming.Middle, Spans = [new TextSpan(0, 4) { Weight = 700, Color = ThemeColor.Fault, Decorations = TextDecorations.Underline }] };
        using var app = Show(new VStack(text) { Width = 120 });
        Assert.AreEqual(0, app.Allocations(() =>
        {
            count.Value = 1000 + ((count.Value + 7) % 9000);
            app.Turn();
        }));
    }

    private static byte[] Capture(TestApplication app) => app.Capture().Pixels.ToArray();

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 80, Content = new VStack(content) });
}
