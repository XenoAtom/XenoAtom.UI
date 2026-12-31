// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Inspector.Tests.Frames;
using Recording = XenoAtom.UI.Mcp.Recordings.Recording;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>Somebody goes on to another app, window or frame while an answer is on its way. It must not come into what is shown now.</summary>
[TestClass]
public sealed class SwitchTests : IDisposable
{
    private readonly TestApplication _test = new(static () => new Window("Test"));
    private readonly Source _source = new();
    private InspectorSession _session = null!;

    [TestInitialize]
    public void Start() => _test.Run(() => _session = new InspectorSession(_source, _test.Application));

    public void Dispose()
    {
        _test.Run(_session.Dispose);
        _test.Dispose();
    }

    [TestMethod]
    public void TheAppBefore_DoesNotComeBack()
    {
        var (one, two) = (_source.Add("One"), _source.Add("Two", WithNode("two")));
        var gate = one.Hold(nameof(IInspectedApp.GetInfoAsync));
        _test.Run(() =>
        {
            _ = _session.ConnectAsync(one.Info);
            _ = _session.ConnectAsync(two.Info);
        });
        WaitUntil(session => session is { Link: LinkState.Connected, IsShowing: false, Tree.Roots.Count: 1 });
        Release(gate);
        _test.Run(() =>
        {
            Assert.AreEqual("Two", _session.App!.Name);
            Assert.AreEqual(LinkState.Connected, _session.Link);
            Assert.AreEqual("two", _session.Tree.Roots[0].Info.Id);
        });
    }

    [TestMethod]
    public void TheTreeBefore_DoesNotComeBack()
    {
        var app = _source.Add("One");
        Connect(app);
        var gate = app.Hold(nameof(IInspectedApp.GetTreeAsync));
        _test.Run(() => _session.IsVisual = false);
        app.Pass(nameof(IInspectedApp.GetTreeAsync));
        app.Use(WithNode("visual"));
        _test.Run(() => _session.IsVisual = true);
        WaitUntil(static session => session.Tree.Roots is [{ Info.Id: "visual" }]);
        Release(gate);
        _test.Run(() => Assert.AreEqual("visual", _session.Tree.Roots.Single().Info.Id));
    }

    /// <summary>The answer knows nothing of what is in the node, because nobody had opened it when it was asked for.</summary>
    [TestMethod]
    public void ANodeThatIsOpenedMeanwhile_KeepsWhatIsInIt()
    {
        var box = new Box(0, 0, 420, 300);
        var app = _source.Add("One", WithNode("root") with
        {
            Nodes = [new RecordedNode(1, 0, "Window", "Window", box, "root"), new RecordedNode(2, 1, "VStack", "", box, "inner"), new RecordedNode(3, 2, "Button", "Button", box, "leaf"), new RecordedNode(4, 1, "Button", "Button", box, "other")],
        });
        Connect(app);
        var gate = app.Hold(nameof(IInspectedApp.GetTreeAsync));
        _test.Run(() => _session.IsShown = false);
        _test.Run(() => _session.IsShown = true);
        app.Pass(nameof(IInspectedApp.GetTreeAsync));
        _test.Run(() =>
        {
            _session.Tree.Expanded.Add("2");
            _ = _session.Tree.Find("2")!.Children!.LoadAsync();
        });
        WaitUntil(static session => session.Tree.Find("3") is not null);
        var leaf = _session.Tree.Find("3");
        Release(gate);
        _test.Run(() => Assert.AreSame(leaf, _session.Tree.Find("3")));
    }

    [TestMethod]
    public void AnAppThatTakesNoConnection_ShowsNothingOfTheOneBefore()
    {
        Connect(_source.Add("One"));
        _test.Run(() => _session.Select("1"));
        WaitUntil(static session => session.Details is not null);
        _test.Run(() => _ = _session.ConnectAsync(new RunningApp("9", "Other", 9, default, "")));
        WaitUntil(static session => session.Link == LinkState.Ended);
        _test.Run(() =>
        {
            Assert.IsEmpty(_session.Tree.Roots);
            Assert.IsNull(_session.Selected);
            Assert.IsNull(_session.Details);
            Assert.IsNull(_session.State);
        });
    }

