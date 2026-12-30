// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using XenoAtom.JsonRpc;
using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What the inspector window asks: a tree that is open in parts, a stream of changes, and numbers.</summary>
[TestClass]
public class WatchTests
{
    [TestMethod]
    public void OnlyOpenNodesTellWhatIsInThem()
    {
        using var scope = new ToolScope(CreateWindow);
        var closed = Read(scope, isVisual: true, []);
        var window = closed.Single();
        Assert.IsTrue(window.IsCut);

        var open = Read(scope, isVisual: true, [window.Number]);
        Assert.HasCount(2, open);
        Assert.AreEqual(nameof(VStack), open[1].Type);
        Assert.IsTrue(open[1].IsCut);

        var all = Read(scope, isVisual: true, open: null);
        var whole = Read(scope, isVisual: true, [.. all.Select(static node => node.Number)]);
        CollectionAssert.AreEqual(all.Select(static node => node.Line).ToArray(), whole.Select(static node => node.Line).ToArray());
        Assert.IsFalse(whole.Exists(static node => node.IsCut));
    }

    [TestMethod]
    public void AClosedButtonHasItsNameAndNothingIsInIt()
    {
        using var scope = new ToolScope(CreateWindow);
        var window = Read(scope, isVisual: false, []).Single();
        var button = Read(scope, isVisual: false, [window.Number]).Single(static node => node.Role == nameof(Role.Button));
        Assert.AreEqual("Save", button.Name);
        Assert.IsFalse(button.IsCut);
    }

    [TestMethod]
    public void ANodeIsRevealed()
    {
        using var scope = new ToolScope(CreateWindow);
        var all = Read(scope, isVisual: true, open: null);
        var label = all.Single(static node => node.Name == "Save" && node.Type == nameof(TextBlock));
        var page = scope.Wait(scope.Client.GetTreeAsync(new TreeQuery(IsVisual: true, Open: [], Reveal: label.Node)));
        Assert.AreEqual(label.Node, page.Revealed);
        Assert.IsTrue(page.Nodes.Any(node => node.Node == label.Node));

        // The label is a part of the name of the button there.
        page = scope.Wait(scope.Client.GetTreeAsync(new TreeQuery(Open: [], Reveal: label.Node)));
        Assert.AreEqual(all.Single(static node => node.Id == "save").Node, page.Revealed);
    }

    [TestMethod]
    public void AStateComesAtOnceAndThenOnlyWithAChange()
    {
        var text = new State<string>("One");
        using var scope = new ToolScope(() => new Window("Test") { Content = new TextBlock(() => text.Value) });
        using var one = new Watch(scope, new WatchRequest());
        using var two = new Watch(scope, new WatchRequest());
        WaitUntil(scope, () => one.States.Count == 1 && two.States.Count == 1);

        // The questions of a reader are turns, and no change. Two readers do not wake each other.
        var turns = 0;
        scope.App.Inspector.TurnEnded += () => turns++;
        for (var i = 0; i < 3; i++)
        {
            scope.Wait(scope.Client.GetTreeAsync(new TreeQuery()));
        }

        var asked = turns;
        RunFor(scope, TimeSpan.FromMilliseconds(700));
        Assert.AreEqual(asked, turns);
        Assert.HasCount(1, one.States);

        scope.App.Run(() => text.Value = "Two");
        WaitUntil(scope, () => one.States.Count == 2 && two.States.Count == 2);
        Assert.IsGreaterThan(one.States.First().Windows[0].Scene, one.States.Last().Windows[0].Scene);
        Assert.IsGreaterThan(one.States.First().Change, one.States.Last().Change);
        turns = 0;
        RunFor(scope, TimeSpan.FromMilliseconds(700));
        Assert.AreEqual(0, turns);
    }

    [TestMethod]
    public void FramesOfAMotionAreTold()
    {
        using var scope = new ToolScope(CreateWindow);
        using var watch = new Watch(scope, new WatchRequest(HasFrames: true));
        WaitUntil(scope, () => watch.States.Count == 1);
        var before = watch.States.Last();
        scope.App.Resize(new SizeF64(500, 400));
        WaitUntil(scope, () => watch.States.Last().Frames > before.Frames);
    }

