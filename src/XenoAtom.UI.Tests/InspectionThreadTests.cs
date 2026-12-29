// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Tests;

/// <summary>The inspection of an app with two threads, from a third one, as the endpoint for agents does it.</summary>
[TestClass]
public sealed class InspectionThreadTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(20);

    [TestMethod]
    public void RenderAsync_SeesWhatWasPostedBefore()
    {
        var probe = new Probe(50, 50);
        using var app = new RunningApplication(() => new Window("Test") { Width = 100, Height = 100, Content = probe });
        var inspector = app.Get(static () => AppInspector.Get(Application.Current));
        for (var i = 0; i < 100; i++)
        {
            var color = i % 2 == 0 ? ThemeColor.Signal : ThemeColor.Ink;
            app.Dispatcher.Post(() => probe.Fill = color);
            var picture = inspector.RenderAsync(new PictureRequest { Region = RectF64.FromSize(20, 20, 1, 1) }).WaitAsync(s_timeout).GetAwaiter().GetResult();
            var expected = app.Get(() => Application.Current.Theme[color]);
            Assert.IsTrue(BitmapComparison.Compare(CreatePixel(expected), picture.Bitmap!, tolerance: 1).IsEqual, $"The change {i} is not in the picture.");
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void Log_AllocatesNothingOnBothThreads()
    {
        var probe = new Probe(50, 50);
        using var app = new RunningApplication(() => new Window("Test") { Content = probe });
        var frames = app.Get(static () => AppInspector.Get(Application.Current).Frames);
        Change(50);
        var listening = app.Get(frames.Listen);
        try
        {
            Change(200);

            // The platform counts a frame while it shows it, and its entry comes after that.
            var statistics = frames.GetStatistics(app.Window, s_timeout);
            Assert.IsTrue(SpinWait.SpinUntil(
                () => (statistics = frames.GetStatistics(app.Window, s_timeout)).Frames + statistics.ReplacedScenes == 200, s_timeout), $"{statistics}");
            Assert.AreEqual(200, statistics.Scenes);
            Assert.AreEqual(0, statistics.AllocatedByUpdates);
            Assert.AreEqual(0, statistics.AllocatedByFrames);
        }
        finally
        {
            // Only the UI thread can end it. A "using" would end it here, and its exception would hide the one of the test.
            app.Get(() =>
            {
                listening.Dispose();
                return true;
            });
        }

        void Change(int count)
        {
            for (var i = 0; i < count; i++)
            {
                var before = app.FrameCount;
                app.Dispatcher.Post(() => probe.Fill = probe.Fill == ThemeColor.Signal ? ThemeColor.Ink : ThemeColor.Signal);
                Assert.IsTrue(SpinWait.SpinUntil(() => app.FrameCount > before, s_timeout));
            }
        }
    }

    [TestMethod]
    public void Overlay_RestsWithTheApp()
    {
        var probe = new Probe(50, 50);
        using var app = new RunningApplication(() => new Window("Test") { Content = probe });
        app.Get(() =>
        {
            AppInspector.Get(Application.Current).ShowOverlay(app.Window);
            return true;
        });
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 40; i++)
        {
            app.Dispatcher.Post(() => probe.Fill = probe.Fill == ThemeColor.Signal ? ThemeColor.Ink : ThemeColor.Signal);
            Thread.Sleep(10);
        }

        // One picture at the start, one for each quarter of a second, and two at the end. Then the frames stop.
        var last = -1;
        Assert.IsTrue(SpinWait.SpinUntil(() =>
        {
            Thread.Sleep(600);
            return last == (last = app.FrameCount);
        }, s_timeout), "The overlay keeps the app awake.");
        Assert.IsLessThanOrEqualTo(4 + (clock.Elapsed / StatisticsOverlay.Interval), app.Get(() => app.Window.Overlay!.Version));
    }

    [TestMethod]
    public void TheEndOfTheApp_EndsRenderAsync()
    {
        using var isIn = new ManualResetEventSlim();
        using var canLeave = new ManualResetEventSlim();
        using var app = new RunningApplication(static () => new Window("Test"));
        var inspector = app.Get(static () => AppInspector.Get(Application.Current));
        app.Dispatcher.Post(() =>
        {
            isIn.Set();
            canLeave.Wait(s_timeout);
            Application.Current.Shutdown();
        });
        Assert.IsTrue(isIn.Wait(s_timeout));
        var picture = inspector.RenderAsync(default);
        canLeave.Set();
        Assert.Throws<OperationCanceledException>(() => picture.WaitAsync(s_timeout).GetAwaiter().GetResult());
    }

    private static Bitmap CreatePixel(Color color)
    {
        var recorder = new PictureRecorder();
        recorder.FillRect(RectF64.FromSize(0, 0, 1, 1), color);
        return recorder.ToBitmap(new Size32(1, 1));
    }

    private sealed class RunningApplication : IWindowPlatform, IPlatformWindow
    {
        private readonly AutoResetEvent _signal = new(false);
        private readonly Thread _thread;
        private volatile int _frameCount;

        public RunningApplication(Func<Window> create)
        {
            Window? window = null;
            Dispatcher? dispatcher = null;
            using var isShown = new ManualResetEventSlim();
            _thread = new Thread(() => Application.Run(this, () =>
            {
                dispatcher = Application.Current.Dispatcher;
                window = create();
                isShown.Set();
                return window;
            })) { IsBackground = true };
            _thread.Start();
            Assert.IsTrue(isShown.Wait(s_timeout));
            Assert.IsTrue(SpinWait.SpinUntil(() => _frameCount > 0, s_timeout));
            (Window, Dispatcher) = (window!, dispatcher!);
        }

        public Window Window { get; }

        public Dispatcher Dispatcher { get; }

        public int FrameCount => _frameCount;

        public PlatformFeatures Features => default;

        public WindowMetrics? Metrics => new(new SizeF64(100, 100), new Size32(100, 100), 1);

        /// <summary>Gets something on the UI thread.</summary>
        public T Get<T>(Func<T> get) => Dispatcher.InvokeAsync(get).WaitAsync(s_timeout).GetAwaiter().GetResult();

        public void Start(IPlatformSink sink)
        {
        }

        public IPlatformWindow Create(in WindowRequest request, IWindowSink sink) => this;

        public void Wait(bool mayBlock)
        {
            if (mayBlock)
            {
                _signal.WaitOne();
            }
        }

        public void Wake() => _signal.Set();

        public PresentResult Present(in WindowFrame frame)
        {
            _frameCount++;
            return PresentResult.Shown;
        }

        public void Update(in WindowRequest request)
        {
        }

        public void SetState(WindowState state)
        {
        }

        public void Activate()
        {
        }

        public void RequestFrame()
        {
        }

        public void SetCursor(CursorShape cursor)
        {
        }

        public void SetTextInput(in TextInputRequest? request)
        {
        }

        /// <summary>It is the platform and its window. Both are disposed at the end, and the test disposes it to end the app.</summary>
        public void Dispose()
        {
            if (Thread.CurrentThread == _thread || !_thread.IsAlive)
            {
                return;
            }

            try
            {
                Dispatcher.Post(static () => Application.Current.Shutdown());
            }
            catch (InvalidOperationException)
            {
                // It has ended meanwhile.
            }

            Assert.IsTrue(_thread.Join(s_timeout), "The application does not end.");
        }
    }
}