    [TestMethod]
    public void AnotherRecording_ShowsItsFrames_WhileTheOneBeforeWaitsForTheDisplay()
    {
        _test.Run(() =>
        {
            _session.Place = InspectorPlace.TimeLine;
            _ = _session.OpenAsync(CreateRecording());
        });
        WaitUntil(static session => session.Frames is { Frames.Count: > 0 });
        _test.Run(() => _ = _session.OpenAsync(CreateRecording(isLong: true)));
        WaitUntil(static session => session.Frames is { Frames.Count: 240 });
    }

    [TestMethod]
    public void TheCausesOfAnotherWindow_DoNotReplaceThoseOfThisOne()
    {
        var recording = CreateRecording();
        var app = _source.Add("One", recording with
        {
            Windows = [recording.Windows[0], recording.Windows[0] with { Window = "2" }],
            Frames = [CreateFrames("1"), CreateFrames("2")],
            Changes = [CreateScene(1, "1"), CreateScene(2, "2")],
        });
        _test.Run(() => _session.Place = InspectorPlace.TimeLine);
        Connect(app);
        WaitUntil(static session => session.Frames is { Window: "1", Frames.Count: 1 });
        var gate = app.Hold(nameof(IInspectedApp.GetChangesAsync));
        _test.Run(() => _session.SelectFrame(1));
        app.Pass(nameof(IInspectedApp.GetChangesAsync));
        _test.Run(() => _session.FramesWindow = "2");
        WaitUntil(static session => session.Frames is { Window: "2", Frames.Count: 1 });
        _test.Run(() => _session.SelectFrame(1));
        WaitUntil(static session => session.Causes is not null);
        Release(gate);
        _test.Run(() => Assert.AreEqual("2", _session.Causes!.Changes.Single().Target));

        static RecordedFrames CreateFrames(string window) => new(window, [], [Frame(1, 1, 100_000)], [], []);
        static ChangeInfo CreateScene(long number, string window) => new(number, 0, nameof(ChangeKind.Scene), "Window", window, 1, Scene: 1);
    }

    [TestMethod]
    public void TheFramesOfAClosedWindow_CanBeChosen()
    {
        var recording = CreateRecording();
        _test.Run(() =>
        {
            _session.Place = InspectorPlace.TimeLine;
            _ = _session.OpenAsync(recording with { Frames = [recording.Frames[0] with { Window = "7" }] });
        });
        WaitUntil(static session => session.FrameWindows.SequenceEqual(["1", "7"]));
        _test.Run(() => _ = _session.OpenAsync(recording with { Windows = [], Frames = [recording.Frames[0] with { Window = "7" }] }));
        WaitUntil(static session => session.Frames is { Window: "7", Frames.Count: 40 });
    }

    [TestMethod]
    public void ADraft_IsOfOneApp()
    {
        var (one, two) = (_source.Add("One"), _source.Add("Two", WithNode("two")));
        Connect(one);
        var gate = one.Hold(nameof(IInspectedApp.GetTreeAsync));
        var draft = CreateDraft();
        Connect(two);
        Release(gate);
        _test.WaitUntil(() => draft.IsCompleted);
        Assert.IsNull(draft.Result);
    }

