// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// Changes a tree at random whose visuals change it too while they come into the window and leave it, fail there, or take the keyboard. After each step the
/// tree has to be whole, and has to look as in a new application.
/// </summary>
[TestClass]
public sealed class RandomCallbackTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    public void VisualsThatMeddle_LeaveAWholeTree(int seed)
    {
        for (var life = 0; life < 40; life++)
        {
            Play((seed * 1000) + life);
        }
    }

    private static void Play(int seed)
    {
        var random = new Random(seed);
        var root = new VStack();
        var log = new StringBuilder();
        var budget = 0;
        var visuals = new List<Meddler>();
        for (var i = 0; i < 14; i++)
        {
            visuals.Add(new Meddler(i, Meddle));
        }

        var states = new List<(string Tree, Shape Shape, byte[] Picture)>();
        using (var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = root }))
        {
            for (var step = 0; step < 60; step++)
            {
                budget = random.Next(5);
                log.Append("\nstep: ");
                Change();
                budget = 0;
                app.Turn();
                Verify(app.Window, app.Window);
                foreach (var visual in visuals)
                {
                    Assert.AreEqual(IsBelow(visual, app.Window), visual.Window is not null, $"{visual} in {seed}{log}");
                    Assert.IsTrue(visual.Window is not null || !visual.IsFocused, $"{visual} has the keyboard in {seed}{log}");
                    Assert.AreEqual(visual.Window is not null ? 1 : 0, visual.Attached, $"{visual} has come {visual.Attached} times in {seed}{log}");
                }

                Assert.IsTrue(app.Window.FocusedVisual is null || app.Window.FocusedVisual.IsFocused, $"{seed}{log}");
                app.Window.SetFocus(null);
                app.Turn();
                states.Add((Write(root), new Shape(root), app.Capture().Pixels.ToArray()));
            }
        }

        foreach (var (tree, shape, picture) in states)
        {
            var fresh = shape.Create();
            using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = fresh });
            Assert.AreEqual(Write(fresh), tree, $"{seed}{log}");
            Assert.IsTrue(app.Capture().Pixels.SequenceEqual(picture), $"The pictures differ in {seed}{log}");
        }

        void Meddle(Meddler visual)
        {
            if (budget-- > 0)
            {
                log.Append($" [{visual}: ");
                try
                {
                    if (random.Next(4) == 0)
                    {
                        log.Append("throws");
                        throw new NotSupportedException("Mine");
                    }

                    Change();
                }
                finally
                {
                    log.Append(']');
                }
            }
        }

        void Change()
        {
            var visual = visuals[random.Next(visuals.Count)];
            var panel = random.Next(4) == 0 ? (Panel)root : visuals[random.Next(visuals.Count)];
            try
            {
                switch (random.Next(6))
                {
                    case 0 or 1:
                        log.Append($"add {visual} to {panel}, ");
                        panel.Insert(random.Next(panel.Children.Length + 1), visual);
                        break;
                    case 2 or 3:
                        var from = visual.Parent as Panel;
                        log.Append($"remove {visual} from {from}, ");
                        from?.Remove(visual);
                        break;
                    case 4:
                        // Those that are somewhere else already are refused, and then nothing changes.
                        Visual[] children = [.. visuals.Where(_ => random.Next(4) == 0).Where(child => child.Parent is null || ReferenceEquals(child.Parent, panel)).OrderBy(_ => random.Next())];
                        log.Append($"set {string.Join(' ', children)} in {panel}, ");
                        panel.SetChildren(children);
                        break;
                    default:
                        log.Append($"focus {visual}, ");
                        visual.Focus();
                        break;
                }
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or NotSupportedException)
            {
                log.Append($"({exception.GetType().Name}) ");
            }
        }

        void Verify(Visual visual, Window window)
        {
            Assert.AreSame(window, visual.Window, $"{visual} in {seed}{log}");
            Assert.IsFalse(visual.IsLeaving, $"{visual} in {seed}{log}");
            var seen = new HashSet<Visual>(ReferenceEqualityComparer.Instance);
            foreach (var child in visual.UntrackedChildren)
            {
                Assert.IsTrue(seen.Add(child), $"{child} is twice in {visual} in {seed}{log}");
                Assert.AreSame(visual, child.Parent, $"{child} in {seed}{log}");
                Assert.AreEqual(visual.Depth + 1, child.Depth, $"{child} in {seed}{log}");
                Verify(child, window);
            }
        }
    }

    private static bool IsBelow(Visual visual, Window window)
    {
        Visual? around = visual;
        while (around is not null && !ReferenceEquals(around, window))
        {
            around = around.Parent;
        }

        return around is not null;
    }

    private static string Write(Visual visual)
        => $"{visual} {visual.Position} {visual.Size}\n" + string.Concat(visual.UntrackedChildren.ToArray().Select(Write));

    /// <summary>What is in a panel now.</summary>
    private sealed class Shape(Panel panel)
    {
        private readonly int _number = panel is Meddler meddler ? meddler.Index : -1;
        private readonly Shape[] _children = [.. panel.UntrackedChildren.ToArray().Select(static child => new Shape((Panel)child))];

        public Panel Create()
        {
            Panel created = _number < 0 ? new VStack() : new Meddler(_number, static _ => { });
            foreach (var child in _children)
            {
                created.Add(child.Create());
            }

            return created;
        }
    }

    private sealed class Meddler(int number, Action<Meddler> meddle) : Panel
    {
        public int Index => number;

        /// <summary>Gets how often it has come into the window, without the times that it has left.</summary>
        public int Attached { get; private set; }

        protected internal override bool IsFocusable => true;

        public override string ToString() => $"m{number}";

        protected internal override void OnFocusLost() => meddle(this);

        protected override void OnAttached()
        {
            Attached++;
            meddle(this);
        }

        protected override void OnDetached()
        {
            Attached--;
            meddle(this);
        }

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            var hints = base.OnMeasure(context);
            return new SizeHints(new SizeF64(hints.Natural.Width + 6 + number, hints.Natural.Height + 5));
        }

        protected override void OnArrange(ArrangeContext context)
        {
            foreach (var child in Children)
            {
                context.Arrange(child, context.Bounds, HorizontalAlignment.End, VerticalAlignment.Bottom);
            }
        }

        protected override void OnRender(DrawContext context)
        {
            context.Fill(context.Bounds, number % 2 == 0 ? ThemeColor.Accent : ThemeColor.Signal);
            base.OnRender(context);
        }
    }
}
