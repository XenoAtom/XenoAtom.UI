// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Texts that change all the time.</summary>
[TestClass]
public sealed class LiveTextTests
{
    private const string Long = "words that go on for so long that they need a second line and then a third one";

    /// <summary>Where a text can be. Each of them asks for other widths.</summary>
    public static IEnumerable<object[]> Places =>
    [
        ["counter", (Func<TextBlock, Visual>)(static text => text)],
        ["fixed width", (Func<TextBlock, Visual>)(static text => new VStack(text.Width(150)))],
        ["wrapped", (Func<TextBlock, Visual>)(static text => new VStack(text) { Width = 120 })],
        ["beside a button", (Func<TextBlock, Visual>)(static text => new HStack(text, new Button("Stop")))],
        ["in a grid", (Func<TextBlock, Visual>)(static text => new Grid().Columns(Track.Auto, Track.Share(1)).Cell(0, 0, "Name").Cell(0, 1, text))],
        ["in a narrow column", (Func<TextBlock, Visual>)(static text => new HStack(new Grid().Columns(Track.Auto.Max(90)).Cell(0, 0, text), new Probe(150, 10)))],
        ["on a button", (Func<TextBlock, Visual>)(static text => new Button(text))],
        ["capitals", (Func<TextBlock, Visual>)(static text => new VStack(text.Kind(TextKind.Overline)))],
        ["one line", (Func<TextBlock, Visual>)(static text => new VStack(text.Wrapping(TextWrapping.NoWrap)) { Width = 120 })],
        ["two lines in the middle", (Func<TextBlock, Visual>)(static text => new VStack(text.MaxLines(2).TextAlign(TextAlign.Center)) { Width = 120 })],
        ["start and end", (Func<TextBlock, Visual>)(static text => new VStack(text.MaxLines(1).Trimming(TextTrimming.Middle)) { Width = 70 })],
        ["right to left", (Func<TextBlock, Visual>)(static text => new VStack(text) { FlowDirection = FlowDirection.RightToLeft })],
    ];

    [TestMethod]
    [DynamicData(nameof(Places))]
    [DoNotParallelize]
    public void TextThatChanges_AllocatesNothing(string name, Func<TextBlock, Visual> place)
    {
        foreach (var words in (string[])["times", Long])
        {
            var count = new State<int>(1000);
            using var app = Show(place(new TextBlock(() => $"{count.Value} {words}")));
            Assert.AreEqual(0, app.Allocations(() =>
            {
                count.Value = 1000 + ((count.Value + 7) % 9000);
                app.Turn();
            }), $"{name}, {words}");
        }
    }

    /// <summary>The memory of the last text is used again. Nothing of it can be left.</summary>
    [TestMethod]
    [DynamicData(nameof(Places))]
    public void EachText_IsAsInANewWindow(string name, Func<TextBlock, Visual> place)
    {
        var random = new Random(1);
        string[] texts = [.. Enumerable.Range(0, 30).Select(i => random.Next(4) switch
        {
            0 => $"{random.Next(100000)}",
            1 => $"{random.Next(10)} {Long}",
            2 => $"two\nlines {i}",
            _ => i % 7 == 3 ? "" : $"{i} of many words",
        })];
        var shown = new List<(SizeF64 Size, byte[] Picture)>();
        var text = new State<string>(texts[0]);
        using (var app = Show(place(new TextBlock(() => $"{text.Value}"))))
        {
            foreach (var next in texts)
            {
                text.Value = next;
                app.Turn();
                shown.Add((app.Window.Content!.Size, app.Capture().Pixels.ToArray()));
            }
        }

        for (var i = 0; i < texts.Length; i++)
        {
            using var app = Show(place(new TextBlock(texts[i])));
            Assert.AreEqual(app.Window.Content!.Size, shown[i].Size, $"{name}, {i}: {texts[i]}");
            Assert.IsTrue(app.Capture().Pixels.SequenceEqual(shown[i].Picture), $"{name}, {i}: {texts[i]}");
        }
    }

    [TestMethod]
    public void TextThatIsSetOnce_KeepsTheFasterLines()
    {
        var text = new TextBlock("Loading");
        using var app = Show(text);
        Assert.IsFalse(text.Shown!.IsReusable);
        text.Text = "Ready";
        app.Turn();
        Assert.IsFalse(text.Shown!.IsReusable, "A text that is set once more still stays.");
        text.Text = "1 file";
        app.Turn();
        Assert.IsTrue(text.Shown!.IsReusable);
        var shown = text.Shown;
        text.Text = "2 files";
        app.Turn();
        Assert.AreSame(shown, text.Shown);
        Assert.AreEqual("2 files", text.Shown!.Text.ToString());
        Assert.AreEqual("Window \"Test\"\n  Text \"2 files\"", app.Inspector.Capture(default).ToString());
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 260, Height = 160, Content = content });

    [TestMethod]
    [DoNotParallelize]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void TextWhoseColumnChanges_AllocatesNothing(FlowDirection direction)
    {
        var state = new State<int>(0);
        var words = Enumerable.Range(2, 8).Select(i => string.Concat(Enumerable.Repeat("Long text that wraps with words. ", i))).ToArray();
        var grid = new Grid().Cell(0, 0, new TextBlock(() => $"{words[state.Value % 8]}")).Cell(0, 1, new Probe(150, 10) { Shrink = 1 });
        using var app = new TestApplication(() => new Window("Test") { Content = grid, Width = 300, Height = 100, FlowDirection = direction });
        Cycle();
        Assert.AreEqual(0L, app.Allocations(Cycle));

        void Cycle()
        {
            for (var i = 0; i < 8; i++)
            {
                state.Value++;
                app.Turn();
            }
        }
    }
}
