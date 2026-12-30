// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The inspection of values whose visual notifies the runs itself, so that nobody has written down who reads them.</summary>
[TestClass]
public sealed class NotifiedReadTests
{
    /// <summary>A text that changes uses the memory of its lines again, but not while the log has to tell the text from before.</summary>
    [TestMethod]
    public void ChangeLog_TellsOldTexts_OfATextThatChangesOften()
    {
        var number = new State<int>(0);
        var text = new TextBlock(() => $"Number {number.Value}");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = text });
        for (var i = 1; i < 5; i++)
        {
            number.Value = i;
            app.Turn();
        }

        Assert.IsTrue(text.Shown!.IsReusable);
        var changes = app.Inspector.Changes;
        using var listening = changes.Listen();
        for (var i = 5; i < 8; i++)
        {
            number.Value = i;
            app.Turn();
        }

        var texts = changes.GetEntries().Where(static entry => entry.Name == "Layout").Select(static entry => (entry.OldValue, entry.NewValue)).ToArray();
        CollectionAssert.AreEqual(new[] { ("\"Number 4\"", "\"Number 5\""), ("\"Number 5\"", "\"Number 6\""), ("\"Number 6\"", "\"Number 7\"") }, texts);
    }

    [TestMethod]
    public void Details_TellTheSource_OfAPropertyThatTheVisualNotifies()
    {
        var width = new State<double>(50) { Name = "width" };
        var label = new State<string?>("Hi") { Name = "label" };
        var text = new TextBlock();
        text.Bind.Width.BindTo(width);
        text.Bind.Text.BindTo(label);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = text });

        var details = app.Inspector.GetDetails(text.GetNodeRef())!;

        var measure = details.Reads.Single(static run => run.Run == RunKind.Measure).Reads;
        Assert.IsTrue(measure.Any(static read => read.Name.Contains("width", StringComparison.Ordinal)), string.Join(", ", measure));
        Assert.IsTrue(measure.Any(static read => read.Name.Contains("label", StringComparison.Ordinal)), string.Join(", ", measure));
    }

    /// <summary>A phase that writes for an earlier one makes it run again. The log tells which run has written, and what ran because of it.</summary>
    [TestMethod]
    public void ChangeLog_TellsWhatALayoutWrites()
    {
        var other = new Probe(10, 10);
        var writer = new WriterInArrange(other);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(other, writer) });
        using var listening = app.Inspector.Changes.Listen();
        writer.Height = 40;
        app.Turn();

        Assert.AreEqual(40, other.Size.Width);
        var entries = app.Inspector.Changes.GetEntries();
        var write = entries.Single(static entry => entry is { Name: "Width", Kind: ChangeKind.Write });
        Assert.AreEqual((RunKind.Arrange, writer.GetNodeRef()), (write.Writer, write.WriterTarget), app.Inspector.Changes.ToString());
        Assert.IsTrue(entries.Any(entry => entry.Cause == write.Number && entry is { Kind: ChangeKind.Run, Run: RunKind.Measure }), app.Inspector.Changes.ToString());
    }

    private sealed class WriterInArrange(Visual other) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(20, 20));

        protected override void OnArrange(ArrangeContext context) => other.Width = context.Bounds.Height;
    }
}
