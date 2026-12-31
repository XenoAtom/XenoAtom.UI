// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary><see cref="PlatformTests"/> find a platform that breaks its contract, and accept each one that keeps it.</summary>
[TestClass]
public sealed class PlatformFlawTests
{
    private const string WakeEnds = "Wake ends a wait";
    private const string Hidden = "A hidden window gets no frame";
    private const string Content = "A window can be as large as its content";
    private const string WasShown = "A frame was shown";

    private readonly TestClock _clock = new();

    [TestMethod]
    [DynamicData(nameof(Names))]
    public void PlatformWithoutAFlaw_Passes(string name) => Run(name, new Platform(_clock));

    [TestMethod]
    public void WaitThatNeverWaits_IsFound() => Fails(WakeEnds, new Platform(_clock) { NeverWaits = true });

    [TestMethod]
    [DataRow(20)]
    [DataRow(60)]
    [DataRow(105)]
    [DataRow(400)]
    public void WakeThatDoesNothing_IsFound(int pollTime)
    {
        // The check measures real time, so on a computer that stops its threads for a while a wait can end by chance just after Wake. That does not happen each time.
        const int mostRuns = 5;
        Assert.IsTrue(Enumerable.Range(0, mostRuns).Any(_ => IsFound()));

        bool IsFound()
        {
            try
            {
                Run(WakeEnds, new Platform(_clock) { PollTime = TimeSpan.FromMilliseconds(pollTime) });
                return false;
            }
            catch (TestFailedException)
            {
                return true;
            }
        }
    }

    [TestMethod]
    public void WaitThatEndsForAnEvent_IsNone() => Assert.IsTrue(Run(WakeEnds, new Platform(_clock) { EventsInAWait = 3 }));

    [TestMethod]
    public void RequestThatOutlivesAHiddenWindow_IsFound()
    {
        // It answers at once, or only when somebody sees the window again.
        Fails(Hidden, new Platform(_clock) { KeepsRequests = true, AnswersWhileHidden = true });
        Fails(Hidden, new Platform(_clock) { KeepsRequests = true });
    }

    [TestMethod]
    public void SizeThatNobodyTells_IsFound()
    {
        Fails(Content, new Platform(_clock) { TellsNoSize = true });
        Fails("A window has a size", new Platform(_clock) { TellsNoSize = true, HasNoScreen = true });
    }

    [TestMethod]
    public void SizeThatWaitsForTheFirstFrame_IsFound() => Fails(Content, new Platform(_clock) { WantsFrameBeforeSize = true });

    [TestMethod]
    public void WindowThatAlwaysFillsTheScreen_SaysIt()
    {
        // There is nothing to check then. A window that keeps its size and does not say why has a flaw.
        const string Another = "A window gets another size or keeps its own";
        Assert.IsFalse(Run(Content, new Platform(_clock) { ScreenState = WindowState.FullScreen }));
        Assert.IsFalse(Run(Another, new Platform(_clock) { ScreenState = WindowState.Maximized }));
        Fails(Content, new Platform(_clock) { ScreenState = WindowState.None });
        Fails(Another, new Platform(_clock) { ScreenState = WindowState.None });
    }

    [TestMethod]
    public void FirstSizeThatComesLater_IsNone() => Assert.IsTrue(Run("A window has a size", new Platform(_clock) { HasNoScreen = true }));

    [TestMethod]
    public void TimeOfAnotherClock_IsFound()
    {
        _clock.MoveTo(TimeSpan.FromHours(1));
        Fails(WasShown, new Platform(_clock) { GetShownTime = static _ => TimeSpan.Zero });
        Fails(WasShown, new Platform(_clock) { GetShownTime = static now => now + TimeSpan.FromSeconds(1) });
    }

    [TestMethod]
    public void FrameThatNobodyCanSee_IsNotShown()
    {
        // Such as on a computer with a locked screen. There is nothing to check then.
        Assert.IsFalse(Run(WasShown, new Platform(_clock) { Answer = static (_, wantsShown) => wantsShown ? PresentResult.Hidden : PresentResult.Shown }));

        // Somebody unlocks it.
        var count = 0;
        Assert.IsTrue(Run(WasShown, new Platform(_clock) { Answer = (_, wantsShown) => wantsShown && ++count < 5 ? PresentResult.Hidden : PresentResult.Shown }));
    }

    [TestMethod]
    [DataRow(1, 0)]
    [DataRow(2, 1)]
    [DataRow(4, 2)]
    public void FrameThatHasToComeAgain_WaitsAfterTheSecondTime(int count, int requests)
    {
        var platform = new Platform(_clock) { Answer = (_, _) => count-- > 0 ? PresentResult.Again : PresentResult.Shown };
        Assert.IsTrue(Run("A window has a size", platform));
        Assert.AreEqual(requests, platform.Requests);
    }

    [TestMethod]
    public void WindowThatNeedsItsLoop_IsNone()
        => Assert.IsTrue(Run("A window has a size", new Platform(_clock) { Answer = static (window, _) => window.HasTold ? PresentResult.Shown : PresentResult.Again }));

    private static IEnumerable<string> Names => PlatformTests.Names;

    private bool Run(string name, Platform platform) => PlatformTests.Run(name, () => platform, _clock, time => _clock.MoveTo(_clock.Now + time));

