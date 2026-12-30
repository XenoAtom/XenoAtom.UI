// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed partial class FrameLogTests
{
    private static readonly TimeSpan s_ever = TimeSpan.MaxValue;

    [TestMethod]
    public void KnownTimes_GiveKnownPercentiles()
    {
        var probe = new Probe(10, 10);
        using var app = new PlayedApplication(() => new Window("Test") { Content = probe });
        using var listening = app.Log.Listen();

        // 1 to 100 ms, not in their order. 37 has no divisor in common with 100. One millisecond passes between two frames.
        for (var i = 1; i <= 100; i++)
        {
            var time = i * 37 % 100 + 1;
            app.Clock.Advance(TimeSpan.FromMilliseconds(1));
            app.Platform.Present = () =>
            {
                app.Clock.Advance(TimeSpan.FromMilliseconds(time));
                return PresentResult.Shown;
            };
            app.ChangeColor(probe);
        }

        var statistics = app.Log.GetStatistics(app.Window, s_ever);
        Assert.AreEqual((100, 0, 100, 0), (statistics.Frames, statistics.HiddenFrames, statistics.Scenes, statistics.ReplacedScenes));
        Assert.AreEqual(Create(50, 95, 99, 100), statistics.FrameTime);
        Assert.AreEqual(statistics.FrameTime, statistics.PresentTime);
        Assert.AreEqual(default, statistics.DrawTime);
        Assert.AreEqual(default, statistics.UpdateTime);

        // The last frame took 1 ms, the one before 64 ms, and the one before that 27 ms. Each started 1 ms after the end of the last one.
        Assert.AreEqual(1, app.Log.GetStatistics(app.Window, TimeSpan.FromMilliseconds(1)).Frames);
        Assert.AreEqual(2, app.Log.GetStatistics(app.Window, TimeSpan.FromMilliseconds(2)).Frames);
        Assert.AreEqual(2, app.Log.GetStatistics(app.Window, TimeSpan.FromMilliseconds(66)).Frames);
        statistics = app.Log.GetStatistics(app.Window, TimeSpan.FromMilliseconds(67));
        Assert.AreEqual((3, Create(27, 64, 64, 64)), (statistics.Frames, statistics.FrameTime));

        static TimeDistribution Create(int p50, int p95, int p99, int worst) => new()
        {
            P50 = TimeSpan.FromMilliseconds(p50),
            P95 = TimeSpan.FromMilliseconds(p95),
            P99 = TimeSpan.FromMilliseconds(p99),
            Worst = TimeSpan.FromMilliseconds(worst),
        };
    }

    [TestMethod]
    public void QuietWindow_HasNoFrames()
    {
        using var app = new PlayedApplication(CounterTests.CreateCounter);
        using var listening = app.Log.Listen();
        app.Runner.Turn();
        Assert.AreEqual(default, app.Log.GetStatistics(app.Window, s_ever));
    }

    [TestMethod]
    public void LabelOfTheSameSize_RecordsItsGroupAndArrangesNothing()
    {
        var count = new State<int>(0);
        using var app = new TestApplication(() =>
        {
            // So many visuals have a group of their own.
            var others = new VStack([.. Enumerable.Range(0, 30).Select(static _ => new TextBlock("Other"))]);
            return new Window("Test") { Content = new VStack(new TextBlock(() => $"Clicked {count.Value} times"), new Button("Click").Click(() => count.Value++), others) };
        });
        var log = app.Inspector.Frames;
        using var listening = log.Listen();
        app.Find(Role.Button, "Click").Press();
        var update = log.GetStatistics(app.Window, s_ever).LastUpdate!.Value;
        Assert.AreEqual((1, 1, 0), (update.Rounds, update.Measured, update.Arranged));
        Assert.AreEqual((1, 1), (update.RecordedGroups, update.ReusedGroups));
        Assert.AreEqual(app.Window.SceneNumber, update.Scene);

        // A longer text changes the layout too.
        count.Value = 1000;
        app.Turn();
        update = log.GetStatistics(app.Window, s_ever).LastUpdate!.Value;
        Assert.IsGreaterThan(0, update.Arranged);
        Assert.AreEqual(1, update.Rounds);
    }

    [TestMethod]
    public void EachStep_HasItsTime()
    {
        PlayedApplication? app = null;
        var slow = new Slow(milliseconds => app?.Clock.Advance(TimeSpan.FromMilliseconds(milliseconds)));
        using (app = new PlayedApplication(() => new Window("Test") { Content = new VStack(slow) }))
        {
            using var listening = app.Log.Listen();
            slow.Wanted = 30;
            app.Runner.Turn();
            var update = app.Log.GetStatistics(app.Window, s_ever).LastUpdate!.Value;
            Assert.AreEqual((TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(3), TimeSpan.FromMilliseconds(100)), (update.MeasureTime, update.ArrangeTime, update.RecordTime));
            Assert.AreEqual(TimeSpan.FromMilliseconds(123), update.Time);
            slow.Wanted = 40;
            app.Runner.Turn();
            var all = app.Log.GetStatistics(app.Window, s_ever).AllUpdates;
            Assert.AreEqual((update.Time * 2, update.MeasureTime * 2, update.ArrangeTime * 2, update.RecordTime * 2), (all.Time, all.MeasureTime, all.ArrangeTime, all.RecordTime));
        }
    }

    [TestMethod]
    public void LayoutThatStartsAgain_HasMoreRounds()
    {
        var probe = new Probe(10, 10);
        var follower = new Follower(probe);
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(follower, probe) });
        var log = app.Inspector.Frames;
        using var listening = log.Listen();
        probe.Wanted = new SizeF64(10, 30);
        app.Turn();
        Assert.AreEqual(30, follower.Size.Height);
        Assert.AreEqual(2, log.GetStatistics(app.Window, s_ever).LastUpdate!.Value.Rounds);
    }

    [TestMethod]
    public void ReplacedScene_HasNoFrame()
    {
        var probe = new Probe(10, 10);
        using var app = new PlayedApplication(() => new Window("Test") { Content = probe });
        using var listening = app.Log.Listen();
        app.ChangeColor(probe);

        // Two frames of the application, and the window thread comes only after the second one.
        foreach (var color in (ThemeColor[])[ThemeColor.Accent, ThemeColor.Plate])
        {
            probe.Fill = color;
            app.Application.Frame();
        }

        // Nobody has drawn a newer scene yet, so nobody knows that the first one is too late.
        Assert.AreEqual((3, 1, 0), Get());
        app.Runner.Turn();
        Assert.AreEqual((3, 2, 1), Get());

        (int, int, int) Get()
        {
            var statistics = app.Log.GetStatistics(app.Window, s_ever);
            return (statistics.Scenes, statistics.Frames, statistics.ReplacedScenes);
        }
    }

    [TestMethod]
    public void FrameThatIsNotShown_CountsApart()
    {
        var probe = new Probe(10, 10);
        using var app = new PlayedApplication(() => new Window("Test") { Content = probe });
        using var listening = app.Log.Listen();
        app.Platform.Present = () =>
        {
            app.Clock.Advance(TimeSpan.FromSeconds(1));
            return PresentResult.Again;
        };
        app.ChangeColor(probe);
        app.Platform.Present = static () => PresentResult.Shown;
        app.Runner.Turn();
        var statistics = app.Log.GetStatistics(app.Window, s_ever);
        Assert.AreEqual((1, 1), (statistics.Scenes, statistics.Frames));
        Assert.IsGreaterThan(0, statistics.HiddenFrames);
        Assert.AreEqual(TimeSpan.Zero, statistics.FrameTime.Worst);
    }

    /// <summary>The window system can tell in the middle of a frame that its pixels are lost.</summary>
    [TestMethod]
    public void WindowThatIsExposedDuringAFrame_GetsAnotherOne()
    {
        var probe = new Probe(10, 10);
        using var app = new PlayedApplication(() => new Window("Test") { Content = probe });
        var frames = 0;
        app.Platform.Present = () =>
        {
            if (frames++ == 0)
            {
                app.Platform.Sink!.Exposed();
            }

            return PresentResult.Shown;
        };
        app.ChangeColor(probe);
        app.Runner.Turn();
        Assert.AreEqual(2, frames);
    }

    [TestMethod]
    [DoNotParallelize]
    public void Listener_AllocatesNothing()
    {
        using var app = new TestApplication(CounterTests.CreateCounter);
        var log = app.Inspector.Frames;
        using var listening = log.Listen();
        var (first, second) = (app.Find(Role.Button, "Click").Bounds.Center, app.Find(Role.Button, "Quiet").Bounds.Center);
        var (frames, runs) = (app.FrameCount, 0);
        Assert.AreEqual(0, app.Allocations(() =>
        {
            runs++;
            app.MovePointer(first);
            app.MovePointer(second);
            app.LeavePointer();
        }));

        // The log has seen the same, and to read it often costs nothing either.
        var statistics = log.GetStatistics(app.Window, s_ever);
        Assert.AreEqual(app.FrameCount - frames, statistics.Frames);
        Assert.AreEqual((runs * 3, 0L), (statistics.Frames, statistics.LastUpdate!.Value.AllocatedBytes));
        var allocated = long.MaxValue;
        for (var i = 0; i < 5; i++)
        {
            // When the computer is short of memory, the pool lets its arrays go, and the next read gets a new one.
            var before = GC.GetAllocatedBytesForCurrentThread();
            statistics = log.GetStatistics(app.Window, s_ever);
            allocated = Math.Min(allocated, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.AreEqual(0, allocated);
        Assert.AreEqual(runs * 3, statistics.Frames);
    }

    [TestMethod]
    public void AllocatedBytes_AreFound()
    {
        var size = new State<int>(100);
        using var app = new PlayedApplication(() => new Window("Test") { Content = new TextBlock(() => new string('x', size.Value)) });
        using var listening = app.Log.Listen();
        app.Platform.Present = static () =>
        {
            GC.KeepAlive(new byte[5000]);
            return PresentResult.Shown;
        };
        size.Value = 1000;
        app.Runner.Turn();
        var statistics = app.Log.GetStatistics(app.Window, s_ever);
        Assert.IsGreaterThan(2000, statistics.AllocatedByUpdates);
        Assert.IsTrue(statistics.AllocatedByFrames is >= 5000 and < 10000, $"{statistics.AllocatedByFrames}");
    }

    [TestMethod]
    public void FirstListener_Starts_AndLastOneEnds()
    {
        using var app = new TestApplication(CounterTests.CreateCounter);
        var log = app.Inspector.Frames;
        Assert.ThrowsExactly<InvalidOperationException>(() => log.GetStatistics(app.Window, s_ever));
        var first = log.Listen();
        var second = log.Listen();
        app.Find(Role.Button, "Click").Press();
        first.Dispose();
        first.Dispose();
        Assert.AreEqual(1, log.GetStatistics(app.Window, s_ever).Frames);
        second.Dispose();
        Assert.IsNull(app.Application.Frames);
        Assert.IsNull(app.Window.Frames);
        Assert.ThrowsExactly<InvalidOperationException>(() => log.GetStatistics(app.Window, s_ever));

        // The next one starts with an empty log.
        using var third = log.Listen();
        Assert.AreEqual(default, log.GetStatistics(app.Window, s_ever));
    }

    [TestMethod]
    public void EachWindow_HasItsOwnEntries()
    {
        var (first, second) = (new Probe(10, 10), new Probe(10, 10));
        using var app = new PlayedApplication(() => new Window("First") { Content = first });
        using var listening = app.Log.Listen();
        var other = new Window("Second") { Content = second };
        app.Application.Show(other);
        app.Runner.Turn();
        app.Runner.Turn();
        var frames = app.Log.GetStatistics(other, s_ever).Frames;
        Assert.IsGreaterThan(0, frames);
        app.ChangeColor(second);
        Assert.AreEqual(frames + 1, app.Log.GetStatistics(other, s_ever).Frames);
        Assert.AreEqual(0, app.Log.GetStatistics(app.Window, s_ever).Frames);
        other.Close();
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Log.GetStatistics(other, s_ever));
    }

    [TestMethod]
    public void WrongCalls_Throw()
    {
        IDisposable listening;
        using (var app = new TestApplication(CounterTests.CreateCounter))
        {
            var log = app.Inspector.Frames;
            listening = log.Listen();
            Assert.ThrowsExactly<ArgumentNullException>(() => log.GetStatistics(null!, s_ever));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => log.GetStatistics(app.Window, TimeSpan.Zero));
            Assert.ThrowsExactly<InvalidOperationException>(() => log.GetStatistics(new Window("Closed"), s_ever));
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    log.Listen();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            thread.Start();
            thread.Join();
            Assert.IsInstanceOfType<InvalidOperationException>(failure);
        }

        // An application that has ended does not mind.
        listening.Dispose();
    }

    [TestMethod]
    [DataRow(0, 0, 0)]
    [DataRow(1, 0, 1)]
    [DataRow(1000, 0, 1000)]
    [DataRow(1001, 1, 1000)]
    [DataRow(5000, 4000, 1000)]
    public void Ring_KeepsTheLastEntries(int written, int first, int count)
    {
        var ring = new FrameRing<int>();
        for (var i = 0; i < written; i++)
        {
            ring.Add(i);
        }

        CollectionAssert.AreEqual(Enumerable.Range(first, count).ToArray(), ring.CopyTo(new int[FrameRing<int>.Capacity], out var hasLost).ToArray());
        Assert.AreEqual(written > 1000, hasLost);
    }

    [TestMethod]
    public void Ring_NeverGivesAPartOfAnEntry()
    {
        var ring = new FrameRing<Wide>();
        var isDone = false;
        var writer = new Thread(() =>
        {
            for (long i = 0; !Volatile.Read(ref isDone); i++)
            {
                ring.Add(new Wide(i, i, i, i, i, i, i, i));
            }
        });
        writer.Start();
        var (copies, entries, failures) = (0, 0L, 0);
        var buffer = new Wide[FrameRing<Wide>.Capacity];
        var until = Environment.TickCount64 + 500;
        while (Environment.TickCount64 < until)
        {
            var copy = ring.CopyTo(buffer, out _);
            for (var i = 0; i < copy.Length; i++)
            {
                var value = copy[0].A + i;
                failures += copy[i] == new Wide(value, value, value, value, value, value, value, value) ? 0 : 1;
            }

            (copies, entries) = (copies + 1, entries + copy.Length);
        }

        Volatile.Write(ref isDone, true);
        writer.Join();
        Assert.AreEqual(0, failures, $"{copies} copies, {entries} entries");
        Assert.IsGreaterThan(0, entries);
    }

    private readonly record struct Wide(long A, long B, long C, long D, long E, long F, long G, long H);

    /// <summary>A visual that is as high as another one has become.</summary>
    private sealed class Follower(Visual other) : Visual
    {
        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(10, other.Size.Height));
    }

    /// <summary>A visual whose steps take 20, 3 and 100 ms.</summary>
    private sealed partial class Slow(Action<int> wait) : Visual
    {
        [Bindable]
        public partial double Wanted { get; set; }

        protected override SizeHints OnMeasure(Rendering.MeasureContext context)
        {
            wait(20);
            return new(new SizeF64(10, Wanted));
        }

        protected override void OnArrange(Rendering.ArrangeContext context) => wait(3);

        protected override void OnRender(Rendering.DrawContext context) => wait(100);
    }

    private sealed class PlayedClock : TimeProvider
    {
        private long _now = 5;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _now;

        public void Advance(TimeSpan time) => _now += time.Ticks;
    }

    /// <summary>An application whose test says how long a frame takes, and what becomes of it.</summary>
    private sealed class PlayedApplication : IDisposable
    {
        public PlayedApplication(Func<Window> create)
        {
            Runner = new ApplicationRunner(Platform, new ApplicationInfo { TimeProvider = Clock }, () => Window = create());
            Application = Application.Current;
            Log = AppInspector.Get(Application).Frames;
            Runner.Turn();
            Runner.Turn();
        }

        public PlayedClock Clock { get; } = new();

        public PlayedPlatform Platform { get; } = new();

        public ApplicationRunner Runner { get; }

        public Application Application { get; }

        public Window Window { get; private set; } = null!;

        public FrameLog Log { get; }

        public void ChangeColor(Probe probe)
        {
            probe.Fill = probe.Fill == ThemeColor.Accent ? ThemeColor.Ink : ThemeColor.Accent;
            Runner.Turn();
        }

        public void Dispose() => Runner.Dispose();
    }

    private sealed class PlayedPlatform : IWindowPlatform
    {
        public Func<PresentResult> Present { get; set; } = static () => PresentResult.Shown;

        public IWindowSink? Sink { get; private set; }

        public PlatformFeatures Features => PlatformFeatures.SeveralWindows;

        public void Start(IPlatformSink sink)
        {
        }

        public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
        {
            Sink ??= sink;
            return new PlayedWindow(this, new WindowMetrics(request.Size, new Size32((int)request.Size.Width, (int)request.Size.Height), 1));
        }

        public void Wait(bool mayBlock)
        {
        }

        public void Wake()
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class PlayedWindow(PlayedPlatform platform, WindowMetrics metrics) : IPlatformWindow
    {
        public WindowMetrics? Metrics => metrics;

        public void Update(in WindowRequest request)
        {
        }

        public void SetState(WindowState state)
        {
        }

        public void Activate()
        {
        }

        public PresentResult Present(in WindowFrame frame) => platform.Present();

        public void RequestFrame()
        {
        }

        public void SetCursor(CursorShape cursor)
        {
        }

        public void SetTextInput(in TextInputRequest? request)
        {
        }

        public void Dispose()
        {
        }
    }
}
