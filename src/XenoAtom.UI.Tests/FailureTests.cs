// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Code of the app that throws while a part of the window is built, measured, arranged or drawn.</summary>
[TestClass]
public sealed partial class FailureTests
{
    [TestMethod]
    [DataRow(Step.Build)]
    [DataRow(Step.Measure)]
    [DataRow(Step.Arrange)]
    [DataRow(Step.Render)]
    public void FailedPart_ShowsItAndCanBeBuiltAgain(Step step)
    {
        var fails = new State<Step>(step);
        var below = new Probe(10, 10);
        var part = new Part(fails);
        using var app = Show(new VStack(part, below));
        var failures = new List<Exception>();
        app.Application.Failed += failures.Add;
        app.Turn();
        Assert.AreEqual(1, app.FrameCount, "Nobody sees a frame without the message.");
        Assert.AreEqual("Mine", app.Find(Role.Text, "Mine").Name);
        Assert.IsTrue(below.Position.Y > 50, "The rest of the window works.");
        Assert.AreEqual(1, part.Built);

        app.Find(Role.Button, "Try again").Click();
        Assert.AreEqual(2, part.Built);
        Assert.AreEqual("Mine", app.Find(Role.Text, "Mine").Name);

        fails.Value = Step.None;
        app.Turn();
        Assert.AreEqual(2, part.Built, "Only the button builds it again.");
        app.Find(Role.Button, "Try again").Click();
        Assert.AreEqual(3, part.Built);
        Assert.AreEqual(20, below.Position.Y);
        Assert.HasCount(1, failures, "The first one was before somebody listened.");
    }

    [TestMethod]
    public void FailureLater_ReplacesTheContent()
    {
        var fails = new State<Step>(Step.None);
        using var app = Show(new HStack(new Part(fails), "beside"));
        foreach (var step in (Step[])[Step.Measure, Step.Arrange, Step.Render])
        {
            fails.Value = step;
            app.Turn();
            Assert.IsNotNull(app.Find(Role.Text, "Mine"));
            Assert.IsNotNull(app.Find(Role.Text, "beside"));
            fails.Value = Step.None;
            app.Find(Role.Button, "Try again").Click();
        }
    }

    [TestMethod]
    public void OnError_GivesSomethingElse()
    {
        using var app = Show(new Part(new State<Step>(Step.Build)) { Error = static exception => $"Oh: {exception.Message}" });
        Assert.IsNotNull(app.Find(Role.Text, "Oh: Mine"));
    }

    [TestMethod]
    public void ErrorThatFailsToo_IsShownByThePartAround()
    {
        var inner = new Part(new State<Step>(Step.Build)) { Error = static _ => new TextBlock(static () => throw new NotSupportedException("Again")) };
        using (var app = Show(new Around(inner)))
        {
            Assert.IsNotNull(app.Find(Role.Text, "Again"));
        }

        var alone = new Part(new State<Step>(Step.Build)) { Error = static _ => throw new NotSupportedException("Again") };
        Assert.ThrowsExactly<NotSupportedException>(() => Show(alone).Dispose());
    }

    [TestMethod]
    public void InATest_TheExceptionComesOut()
    {
        var fails = new State<Step>(Step.None);
        using var app = new TestApplication(() => new Window("Test") { Content = new Part(fails) });
        fails.Value = Step.Measure;
        Assert.ThrowsExactly<NotSupportedException>(app.Turn);
    }

    /// <summary>The clip of a visual that fails must not stay open.</summary>
    [TestMethod]
    public void FailureInAClip_DoesNotCutOffTheRest()
    {
        var fails = new State<Step>(Step.None);
        var after = new Probe(20, 20);
        var group = new ZStack([.. Enumerable.Range(0, 30).Select(static _ => new Probe(5, 5)), new Failing(fails)]) { ClipToBounds = true };
        using var app = Show(new VStack(group, after));
        Assert.IsTrue(group.StartsGroup, "What comes after it is recorded somewhere else.");
        app.Application.Failed += static _ => { };
        fails.Value = Step.Render;
        after.Fill = ThemeColor.Signal;
        app.Turn();
        app.Turn();
        var picture = app.Capture();
        var pixel = picture.Pixels.Length / (300 * 300);
        Assert.IsFalse(picture.GetRow(30).Slice(10 * pixel, pixel).SequenceEqual(picture.GetRow(299).Slice(10 * pixel, pixel)));
    }

    private static TestApplication Show(Visual content)
        => new(() => new Window("Test") { Width = 300, Height = 300, Content = content }, new TestOptions { ShowsFailedParts = true });

    public enum Step
    {
        None,
        Build,
        Measure,
        Arrange,
        Render,
    }

    private sealed class Part(State<Step> fails) : Component
    {
        public int Built { get; private set; }

        public Func<Exception, Visual>? Error { get; init; }

        protected override Visual Build()
        {
            Built++;
            return fails.Value == Step.Build ? throw new NotSupportedException("Mine") : new ZStack(new Failing(fails));
        }

        protected override Visual OnError(Exception exception) => Error is { } error ? error(exception) : base.OnError(exception);
    }

    private sealed class Around(Visual content) : Component
    {
        protected override Visual Build() => new Plate(content);
    }

    private sealed class Failing(State<Step> fails) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            Fail(Step.Measure);
            return new SizeHints(new SizeF64(20, 20));
        }

        protected override void OnArrange(ArrangeContext context) => Fail(Step.Arrange);

        protected override void OnRender(DrawContext context) => Fail(Step.Render);

        private void Fail(Step step)
        {
            if (fails.Value == step)
            {
                throw new NotSupportedException("Mine");
            }
        }
    }
}