    [TestMethod]
    public void FramesAreToldOnAnotherThread()
    {
        // A pipe reads on a thread of the pool, and the UI thread can hang.
        using var scope = new ToolScope(CreateWindow);
        scope.Wait(scope.Client.GetTreeAsync(new TreeQuery()));
        scope.App.Resize(new SizeF64(500, 400));
        var page = Task.Run(() => scope.Client.GetFramesAsync(new FrameQuery("1"))).GetAwaiter().GetResult();
        Assert.IsNotEmpty(page.Frames);
    }

    [TestMethod]
    public void TheNodeUnderThePointerIsTold()
    {
        using var scope = new ToolScope(CreateWindow);
        using var watch = new Watch(scope, new WatchRequest(HasPointer: true));
        WaitUntil(scope, () => watch.States.Count == 1);
        Assert.IsNull(watch.States.Last().PointerTarget);
        var button = Read(scope, isVisual: true, open: null).Single(static node => node.Id == "save");
        scope.App.MovePointer(new PointF64(button.Bounds.X + (button.Bounds.Width / 2), button.Bounds.Y + (button.Bounds.Height / 2)));
        WaitUntil(scope, () => watch.States.Last().PointerTarget is not null);
        var target = scope.App.Inspector.GetVisual(new NodeRef(int.Parse(watch.States.Last().PointerTarget!, System.Globalization.CultureInfo.InvariantCulture), 0));
        Assert.AreSame(scope.App.Window.HoveredVisual, target);
    }

    [TestMethod]
    public void NothingInASecretIsUnderThePointer()
    {
        using var scope = new ToolScope(CreateWindow);
        using var watch = new Watch(scope, new WatchRequest(HasPointer: true));
        WaitUntil(scope, () => watch.States.Count == 1);
        var box = Read(scope, isVisual: true, open: null).Single(static node => node.Id == "password");
        scope.App.MovePointer(new PointF64(box.Bounds.X + 12, box.Bounds.Y + (box.Bounds.Height / 2)));
        WaitUntil(scope, () => watch.States.Last().PointerTarget is not null);
        Assert.AreEqual(box.Node, watch.States.Last().PointerTarget);
    }

    [TestMethod]
    public void AnAppThatHangsIsToldAsSuchAndComesBack()
    {
        Watch? watch = null;
        FramePage? frames = null;
        var hasSeen = false;
        ToolScope? scope = null;
        using var created = scope = new ToolScope(() => new Window("Test")
        {
            Content = new Button("Hang").Id("hang").Click(() =>
            {
                // This is the UI thread. The others go on, and the numbers of the frames do not need it.
                hasSeen = SpinWait.SpinUntil(() => watch!.States.Last().Activity is not null, TimeSpan.FromSeconds(20));
                var call = scope!.Client.GetFramesAsync(new FrameQuery("1"));
                hasSeen &= call.Wait(TimeSpan.FromSeconds(20));
                frames = call.Result;
            }),
        });
        using var started = watch = new Watch(scope, new WatchRequest());
        WaitUntil(scope, () => watch.States.Count == 1);
        scope.App.Find("hang").Click();
        Assert.IsTrue(hasSeen);
        Assert.IsNotEmpty(frames!.Scenes);
        var hanging = watch.States.First(static state => state.Activity is not null);
        Assert.Contains("on Button #hang", hanging.Activity!);
        Assert.IsGreaterThanOrEqualTo(1, hanging.ActivitySeconds);
        Assert.HasCount(1, hanging.Windows);
        WaitUntil(scope, () => watch.States.Last().Activity is null);
    }

