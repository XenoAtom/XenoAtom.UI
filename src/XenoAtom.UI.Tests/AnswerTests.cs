// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>The window thread waits a moment for the answer of the app to the newest input. The app has a thread of its own here, and stops in its handlers until the test lets it go on.</summary>
[TestClass]
public sealed class AnswerTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(20);

    [TestMethod]
    public void AScene_OfTheInputBefore_IsNoAnswerToTheNewestOne()
    {
        using var app = new Shown();
        app.Type();
        app.Entered.Wait(s_timeout);
        app.Type();
        app.Screen.Sink.Exposed();
        var (waits, shown) = (0, -1L);
        app.Waiting = isReady =>
        {
            // The app publishes the scene of the first key, and then stops in the handler of the second one.
            waits++;
            app.CanGoOn.Release();
            Assert.IsTrue(app.Entered.Wait(s_timeout));
            Assert.AreEqual((1, true), (app.Area.Value, app.Window.View!.Scenes.HasNew));
            Assert.IsFalse(isReady(), "The scene has only the first key.");
            app.CanGoOn.Release();
            Assert.IsTrue(SpinWait.SpinUntil(isReady, s_timeout));
            shown = app.Area.Value;
        };
        app.Windows.Turn();
        Assert.AreEqual((1, 2L), (waits, shown));
        Assert.AreEqual(app.Window.SceneNumber, app.Window.View!.Scenes.Front.Number);
    }

    [TestMethod]
    public void AnInputThatChangesNothing_IsAnsweredToo()
    {
        using var app = new Shown();
        app.Area.IsDeaf = true;
        app.Type();
        app.Screen.Sink.Exposed();
        app.Waiting = isReady =>
        {
            Assert.IsFalse(isReady());
            Assert.IsTrue(app.Entered.Wait(s_timeout));
            app.CanGoOn.Release();
            Assert.IsTrue(SpinWait.SpinUntil(isReady, s_timeout));
            Assert.IsFalse(app.Window.View!.Scenes.HasNew);
        };
        app.Windows.Turn();
        Assert.IsNull(app.Waiting, "It has waited.");
    }

    [TestMethod]
    public void AnInputThatWasHandledBefore_DoesNotWaitForOtherWork()
    {
        using var app = new Shown();
        app.Area.IsDeaf = true;
        app.Type();
        Assert.IsTrue(app.Entered.Wait(s_timeout));
        app.CanGoOn.Release();
        app.UntilAtRest();
        using var isWorking = new ManualResetEventSlim();
        using var canEnd = new ManualResetEventSlim();
        app.Post(() =>
        {
            isWorking.Set();
            canEnd.Wait(s_timeout);
        });
        Assert.IsTrue(isWorking.Wait(s_timeout));
        app.Screen.Sink.Exposed();
        app.Waiting = isReady => Assert.IsTrue(isReady());
        app.Windows.Turn();
        canEnd.Set();
    }

    [TestMethod]
    public void AnAppThatIsTooSlow_IsNotAskedAgainForAWhile()
    {
        using var app = new Shown();
        app.Type();
        app.Entered.Wait(s_timeout);
        var waits = 0;
        for (var i = 0; i < 16; i++)
        {
            app.Type();
            app.Screen.Sink.Exposed();
            app.Waiting = _ => waits++;
            app.Windows.Turn();
        }

        Assert.AreEqual(1, waits);
        app.CanGoOn.Release(100);
    }

    /// <summary>The system waits for a frame with each new size while the user pulls an edge.</summary>
    [TestMethod]
    public void AnAppThatIsTooSlow_DoesNotHoldUpTheEdge()
    {
        using var app = new Shown();
        app.Type();
        app.Entered.Wait(s_timeout);
        var waits = 0;
        var frames = app.Screen.Frames.Count;
        for (var i = 1; i <= 16; i++)
        {
            Draw(100 + i);
        }

        Assert.AreEqual(1, waits, "The app is still busy with the first size.");
        Assert.HasCount(frames + 16, app.Screen.Frames);
        app.CanGoOn.Release(100);
        app.UntilAtRest();
        Draw(200);
        Assert.AreEqual(2, waits, "It has its answer, and can be asked again.");

        void Draw(int width)
        {
            app.Waiting = Count;
            app.Screen.Resize(width, 100);
            app.Screen.Sink.DrawNow();
        }

        void Count(Func<bool> isReady)
        {
            waits++;
            app.Waiting = Count;
        }
    }

    /// <summary>The system does not wait for a frame here, as with X11 and Wayland. The old scene would take the place of the right one, which came a refresh later.</summary>
    [TestMethod]
    public void ANewSize_IsDrawnWithItsOwnScene()
    {
        using var app = new Shown();
        using var canDraw = new ManualResetEventSlim();
        var frames = app.Screen.Frames.Count;

        // Otherwise a fast app has the scene before the window thread has to wait for it.
        app.Post(() => canDraw.Wait(s_timeout));
        app.Screen.Resize(150, 100);
        app.Waiting = isReady =>
        {
            Assert.IsFalse(isReady());
            canDraw.Set();
            Assert.IsTrue(SpinWait.SpinUntil(isReady, s_timeout));
        };
        app.Windows.Turn();
        Assert.IsNull(app.Waiting, "It has waited.");
        Assert.HasCount(frames + 1, app.Screen.Frames);
        Assert.AreEqual(150, app.Window.View!.Scenes.Front.Metrics.Size.Width);
    }

    /// <summary>What moves goes on in an app that is too slow for the new sizes.</summary>
    [TestMethod]
    public void AnAppThatIsTooSlowForASize_IsNotAskedAgainBeforeItsAnswer()
    {
        using var app = new Shown();
        app.Type();
        app.Entered.Wait(s_timeout);
        app.Screen.Sink.Exposed();
        app.Waiting = static _ => { };
        app.Windows.Turn();
        var (waits, frames) = (0, app.Screen.Frames.Count);
        for (var i = 1; i <= 10; i++)
        {
            app.Waiting = _ => waits++;
            app.Screen.Resize(100 + i, 100);
            app.Windows.Turn();
        }

        Assert.AreEqual(1, waits);
        Assert.HasCount(frames + 10, app.Screen.Frames);
        app.CanGoOn.Release(100);
    }

    /// <summary>The images are too old for the new size. Nothing else draws before the user releases the edge.</summary>
    [TestMethod]
    public void ANewSizeWithOldImages_IsDrawnAgainAtOnce()
    {
        using var app = new Shown();
        app.Waiting = isReady => Assert.IsTrue(SpinWait.SpinUntil(isReady, s_timeout));
        app.Screen.Answers.Enqueue(PresentResult.Again);
        app.Screen.Resize(200, 100);
        var frames = app.Screen.Frames.Count;
        app.Screen.Sink.DrawNow();
        Assert.HasCount(frames + 2, app.Screen.Frames);
        Assert.AreEqual(200, app.Screen.Frames[^1].Metrics.Pixels.Width);
    }

    /// <summary>On Windows, a thread with a single apartment handles messages of its windows while it waits.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFrameDuringTheWait_IsNotDrawnAgain(bool closes)
    {
        using var app = new Shown();
        app.Area.IsDeaf = true;
        app.Type();
        Assert.IsTrue(app.Entered.Wait(s_timeout));
        app.CanGoOn.Release();
        app.UntilAtRest();
        app.Screen.Sink.Exposed();
        var frames = app.Screen.Frames.Count;
        app.Waiting = _ =>
        {
            app.Screen.Sink.Exposed();
            app.Screen.Sink.DrawNow();
            if (closes)
            {
                app.Screen.Sink.StateChanged(WindowState.Hidden);
            }
        };
        app.Windows.Turn();
        Assert.IsNull(app.Waiting, "It has waited.");
        Assert.HasCount(frames + 1, app.Screen.Frames);
    }

    [TestMethod]
    public void AHiddenWindowWithANewSize_DoesNotWait()
    {
        using var app = new Shown();
        app.Screen.Sink.StateChanged(WindowState.Hidden);
        app.UntilAtRest();
        var waits = 0;
        app.Waiting = _ => waits++;
        app.Screen.Resize(200, 100);
        app.Screen.Sink.DrawNow();
        Assert.AreEqual(0, waits);
    }

    private sealed class Shown : IDisposable
    {
        private readonly ScriptedPlatform _platform = new();
        private readonly UILoop _ui;
        private readonly Thread _thread;

        public Shown()
        {
            Windows = new WindowLoop(_platform, new ApplicationInfo())
            {
                Waiting = (isReady, _) =>
                {
                    var waiting = Waiting;
                    Waiting = null;
                    waiting?.Invoke(isReady);
                },
            };
            Area = new Counted(this);
            _ui = new UILoop(Windows, () => Window = new Window("Test") { Width = 100, Height = 100, Content = Area });
            Windows.Start();
            _thread = new Thread(_ui.RunThread) { IsBackground = true };
            _thread.Start();
            Until(() => _platform.Windows is [{ Frames.Count: > 0 }]);
            var isFocused = false;
            _ui.Post(() => isFocused = Area.Focus());
            Until(() => Volatile.Read(ref isFocused) && !_ui.IsBusy);
            Until(() => !Windows.HasWork());
        }

        public WindowLoop Windows { get; }

        public Counted Area { get; }

        public Window Window { get; private set; } = null!;

        public ScriptedWindow Screen => _platform.Windows[0];

        /// <summary>Gets or sets what happens in the next wait for the app.</summary>
        public Action<Func<bool>>? Waiting { get; set; }

        public SemaphoreSlim Entered { get; } = new(0);

        public SemaphoreSlim CanGoOn { get; } = new(0);

        /// <summary>Runs something on the UI thread that has nothing to do with an input.</summary>
        public void Post(Action action) => _ui.Post(action);

        /// <summary>Waits until the UI thread has done all, without a turn of the window thread.</summary>
        public void UntilAtRest() => Assert.IsTrue(SpinWait.SpinUntil(() => !_ui.IsBusy, s_timeout));

        public void Type() => Screen.Sink.Input(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.A });

        public void Dispose()
        {
            CanGoOn.Release(100);
            _platform.Sink.Stopping();
            Until(() => Windows.IsDone);
            Assert.IsTrue(_thread.Join(s_timeout));
            Windows.CloseAll();
        }

        private void Until(Func<bool> condition) => Assert.IsTrue(SpinWait.SpinUntil(() =>
        {
            Windows.Turn();
            return condition();
        }, s_timeout));
    }

    private sealed class Counted(Shown app) : Visual
    {
        private readonly State<int> _value = new(0);
        private int _count;

        /// <summary>Gets the number of keys whose handler has ended.</summary>
        public int Value => Volatile.Read(ref _count);

        public bool IsDeaf { get; set; }

        protected internal override bool IsFocusable => true;

        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(50, 50));

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(new RectF64(0, 0, 1 + _value.Value, 10), Color.Parse("#ff0000"));

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            app.Entered.Release();
            app.CanGoOn.Wait(s_timeout);
            if (!IsDeaf)
            {
                _value.Value++;
                Volatile.Write(ref _count, _value.Value);
            }
        }
    }
}
