// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Values that are written while the layout runs.</summary>
[TestClass]
[DoNotParallelize] // It listens to the trace, which all tests share.
public sealed partial class LayoutWriteTests
{
    [TestMethod]
    public void WriteForAnEarlierPhase_RepeatsIt()
    {
        var probe = new Follower(limit: 30);
        using var app = Show(probe);
        Assert.AreEqual(30, probe.Size.Width, "It grows until it has what it wants, in one frame.");
        Assert.AreEqual(1, app.FrameCount);
    }

    [TestMethod]
    public void EndlessWrites_StopAndNameTheChain()
    {
        using var listener = new Listener();
        Trace.Listeners.Add(listener);
        try
        {
            var probe = new Follower(limit: 1000);
            var below = new Probe(10, 10);
            using var app = Show(new VStack(probe, below));
            Assert.AreEqual(1, app.FrameCount, "The frame goes on with the last layout.");
            Assert.AreEqual(10, below.Size.Width);
            Assert.AreEqual(listener.Messages.Distinct().Count(), listener.Messages.Count, "Each run says it once.");
            var messages = listener.Messages.Count;
            Assert.Contains("Follower.Extra", listener.Messages[0]);
            Assert.Contains("Arrange", listener.Messages[0]);

            var width = probe.Size.Width;
            app.Turn();
            Assert.HasCount(messages, listener.Messages);
            Assert.AreEqual(width, probe.Size.Width, "It does not try again without a change.");
            Assert.AreEqual(1, app.FrameCount);

            below.Wanted = new SizeF64(20, 20);
            app.Turn();
            Assert.AreEqual(20, below.Size.Width);
            Assert.IsTrue(probe.Size.Width > width);
        }
        finally
        {
            Trace.Listeners.Remove(listener);
        }
    }

    [TestMethod]
    public void WriteWhileDrawing_Throws()
    {
        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => Show(new WritesInRender()).Dispose());
        Assert.Contains("Count", exception.Message);
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 400, Height = 100, Content = content });

    /// <summary>Wants to be 5 wider than it is, up to a limit.</summary>
    private sealed partial class Follower(double limit) : Visual
    {
        [Bindable]
        private partial double Extra { get; set; }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(5 + Extra, 5));

        protected override void OnArrange(ArrangeContext context) => Extra = Math.Min(limit - 5, context.Bounds.Width);
    }

    private sealed partial class WritesInRender : Visual
    {
        [Bindable]
        private partial int Count { get; set; }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(5, 5));

        protected override void OnRender(DrawContext context) => Count++;
    }

    private sealed class Listener : TraceListener
    {
        public List<string> Messages { get; } = [];

        public override void Write(string? message)
        {
        }

        public override void WriteLine(string? message) => Messages.Add(message!);
    }
}