    [TestMethod]
    public void TheFramesComeOnceEach()
    {
        var count = new State<int>(0);
        using var scope = new ToolScope(() => new Window("Test") { Content = new TextBlock(() => $"Count {count.Value}") });
        scope.Wait(scope.Client.GetInfoAsync());
        for (var i = 0; i < 150; i++)
        {
            scope.App.Run(() => count.Value++);
        }

        var scenes = new List<SceneInfo>();
        var frames = new List<FrameInfo>();
        var query = new FrameQuery("1");
        FramePage page;
        do
        {
            page = scope.Wait(scope.Client.GetFramesAsync(query));
            scenes.AddRange(page.Scenes);
            frames.AddRange(page.Frames);
            query = new FrameQuery("1", page.NextScenes, page.NextFrames, page.NextGpuTimes, page.NextShownTimes);
        }
        while (page.HasMore);

        Assert.IsGreaterThanOrEqualTo(150, scenes.Count);
        CollectionAssert.AreEqual(scenes.Select(static scene => scene.Scene).Distinct().ToArray(), scenes.Select(static scene => scene.Scene).ToArray());
        CollectionAssert.AreEqual(frames.Select(static frame => frame.Frame).Distinct().ToArray(), frames.Select(static frame => frame.Frame).ToArray());
        Assert.AreEqual(scope.App.Window.SceneNumber, scenes[^1].Scene);
        Assert.AreEqual(1, scenes[^1].Recorded);

        // There is nothing new, and a place that never was is a new start.
        page = scope.Wait(scope.Client.GetFramesAsync(query));
        Assert.IsEmpty(page.Scenes);
        Assert.IsFalse(page.HasLost);
        page = scope.Wait(scope.Client.GetFramesAsync(query with { Scenes = 1_000_000 }));
        Assert.IsNotEmpty(page.Scenes);
        var exception = Assert.ThrowsExactly<JsonRpcException>(() => scope.Wait(scope.Client.GetFramesAsync(new FrameQuery("77"))));
        Assert.AreEqual(InspectedAppErrors.NotFound, exception.Code);
        exception = Assert.ThrowsExactly<JsonRpcException>(() => scope.Wait(scope.Client.GetFramesAsync(new FrameQuery("1", Scenes: -1))));
        Assert.AreEqual(InspectedAppErrors.Refused, exception.Code);
    }

    [TestMethod]
    public void WhatIsLostIsSaid()
    {
        var count = new State<int>(0);
        using var scope = new ToolScope(() => new Window("Test") { Content = new TextBlock(() => $"Count {count.Value}") });
        var first = scope.Wait(scope.Client.GetFramesAsync(new FrameQuery("1")));
        for (var i = 0; i < 1100; i++)
        {
            scope.App.Run(() => count.Value++);
        }

        Assert.IsTrue(scope.Wait(scope.Client.GetFramesAsync(new FrameQuery("1", first.NextScenes, first.NextFrames))).HasLost);
    }

    [TestMethod]
    public void AChosenSceneHasWhatHasLedToIt()
    {
        var text = new State<string>("One");
        using var scope = new ToolScope(() => new Window("Test") { Content = new TextBlock(() => text.Value).Id("label") });
        scope.Wait(scope.Client.GetTreeAsync(new TreeQuery()));
        scope.App.Run(() => text.Value = "Two");
        var scene = scope.App.Window.SceneNumber;
        scope.App.Run(() => text.Value = "Three");
        var page = scope.Wait(scope.Client.GetChangesAsync(new ChangeQuery(Window: "1", Scene: scene)));
        Assert.AreEqual(nameof(ChangeKind.Scene), page.Changes[^1].Kind);
        Assert.AreEqual(scene, page.Changes[^1].Scene);
        Assert.HasCount(1, page.Changes.Where(static change => change.Kind == nameof(ChangeKind.Scene)));
        Assert.Contains(static change => change is { Kind: nameof(ChangeKind.Write), OldValue: "\"One\"", NewValue: "\"Two\"" }, page.Changes);
        Assert.DoesNotContain(static change => change.NewValue == "\"Three\"", page.Changes);
        Assert.Contains(change => change.Run == nameof(RunKind.Record) && change.Visuals > 0, page.Changes);

        // All, and then only the new ones.
        var all = scope.Wait(scope.Client.GetChangesAsync(new ChangeQuery()));
        Assert.IsGreaterThan(page.Changes.Count, all.Changes.Count);
        Assert.IsEmpty(scope.Wait(scope.Client.GetChangesAsync(new ChangeQuery(After: all.Changes[^1].Number))).Changes);
        Assert.IsEmpty(scope.Wait(scope.Client.GetChangesAsync(new ChangeQuery(Window: "1", Scene: 9999))).Changes);
    }