    [TestMethod]
    public void WhatWasShownOfAnApp_IsSavedAfterAnotherOneWasChosen()
    {
        var (one, two) = (_source.Add("One"), _source.Add("Two"));
        Connect(one);
        var draft = CreateDraft();
        _test.WaitUntil(() => draft.IsCompleted);
        Connect(two);

        // The other app has the same numbers, and cannot say that a value of the first one is still no secret.
        var path = Path.GetTempFileName();
        try
        {
            Task<string?> saved = null!;
            _test.Run(() => saved = _session.SaveAsync(draft.Result!, RecordingTexts.Names | RecordingTexts.Values, new FileGrant(path)));
            _test.WaitUntil(() => saved.IsCompleted);
            Assert.IsNull(saved.Result);
            using var stream = File.OpenRead(path);
            var recording = RecordingFile.Read(stream);
            Assert.AreEqual("One", recording.App);
            Assert.IsTrue(recording.Changes.All(static change => change.NewValue is null));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [Timeout(20_000)]
    public void AnAppThatWritesFasterThanItIsRead_CanBeSaved()
    {
        var app = _source.Add("One");
        Connect(app);
        app.Answer = static (method, args) => method == nameof(IInspectedApp.GetChangesAsync) && args[0] is ChangeQuery { After: var after }
            ? Task.FromResult(new ChangePage([.. Enumerable.Range(1, 50).Select(i => Input(after + i))], after, HasMore: true))
            : null;
        var draft = CreateDraft();
        _test.WaitUntil(() => draft.IsCompleted);
        Assert.IsNotEmpty(draft.Result!.Recording.Changes);
    }

    [TestMethod]
    public void MoreChangesThanAFileTakes_LoseTheOldest()
    {
        var newest = 100_000L;
        var app = _source.Add("One", CreateRecording() with { Changes = [Input(newest)] });
        app.Answer = (method, args) => method == nameof(IInspectedApp.GetChangesAsync) && args[0] is ChangeQuery { After: var after }
            ? Task.FromResult(CreatePage(Math.Max(after, newest - 100_000)))
            : null;
        Connect(app);
        _test.Run(() => _session.IsRecording = true);
        WaitUntil(static session => session.KeptChanges >= 80_000);
        _test.Run(() => _session.IsRecording = false);
        newest += 101_000;
        var draft = CreateDraft();
        _test.WaitUntil(() => draft.IsCompleted);
        var changes = draft.Result!.Recording.Changes;
        Assert.HasCount(RecordingFile.MaxEntries, changes);
        Assert.IsTrue(changes[^1].Number > 100_000);
        RecordingFile.Write(draft.Result.Recording);

        ChangePage CreatePage(long after)
        {
            var count = (int)Math.Min(10_000, newest - after);
            return new ChangePage([.. Enumerable.Range(1, count).Select(i => Input(after + i))], 1, HasMore: after + count < newest);
        }
    }

    [TestMethod]
    public void WhatSomebodyHasChosenToSave_IsSavedAfterTheTabHasClosed()
    {
        Connect(_source.Add("One"));
        var draft = CreateDraft();
        _test.WaitUntil(() => draft.IsCompleted);
        var path = Path.GetTempFileName();
        try
        {
            Task<string?> saved = null!;
            _test.Run(() =>
            {
                saved = _session.SaveAsync(draft.Result!, RecordingTexts.Names, new FileGrant(path));
                _session.Dispose();
            });
            _test.WaitUntil(() => saved.IsCompleted);
            Assert.IsNull(saved.Result);
            using var stream = File.OpenRead(path);
            Assert.AreEqual("One", RecordingFile.Read(stream).App);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void ATabThatHasClosedMeanwhile_HasNoDraft()
    {
        var app = _source.Add("One");
        Connect(app);
        var gate = app.Hold(nameof(IInspectedApp.GetTreeAsync));
        var draft = CreateDraft();
        _test.Run(_session.Dispose);
        Release(gate);
        _test.WaitUntil(() => draft.IsCompleted);
        Assert.IsNull(draft.Result);
    }

    [TestMethod]
    public void AHiddenTab_AsksNothingMoreAfterTheAnswerOnItsWay()
    {
        var app = _source.Add("One");
        Connect(app);
        _test.Run(() => _session.Select("1"));
        WaitUntil(static session => session.Details is not null);
        var gate = app.Hold(nameof(IInspectedApp.GetTreeAsync));
        _test.Run(() => _session.IsShown = false);
        var calls = Count(app);
        _test.Run(() => _session.IsShown = true);
        _test.WaitUntil(() => calls.Contains(nameof(IInspectedApp.GetTreeAsync)));
        _test.Run(() => _session.IsShown = false);
        app.Pass(nameof(IInspectedApp.GetTreeAsync));
        calls.Clear();
        Release(gate);
        Assert.IsEmpty(calls);
    }

    [TestMethod]
    public void ATabThatConnectsWhileItIsHidden_ReadsTheTreeWhenItIsShown()
    {
        var app = _source.Add("One");
        var calls = Count(app);
        _test.Run(() =>
        {
            _session.IsShown = false;
            _ = _session.ConnectAsync(app.Info);
        });
        WaitUntil(static session => session is { Link: LinkState.Connected, State: not null });
        Release(new TaskCompletionSource());
        Assert.DoesNotContain(nameof(IInspectedApp.GetTreeAsync), calls);
        _test.Run(() => _session.IsShown = true);
        WaitUntil(static session => session.Tree.Roots.Count == 1);
    }

    [TestMethod]
    public void TheFramesThatAnAppTellsAtItsEnd_AreShown()
    {
        var recording = CreateRecording();
        var app = _source.Add("One", recording with { Windows = [], Frames = [] });
        app.Answer = (method, _) => method == nameof(IInspectedApp.WatchAsync) ? Tell() : null;
        _test.Run(() =>
        {
            _session.Place = InspectorPlace.TimeLine;
            _ = _session.ConnectAsync(app.Info);
        });
        WaitUntil(static session => session.Frames is { Window: "1", Frames.Count: 1 });

        static async IAsyncEnumerable<AppState> Tell()
        {
            yield return new AppState([], 0, 0, Last: new LastPage("1", Page(frames: [Frame(1, 1, 100_000)])));
            yield return new AppState([], 0, 0, Last: new LastPage(IsEnd: true));
            await Task.CompletedTask;
        }
    }

    /// <summary>Counts the calls from now on that ask for something, and not those that only listen.</summary>
    private static List<string> Count(FakeApp app)
    {
        var calls = new List<string>();
        app.Answer = (method, _) =>
        {
            if (method != nameof(IInspectedApp.WatchAsync))
            {
                calls.Add(method);
            }

            return null;
        };
        return calls;
    }

    private static ChangeInfo Input(long number) => new(number, 0, nameof(ChangeKind.Input), "Button", "14", 1, Name: "PointerMoved");

    private static Recording WithNode(string id) => CreateRecording() with { Nodes = [new RecordedNode(1, 0, "Window", "Window", new Box(0, 0, 420, 300), id)] };

    private void Connect(FakeApp app)
    {
        _test.Run(() => _ = _session.ConnectAsync(app.Info));
        WaitUntil(session => session is { Link: LinkState.Connected, IsShowing: false, Tree.Roots.Count: 1, State: not null } && session.App!.Name == app.Info.Name);
    }

    private Task<RecordingDraft?> CreateDraft()
    {
        Task<RecordingDraft?> draft = null!;
        _test.Run(() => draft = _session.CreateDraftAsync());
        return draft;
    }

    /// <summary>Lets an answer go that nobody waits for any more, and all that follows from it.</summary>
    private void Release(TaskCompletionSource gate)
    {
        gate.SetResult();
        for (var i = 0; i < 20; i++)
        {
            Thread.Sleep(2);
            _test.Turn();
        }
    }

    private void WaitUntil(Func<InspectorSession, bool> condition, [CallerArgumentExpression(nameof(condition))] string? text = null)
    {
        var end = Environment.TickCount64 + 10_000;
        var isMet = false;
        while (!isMet)
        {
            _test.Turn();
            _test.Run(() => isMet = condition(_session));
            Assert.IsLessThan(end, Environment.TickCount64, $"It did not come: {text}");
            Thread.Sleep(1);
        }
    }

    private sealed class Source : IAppSource
    {
        private readonly List<(FakeApp Fake, IInspectedApp App)> _apps = [];

        public event Action? Changed
        {
            add { }
            remove { }
        }

        public FakeApp Add(string name, Recording? recording = null)
        {
            _apps.Add(FakeApp.Create(name, recording));
            return _apps[^1].Fake;
        }

        public IReadOnlyList<RunningApp> Find() => [.. _apps.Select(static app => app.Fake.Info)];

        public Task<AppLink> ConnectAsync(RunningApp info, CancellationToken cancellationToken)
            => _apps.Find(app => app.Fake.Info == info) is { App: { } found }
                ? Task.FromResult(new AppLink(found, CancellationToken.None, new RecordedApp(CreateRecording())))
                : Task.FromException<AppLink>(new IOException("It takes no connection."));

        public void Dispose()
        {
        }
    }
}
