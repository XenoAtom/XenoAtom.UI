// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Visuals that come and go while the app runs.</summary>
[TestClass]
public sealed partial class StructureTests
{
    [TestMethod]
    public void If_ShowsOneOfTwoVisuals()
    {
        var (count, made) = (new State<int>(0), 0);
        var below = new Probe(5, 5);
        using var app = Show(new VStack(new If(() => count.Value > 1, () => { made++; return new Probe(30, 20); }, static () => new Probe(10, 10)), below));
        Assert.AreEqual((10, 0), (below.Position.Y, made));
        count.Value = 5;
        app.Turn();
        Assert.AreEqual((20, 1), (below.Position.Y, made));
        count.Value = 6;
        app.Turn();
        Assert.AreEqual(1, made, "The condition is the same.");
        count.Value = 0;
        app.Turn();
        Assert.AreEqual(10, below.Position.Y);
        count.Value = 7;
        app.Turn();
        Assert.AreEqual(2, made);
    }

    [TestMethod]
    public void EmptyIf_TakesNoRoomAndNoSpacing()
    {
        var isOpen = new State<bool>(false);
        var below = new Probe(5, 5);
        var detail = new If(isOpen, static () => new Probe(30, 20)) { Margin = new InsetsF64(1) };
        using var app = Show(new VStack(detail, below) { Spacing = 7 });
        Assert.IsTrue(detail.IsCollapsed);
        Assert.AreEqual(0, below.Position.Y);
        isOpen.Value = true;
        app.Turn();
        Assert.AreEqual(29, below.Position.Y);
        isOpen.Value = false;
        app.Turn();
        Assert.AreEqual(0, below.Position.Y);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void If_CanKeepItsVisual(bool keeps)
    {
        var isOpen = new State<bool>(true);
        var probes = new List<Probe>();
        using var app = Show(new If(isOpen, () => { probes.Add(new Probe(30, 20)); return probes[^1]; }).KeepsContent(keeps));
        isOpen.Value = false;
        app.Turn();
        Assert.IsNull(probes[0].Window);
        probes[0].Wanted = new SizeF64(40, 40);
        isOpen.Value = true;
        app.Turn();
        Assert.HasCount(keeps ? 1 : 2, probes);
        Assert.AreEqual(keeps ? new SizeF64(40, 40) : new SizeF64(30, 20), probes[^1].Size);
    }

    [TestMethod]
    public void WhatAFunctionReads_DoesNotMakeTheVisualAgain()
    {
        var (value, made) = (new State<int>(1), 0);
        using var app = Show(new VStack(
            new If(true, () => { made++; return $"{value.Value}"; }),
            new ForEach<int, int>(static () => [1, 2], static item => item, _ => { made++; return $"{value.Value}"; }),
            new Built(() => { made++; return $"{value.Value}"; })));
        Assert.AreEqual(4, made);
        value.Value = 2;
        app.Turn();
        Assert.AreEqual(4, made);
    }

    [TestMethod]
    public void ForEach_KeepsTheVisualOfEachKey()
    {
        var items = new BindableList<(string Key, int Height)>([("a", 10), ("b", 20), ("c", 30)]);
        var made = new List<string>();
        var list = new ForEach<(string Key, int Height), string>(items, static item => item.Key, item =>
        {
            made.Add(item.Value.Key);
            return new Button("x") { Name = item.Value.Key }.MinHeight(() => item.Value.Height + 50);
        });
        using var app = Show(list);
        var (a, b, c) = (Find("a"), Find("b"), Find("c"));
        Assert.IsTrue(b.Focus());
        items.Move(2, 0);
        items.Insert(1, ("d", 5));
        app.Turn();
        Assert.AreEqual("a b c d", string.Join(' ', made));
        Assert.AreSame(c, Find("c"));
        Assert.IsTrue(b.IsFocused, "It has only moved.");
        CollectionAssert.AreEqual(new double[] { 0, 80, 135, 195 }, new[] { c, Find("d"), a, b }.Select(static visual => visual.GetPositionInWindow().Y).ToArray());

        items[2] = ("a", 40);
        app.Turn();
        Assert.HasCount(4, made);
        Assert.AreEqual(90, a.Size.Height, "The same visual has the new item.");

        items.RemoveAt(3);
        app.Turn();
        Assert.IsNull(b.Window);
        Assert.AreSame(a, app.Window.FocusedVisual, "The keyboard goes to the neighbor.");
        items.Clear();
        app.Turn();
        Assert.IsNull(app.Window.FocusedVisual);
        Assert.IsTrue(list.IsCollapsed);

        Visual Find(string name) => app.Inspector.GetVisual(app.Find(Role.Button, name).Target)!;
    }

    [TestMethod]
    public void TwoEqualKeys_AreAnErrorBeforeAnythingChanges()
    {
        var items = new State<string[]>(["a", "b"]);
        var panel = new HStack();
        using var app = Show(new ForEach<string, string>(() => items.Value, static item => item, static item => item.Value, panel));
        var before = panel.Children.ToArray();
        items.Value = ["c", "a", "x", "x"];
        var exception = Assert.ThrowsExactly<InvalidOperationException>(app.Turn);
        Assert.Contains("\"x\"", exception.Message);
        CollectionAssert.AreEqual(before, panel.Children.ToArray());
    }

    [TestMethod]
    public void VisualThatCannotBeMade_LeavesTheOldOnes()
    {
        var failures = new List<Exception>();
        var items = new State<string[]>(["a", "b"]);
        var panel = new VStack();
        using var app = Show(new ForEach<string, string>(() => items.Value, static item => item, static item => item.Value == "bad" ? throw new NotSupportedException() : item.Value, panel));
        app.Application.Failed += failures.Add;
        items.Value = ["bad", "a"];
        app.Turn();
        Assert.HasCount(1, failures);
        Assert.AreEqual(2, panel.Children.Length);
        items.Value = ["c", "a"];
        app.Turn();
        Assert.AreEqual("Window \"Test\"\n  Text \"c\"\n  Text \"a\"", app.Inspector.Capture(default).ToString());
    }

    [TestMethod]
    public void ComputedVisual_FollowsWhatItReads()
    {
        var log = new State<object?>(null);
        using var app = Show(new ComputedVisual(() => log.Value switch
        {
            null => null,
            Exception exception => new TextBlock(exception.Message),
            string text => new Button(text),
            _ => "?",
        }));
        Assert.AreEqual("Window \"Test\"", app.Inspector.Capture(default).ToString());
        log.Value = "Go";
        app.Turn();
        Assert.AreEqual("Go", app.Find(Role.Button).Name);
        log.Value = new NotSupportedException("No");
        app.Turn();
        Assert.AreEqual("No", app.Find(Role.Text).Name);
    }

    [TestMethod]
    public void Component_BuildsOnceWithItsProperties()
    {
        var name = new State<string?>("a");
        var component = new Greeting();
        component.Bind.Who.BindTo(name);
        var other = new Greeting { Who = "b", Margin = new InsetsF64(3) };
        var stack = new VStack(component, other);
        using var app = Show(stack);
        Assert.AreEqual("Window \"Test\"\n  Text \"Hello a\"\n  Text \"Hello b\"", app.Inspector.Capture(default).ToString());
        name.Value = "c";
        stack.Remove(component);
        app.Turn();
        stack.Add(component);
        app.Turn();
        Assert.AreEqual((1, 1), (component.Built, other.Built));
        Assert.AreEqual("Window \"Test\"\n  Text \"Hello b\"\n  Text \"Hello c\"", app.Inspector.Capture(default).ToString());
    }

    /// <summary>A structure around a visual changes nothing in the layout.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void Structure_IsAsIfItsContentStoodThere(int seed)
    {
        var random = new Random(seed);
        for (var i = 0; i < 150; i++)
        {
            var state = random.Next();
            var (direct, wrapped) = (Draw(state, isWrapped: false), Draw(state, isWrapped: true));
            Assert.AreEqual(direct.Places, wrapped.Places, $"{i}");
            Assert.IsTrue(direct.Picture.SequenceEqual(wrapped.Picture), $"{i}");
        }

        static (string Places, byte[] Picture) Draw(int state, bool isWrapped)
        {
            var random = new Random(state);
            var probes = new List<Visual>();
            var content = Create(3);
            using var app = Show(content);
            return (string.Join('\n', probes.Select(static probe => $"{probe.GetPositionInWindow()} {probe.Size}")), app.Capture().Pixels.ToArray());

            Visual Create(int depth)
            {
                Visual visual;
                if (depth == 0 || random.Next(4) == 0)
                {
                    Visual probe = random.Next(2) == 0 ? new Probe(random.Next(5, 90), random.Next(5, 40)) : new TextBlock(new string('m', random.Next(9)) + " i") { Kind = (TextKind)random.Next(4) };
                    probes.Add(probe);
                    visual = probe;
                }
                else
                {
                    var children = Enumerable.Range(0, random.Next(4)).Select(_ => Create(depth - 1)).ToArray();
                    visual = random.Next(3) switch
                    {
                        0 => new VStack(children) { Spacing = random.Next(4) },
                        1 => new HStack(children) { Spacing = random.Next(4) },
                        _ => new ZStack(children),
                    };
                }

                visual.Margin = new InsetsF64(random.Next(4), random.Next(3));
                visual.Grow = random.Next(3) == 0 ? random.Next(3) : double.NaN;
                visual.Shrink = random.Next(3) == 0 ? random.Next(3) : double.NaN;
                visual.Width = random.Next(5) == 0 ? random.Next(100) : double.NaN;
                visual.MinWidth = random.Next(5) == 0 ? random.Next(60) : 0;
                visual.MaxWidth = random.Next(5) == 0 ? random.Next(60) : double.PositiveInfinity;
                visual.MaxHeight = random.Next(5) == 0 ? random.Next(60) : double.PositiveInfinity;
                visual.HorizontalAlignment = (HorizontalAlignment)random.Next(5);
                visual.VerticalAlignment = (VerticalAlignment)random.Next(5);
                visual.IsVisible = random.Next(8) != 0;
                return (random.Next(3), isWrapped) switch
                {
                    (_, false) => visual,
                    (0, _) => new Built(() => visual),
                    (1, _) => new If(true, () => new ComputedVisual(() => visual)),
                    _ => new ComputedVisual(() => visual),
                };
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatHasLeft_CanBeCollected(bool isKept)
    {
        var (isOpen, text) = (new State<bool>(true), new State<string>("a"));
        using var app = Show(new If(isOpen, () => new VStack(new TextBlock(() => text.Value), new If(() => text.Value.Length > 0, static () => "b"))).KeepsContent(isKept));
        var content = GetContent(app);
        isOpen.Value = false;
        app.Turn();
        text.Value = "c";
        app.Turn();
        for (var i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.AreEqual(isKept, content.TryGetTarget(out _));

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference<Visual> GetContent(TestApplication app) => new(app.Window.Content!.UntrackedChildren[0]);
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void MovingRows_AllocatesNothing()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 50));
        using var app = Show(new ForEach<int, int>(items, static item => item, static item => new Probe(5, 5)));
        Assert.AreEqual(0, app.Allocations(() =>
        {
            items.Move(0, 49);
            app.Turn();
        }));
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 300, Content = content });

    private sealed partial class Greeting : Component
    {
        [Bindable]
        public partial string? Who { get; set; }

        public int Built { get; private set; }

        protected override Visual Build()
        {
            Built++;
            return new TextBlock(() => $"Hello {Who}");
        }
    }

    private sealed class Built(Func<Visual> build) : Component
    {
        protected override Visual Build() => build();
    }
}