    [TestMethod]
    public void AChangeOfASecretHasNoValue()
    {
        var password = new PasswordBox();
        using var scope = new ToolScope(() => new Window("Test") { Content = new VStack(password, new TextBlock(() => $"It is {password.Use(static text => text.ToString())}")) });
        scope.Wait(scope.Client.GetInfoAsync());
        scope.App.Run(() => password.Set("hunter2"));
        var changes = scope.Wait(scope.Client.GetChangesAsync(new ChangeQuery())).Changes;
        Assert.Contains(static change => change.IsSecret, changes);
        Assert.DoesNotContain(static change => $"{change}".Contains("hunter2", StringComparison.Ordinal), changes);
    }

    [TestMethod]
    public void MoreChangesThanAPageComeInSeveral()
    {
        var text = new State<string>("");
        using var scope = new ToolScope(() => new Window("Test") { Content = new TextBlock(() => text.Value) });
        scope.Wait(scope.Client.GetInfoAsync());
        for (var i = 0; i < 200; i++)
        {
            scope.App.Run(() => text.Value = new string('"', 300) + i);
        }

        var changes = new List<ChangeInfo>();
        ChangePage page;
        var pages = 0;
        do
        {
            page = scope.Wait(scope.Client.GetChangesAsync(new ChangeQuery(changes.Count == 0 ? 0 : changes[^1].Number)));
            changes.AddRange(page.Changes);
            pages++;
        }
        while (page.HasMore);

        Assert.IsGreaterThan(1, pages);
        Assert.AreEqual(page.Oldest, changes[0].Number);
        Assert.AreEqual(changes.Count, changes.Select(static change => change.Number).Distinct().Count());
    }

    private static Window CreateWindow() => new("Test")
    {
        Content = new VStack(new Button("Save").Id("save"), new PasswordBox().Id("password"), new TextBlock("Ready")),
    };

    private static List<NodeInfo> Read(ToolScope scope, bool isVisual, IReadOnlyList<int>? open)
        => scope.Wait(scope.Client.ReadTreeAsync(new TreeQuery(IsVisual: isVisual, Open: open), CancellationToken.None)).Nodes;

    /// <summary>Waits for a state that comes over the connection. Nothing is posted to the app for it, so the app cannot wake this.</summary>
    private static void WaitUntil(ToolScope scope, Func<bool> condition)
    {
        var end = Environment.TickCount64 + 15_000;
        while (!condition())
        {
            Assert.IsLessThan(end, Environment.TickCount64, "It did not come.");
            scope.App.Turn();
            Thread.Sleep(1);
        }
    }

    /// <summary>Lets real time pass, in which nothing should happen.</summary>
    private static void RunFor(ToolScope scope, TimeSpan time)
    {
        var end = Environment.TickCount64 + (long)time.TotalMilliseconds;
        while (Environment.TickCount64 < end)
        {
            scope.App.Turn();
            Thread.Sleep(5);
        }
    }

    /// <summary>Collects the states of an app.</summary>
    private sealed class Watch : IDisposable
    {
        private readonly CancellationTokenSource _end = new();

        public Watch(ToolScope scope, WatchRequest request) => _ = Task.Run(async () =>
        {
            await foreach (var state in scope.Client.WatchAsync(request, _end.Token))
            {
                States.Enqueue(state);
            }
        });

        public ConcurrentQueue<AppState> States { get; } = [];

        public void Dispose() => _end.Cancel();
    }
}
