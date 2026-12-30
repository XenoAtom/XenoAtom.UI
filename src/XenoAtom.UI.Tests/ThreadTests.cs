// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class ThreadTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(20);

    [TestMethod]
    public void Application_HasAThreadOfItsOwn()
    {
        var threads = new ConcurrentQueue<Thread>();
        using var app = new ThreadedApplication(() =>
        {
            threads.Enqueue(Thread.CurrentThread);
            return new Window("Test") { Content = new Button("Go").Click(() => threads.Enqueue(Thread.CurrentThread)) };
        });
        app.Click(new PointF64(10, 10));
        app.Until(() => threads.Count == 2);
        Assert.HasCount(1, threads.Distinct());
        Assert.AreEqual("XenoAtom.UI", threads.First().Name);
        Assert.AreNotSame(app.WindowThread, threads.First());
        app.Close();
        Assert.IsNull(app.WaitForEnd());
        Assert.IsFalse(threads.First().IsAlive);
        Assert.IsTrue(app.Platform.IsDisposed);
        Assert.IsEmpty(app.Platform.Windows);
    }

    [TestMethod]
    public void SlowHandler_DoesNotStopTheWindow()
    {
        using var isIn = new ManualResetEventSlim();
        using var canLeave = new ManualResetEventSlim();
        using var app = new ThreadedApplication(() => new Window("Test")
        {
            Content = new Button("Go").Click(() =>
            {
                isIn.Set();
                canLeave.Wait(s_timeout);
            }),
        });
        app.Click(new PointF64(10, 10));
        Assert.IsTrue(isIn.Wait(s_timeout));

        // The system has lost the pixels of the window, and then the user drags its edge. Both need a frame while the application is busy.
        var frames = app.Platform.FrameCount;
        app.Do(static window => window.Sink.Exposed());
        app.Until(() => app.Platform.FrameCount > frames);
        frames = app.Platform.FrameCount;
        app.Do(static window =>
        {
            window.Resize(new SizeF64(300, 300));
            window.Sink.DrawNow();
        });
        Assert.AreEqual(frames + 1, app.Platform.FrameCount);
        canLeave.Set();
        app.Close();
        Assert.IsNull(app.WaitForEnd());
    }

    [TestMethod]
    public void WindowThatIsDragged_ShowsItsNewLayout()
    {
        using var app = new ThreadedApplication(() => new Window("Test")
        {
            Width = 100,
            Height = 100,
            Content = new Probe(1, 1) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch },
        });
        var isRight = false;
        for (var i = 0; i < 100 && !isRight; i++)
        {
            // On a busy computer the layout can come too late. Then the window shows the old one, and does not wait for the application again before it has answered.
            var size = new SizeF64(200 + i, 100);
            app.Do(window =>
            {
                window.Resize(size);
                window.Sink.DrawNow();
                isRight = IsCovered(window);
            });
            app.Until(() =>
            {
                var hasCome = false;
                app.Do(window => hasCome = IsCovered(window));
                return hasCome;
            });
        }

        Assert.IsTrue(isRight);

        static bool IsCovered(ThreadedWindow window)
        {
            var row = window.Capture().GetRow(50);
            return row[^4..].SequenceEqual(row[..4]);
        }
    }

    [TestMethod]
    public void OtherThread_ChangesAValueThroughTheDispatcher()
    {
        var count = new State<int>(0);
        Application? application = null;
        var texts = new ConcurrentQueue<string>();
        using var app = new ThreadedApplication(() =>
        {
            application = Application.Current;
            return new Window("Test") { Content = new TextBlock(() => $"{Add(count.Value)}") };
        });
        app.Until(() => application is not null);
        for (var i = 0; i < 100; i++)
        {
            application!.Dispatcher.Post(() => count.Value++);
        }

        app.Until(() => texts.Contains("100"));

        string Add(int value)
        {
            var text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            texts.Enqueue(text);
            return text;
        }
    }

    [TestMethod]
    public void HandlerThatAwaits_ComesBackToItsThread()
    {
        var threads = new ConcurrentQueue<Thread>();
        using var app = new ThreadedApplication(() => new Window("Test") { Content = new Button("Go").Click(async () =>
        {
            threads.Enqueue(Thread.CurrentThread);
            await Task.Delay(1);
            threads.Enqueue(Thread.CurrentThread);
            await Task.Run(static () => { });
            threads.Enqueue(Thread.CurrentThread);
        }) });
        app.Click(new PointF64(10, 10));
        app.Until(() => threads.Count == 3);
        Assert.HasCount(1, threads.Distinct());
    }

    [TestMethod]
    public void ApplicationWithNothingToDo_Sleeps()
    {
        using var app = new ThreadedApplication(CounterTests.CreateCounter);
        app.Until(() => app.Platform.FrameCount > 0);

        // The window thread can wake once more for a message that it has already handled.
        Thread.Sleep(50);
        var (frames, waits) = (app.Platform.FrameCount, app.Platform.WaitCount);
        Thread.Sleep(200);
        Assert.AreEqual((frames, waits), (app.Platform.FrameCount, app.Platform.WaitCount));
    }

    [TestMethod]
    public void ExceptionOfAHandler_ComesOutOfRun()
    {
        using var app = new ThreadedApplication(static () => new Window("Test") { Content = new Button("Go").Click(static () => throw new NotSupportedException("Mine")) });
        app.Click(new PointF64(10, 10));
        Assert.AreEqual("Mine", app.WaitForEnd()?.Message);
        Assert.IsTrue(app.Platform.IsDisposed);
        Assert.IsEmpty(app.Platform.Windows);
    }

    [TestMethod]
    public void ExceptionOfAHandler_IsReported()
    {
        var failures = new ConcurrentQueue<Exception>();
        var clicks = 0;
        using var app = new ThreadedApplication(() =>
        {
            Application.Current.Failed += failures.Enqueue;
            return new Window("Test") { Content = new Button("Go").Click(() => throw new NotSupportedException($"{++clicks}")) };
        });
        app.Click(new PointF64(10, 10));
        app.Click(new PointF64(10, 10));
        app.Until(() => failures.Count == 2);
        CollectionAssert.AreEqual(new[] { "1", "2" }, failures.Select(static failure => failure.Message).ToArray());
        app.Close();
        Assert.IsNull(app.WaitForEnd());
    }

    [TestMethod]
    public void ExceptionBeforeTheFirstWindow_ComesOutOfRun()
    {
        using var app = new ThreadedApplication(static () => throw new NotSupportedException("Mine"));
        Assert.AreEqual("Mine", app.WaitForEnd()?.Message);
        Assert.IsTrue(app.Platform.IsDisposed);
    }

    [TestMethod]
    public void ExceptionOfTheWindowSystem_EndsTheApplication()
    {
        Thread? thread = null;
        using var app = new ThreadedApplication(() =>
        {
            thread = Thread.CurrentThread;
            return CounterTests.CreateCounter();
        });
        app.Post(static _ => throw new NotSupportedException("The display is gone"));
        Assert.AreEqual("The display is gone", app.WaitForEnd()?.Message);
        Assert.IsFalse(thread!.IsAlive);
        Assert.IsTrue(app.Platform.IsDisposed);
        Assert.IsEmpty(app.Platform.Windows);
    }

    [TestMethod]
    public void LastWindow_EndsTheApplication()
    {
        var second = new Window("Second") { Width = 50, Height = 40 };
        using var app = new ThreadedApplication(() => new Window("First") { Content = new Button("Go").Click(() =>
        {
            Application.Current.Show(second);
            second.Title = "Other";
        }) });
        app.Click(new PointF64(10, 10));
        app.Until(() => app.Platform.Windows is [_, { Title: "Other" } other] && other.Metrics.Size == new SizeF64(50, 40));
        app.Close();
        app.Until(() => app.Platform.Windows is [{ Title: "Other" }]);
        app.Close();
        Assert.IsNull(app.WaitForEnd());
    }

    /// <summary>Calls <see cref="Application.Run"/> on a thread that plays the main thread of a program.</summary>
    private sealed class ThreadedApplication : IDisposable
    {
        private Exception? _failure;

        public ThreadedApplication(Func<Window> create)
        {
            WindowThread = new Thread(() =>
            {
                try
                {
                    Application.Run(Platform, create);
                }
                catch (Exception exception)
                {
                    _failure = exception;
                }
            }) { IsBackground = true };
            WindowThread.Start();
        }

        public ThreadedPlatform Platform { get; } = new();

        public Thread WindowThread { get; }

        /// <summary>Runs something on the window thread when there is a window with a frame.</summary>
        public void Post(Action<ThreadedWindow> action)
        {
            Until(() => Platform is { FrameCount: > 0, Windows.Count: > 0 });
            Platform.Post(() => action(Platform.Windows[0]));
        }

        /// <summary>The same, and waits for it.</summary>
        public void Do(Action<ThreadedWindow> action)
        {
            using var isDone = new ManualResetEventSlim();
            Post(window =>
            {
                action(window);
                isDone.Set();
            });
            Assert.IsTrue(isDone.Wait(s_timeout));
        }

        public void Click(PointF64 position) => Do(window =>
        {
            window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left });
            window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
        });

        public void Close() => Do(static window => window.Sink.CloseRequested(CloseReason.User));

        public void Until(Func<bool> condition) => Assert.IsTrue(SpinWait.SpinUntil(condition, s_timeout), $"It does not happen. {_failure}");

        public Exception? WaitForEnd()
        {
            Assert.IsTrue(WindowThread.Join(s_timeout), "The application does not end.");
            return _failure;
        }

        public void Dispose()
        {
            while (WindowThread.IsAlive && Platform.Windows.Count > 0)
            {
                Platform.Post(() => Platform.Windows.FirstOrDefault()?.Sink.CloseRequested(CloseReason.User));
                WindowThread.Join(10);
            }

            Assert.IsTrue(WindowThread.Join(s_timeout), "The application does not end.");
        }
    }

    /// <summary>A window system in memory that sleeps while nothing happens.</summary>
    private sealed class ThreadedPlatform : IWindowPlatform
    {
        private readonly AutoResetEvent _signal = new(false);
        private readonly ConcurrentQueue<Action> _events = new();
        private volatile ThreadedWindow[] _windows = [];
        private volatile int _frameCount;
        private volatile int _waitCount;

        public IReadOnlyList<ThreadedWindow> Windows => _windows;

        public int FrameCount => _frameCount;

        public int WaitCount => _waitCount;

        public bool IsDisposed { get; private set; }

        public void Post(Action action)
        {
            _events.Enqueue(action);
            _signal.Set();
        }

        public PlatformFeatures Features => PlatformFeatures.SeveralWindows;

        public void Start(IPlatformSink sink)
        {
        }

        public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
        {
            var window = new ThreadedWindow(this, request, sink);
            _windows = [.. _windows, window];
            return window;
        }

        public void Remove(ThreadedWindow window) => _windows = [.. _windows.Where(other => other != window)];

        public void CountFrame() => _frameCount++;

        public void Wait(bool mayBlock)
        {
            _waitCount++;
            if (mayBlock)
            {
                _signal.WaitOne();
            }

            while (_events.TryDequeue(out var action))
            {
                action();
            }
        }

        public void Wake() => _signal.Set();

        public void Dispose() => IsDisposed = true;
    }

    private sealed class ThreadedWindow(ThreadedPlatform platform, WindowRequest request, IWindowSink sink) : IPlatformWindow
    {
        private readonly PictureRecorder _frame = new();

        public IWindowSink Sink => sink;

        public volatile string Title = request.Title;

        public WindowMetrics Metrics { get; private set; } = GetMetrics(request.Size);

        WindowMetrics? IPlatformWindow.Metrics => Metrics;

        public void Update(in WindowRequest newRequest) => Title = newRequest.Title;

        public void SetState(WindowState state) => sink.StateChanged(state);

        public void Activate() => sink.StateChanged(WindowState.Active);

        public void RequestFrame() => platform.Post(() => sink.FrameDue(default));

        public void SetCursor(CursorShape cursor)
        {
        }

        public void SetTextInput(in TextInputRequest? textRequest)
        {
        }

        public PresentResult Present(in WindowFrame frame)
        {
            _frame.Clear();
            _frame.Draw(frame.Picture);
            platform.CountFrame();
            return PresentResult.Shown;
        }

        public void Resize(SizeF64 size) => sink.Resized(Metrics = GetMetrics(size));

        public Bitmap Capture() => _frame.ToBitmap(Metrics.Pixels, new RenderOptions());

        public void Dispose() => platform.Remove(this);

        private static WindowMetrics GetMetrics(SizeF64 size) => new(size, new Size32((int)size.Width, (int)size.Height), 1);
    }
}