    private void Fails(string name, Platform platform) => Assert.ThrowsExactly<TestFailedException>(() => Run(name, platform));

    /// <summary>A small window system that keeps the contract, unless a property says something else.</summary>
    private sealed class Platform(TestClock clock) : IWindowPlatform
    {
        private readonly AutoResetEvent _woken = new(false);

        /// <summary>Gets whether a call of <see cref="Wait"/> always returns at once.</summary>
        public bool NeverWaits { get; init; }

        /// <summary>Gets after which time a wait ends by itself. Then <see cref="Wake"/> does nothing.</summary>
        public TimeSpan? PollTime { get; init; }

        /// <summary>Gets or sets how often a wait ends because of an event that nobody hears of.</summary>
        public int EventsInAWait { get; set; }

        public bool KeepsRequests { get; init; }

        public bool AnswersWhileHidden { get; init; }

        public bool TellsNoSize { get; init; }

        /// <summary>Gets whether a new window gets its size later.</summary>
        public bool HasNoScreen { get; init; }

        public bool WantsFrameBeforeSize { get; init; }

        /// <summary>Gets the state of each window when all fill the screen, or <see langword="null"/> when they have sizes of their own.</summary>
        public WindowState? ScreenState { get; init; }

        public Func<TimeSpan, TimeSpan> GetShownTime { get; init; } = static now => now;

        /// <summary>Gets the answer to a frame, and to whether somebody wants to know when it was shown.</summary>
        public Func<PlatformWindow, bool, PresentResult> Answer { get; init; } = static (_, _) => PresentResult.Shown;

        /// <summary>Gets the calls of <see cref="IPlatformWindow.RequestFrame"/>.</summary>
        public int Requests { get; set; }

        public List<PlatformWindow> Windows { get; } = [];

        public TimeSpan Now => clock.Now;

        public PlatformFeatures Features => PlatformFeatures.SeveralWindows | PlatformFeatures.FrameShown;

        public void Start(IPlatformSink sink)
        {
        }

        public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
        {
            var window = new PlatformWindow(this, request.Size, sink);
            Windows.Add(window);
            return window;
        }

        public void Wait(bool mayBlock)
        {
            if (!NeverWaits && !(mayBlock && EventsInAWait-- > 0))
            {
                _woken.WaitOne(mayBlock ? PollTime ?? Timeout.InfiniteTimeSpan : TimeSpan.Zero);
            }

            foreach (var window in Windows.ToArray())
            {
                window.Turn();
            }
        }

        public void Wake()
        {
            if (PollTime is null)
            {
                _woken.Set();
            }
        }

        public void Dispose() => _woken.Dispose();
    }

    private sealed class PlatformWindow(Platform platform, SizeF64 size, IWindowSink sink) : IPlatformWindow
    {
        private readonly FrameTiming _interval = new(TimeSpan.Zero, TimeSpan.FromMilliseconds(16));
        private bool _isRequested;
        private bool _isPresented;
        private long _shown;
        private WindowState _state;
        private bool _isStateTold;

        public WindowMetrics? Metrics { get; private set; } = platform.HasNoScreen ? null : ScriptedPlatform.CreateMetrics(platform.ScreenState is null ? size : new SizeF64(1280, 720));

        /// <summary>Gets whether a <see cref="IWindowSink.FrameDue"/> has come.</summary>
        public bool HasTold { get; private set; }

        public void Turn()
        {
            if (Metrics is null)
            {
                Resize(size);
            }

            if (platform.ScreenState is { } state && !_isStateTold)
            {
                _isStateTold = true;
                SetState(state);
            }

            if (_shown is not 0 and var id)
            {
                _shown = 0;
                sink.FrameShown(id, _interval with { Time = platform.GetShownTime(platform.Now) });
            }

            if (_isRequested && ((_state & WindowState.Hidden) == 0 || platform.AnswersWhileHidden))
            {
                (_isRequested, HasTold) = (false, true);
                sink.FrameDue(_interval with { Time = platform.Now + _interval.Interval });
            }
        }

        public void Update(in WindowRequest request)
        {
            if (platform.ScreenState is null && request.SizeToContent && request.Size != Metrics?.Size && (_isPresented || !platform.WantsFrameBeforeSize))
            {
                Resize(request.Size);
            }
        }

        public void SetState(WindowState state)
        {
            _state = state;
            _isRequested &= platform.KeepsRequests || (state & WindowState.Hidden) == 0;
            sink.StateChanged(state);
        }

        public PresentResult Present(in WindowFrame frame)
        {
            var result = platform.Answer(this, frame.WantsShown);
            _isPresented |= result == PresentResult.Shown;
            _shown = result == PresentResult.Shown && frame.WantsShown ? frame.FrameId : 0;
            return result;
        }

        public void RequestFrame()
        {
            platform.Requests++;
            _isRequested = true;
        }

        public void Activate()
        {
        }

        public void SetCursor(CursorShape cursor)
        {
        }

        public void SetTextInput(in TextInputRequest? request)
        {
        }

        public void Dispose() => platform.Windows.Remove(this);

        private void Resize(SizeF64 next)
        {
            var metrics = ScriptedPlatform.CreateMetrics(next);
            Metrics = metrics;
            if (!platform.TellsNoSize)
            {
                sink.Resized(metrics);
            }
        }
    }
}
