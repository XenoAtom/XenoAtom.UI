// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Testing;

/// <summary>One run of a test in <see cref="PlatformTests"/>: the application of the platform, without a framework.</summary>
internal sealed class PlatformTest : IPlatformSink, IDisposable
{
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly Action<TimeSpan>? _advance;
    private readonly List<PlatformTestWindow> _windows = [];
    private readonly int _threadId = Environment.CurrentManagedThreadId;

    public PlatformTest(IWindowPlatform platform, TimeProvider timeProvider, Action<TimeSpan>? advance)
    {
        (Platform, TimeProvider, _advance) = (platform, timeProvider, advance);
        Application = new ApplicationInfo { TimeProvider = timeProvider };
        platform.Start(this);
    }

    public IWindowPlatform Platform { get; }

    public ApplicationInfo Application { get; }

    public TimeProvider TimeProvider { get; }

    public bool Has(PlatformFeatures feature) => (Platform.Features & feature) == feature;

    /// <summary>Opens a window and shows its first frame.</summary>
    public PlatformTestWindow Open() => Open(new WindowRequest("Test", new SizeF64(300, 200)));

    public PlatformTestWindow Open(in WindowRequest request)
    {
        var window = new PlatformTestWindow(this);
        window.Window = Platform.Create(request, window);
        _windows.Add(window);
        Until(() => window.Window.Metrics is not null, "A window gets its size.");
        window.Present();

        // What the system tells about a new window.
        WaitAWhile();
        return window;
    }

    public void Forget(PlatformTestWindow window) => _windows.Remove(window);

    public void Until(Func<bool> condition, string expected) => Until(condition, () => expected);

    public void Until(Func<bool> condition, Func<string> expected)
    {
        if (!TryUntil(condition, Patience))
        {
            throw new TestFailedException($"This does not happen: {expected()}");
        }
    }

    public bool TryUntil(Func<bool> condition, TimeSpan patience)
    {
        for (var start = Stopwatch.GetTimestamp(); !condition();)
        {
            if (Stopwatch.GetElapsedTime(start) > patience)
            {
                return false;
            }

            Turn();
        }

        return true;
    }

    /// <summary>Waits as long as several frames of a display take, for what must not happen.</summary>
    public void WaitAWhile()
    {
        for (var i = 0; i < 40; i++)
        {
            Turn();
        }
    }

    private void Turn()
    {
        if (_advance is not null)
        {
            _advance(TimeSpan.FromMilliseconds(2));
        }
        else
        {
            Thread.Sleep(2);
        }

        Platform.Wait(mayBlock: false);
    }

    public void IsTrue(bool condition, string expected)
    {
        if (!condition)
        {
            throw new TestFailedException($"This is not true: {expected}");
        }
    }

    public void AreEqual<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new TestFailedException($"{what}: {actual}, and not {expected}.");
        }
    }

    public void VerifyThread() => IsTrue(Environment.CurrentManagedThreadId == _threadId, "The platform calls a sink on the window thread only.");

    public void Stopping() => VerifyThread();

    public void SettingsChanged(in SystemSettings settings) => VerifyThread();

    public void Dispose()
    {
        try
        {
            // What belongs to another one ends before it.
            while (_windows is [.., var window])
            {
                window.Close();
            }
        }
        finally
        {
            Platform.Dispose();
        }
    }
}

/// <summary>A window of a <see cref="PlatformTest"/>, which keeps what the platform tells.</summary>
internal sealed class PlatformTestWindow(PlatformTest test) : IWindowSink
{
    private readonly PictureRecorder _picture = new();
    private long _frameId;
    private bool _isClosed;

    // Until the platform has given it back, it must call nothing.
    public IPlatformWindow Window { get => field ?? throw new TestFailedException("The platform calls a sink before Create has returned."); set; } = null!;

    public List<WindowMetrics> Sizes { get; } = [];

    public List<FrameTiming> Frames { get; } = [];

    public List<long> Shown { get; } = [];

    public WindowState State { get; private set; }

    /// <summary>Shows a frame, also when the platform wants it later.</summary>
    /// <returns>The number of the frame.</returns>
    public long Present(bool wantsShown = false, ReadOnlySpan<WindowPartArea> parts = default)
    {
        for (var start = Stopwatch.GetTimestamp(); ;)
        {
            var metrics = Window.Metrics!.Value;
            _picture.Clear();
            _picture.FillRect(RectF64.FromSize(10, 10, metrics.Size.Width - 20, metrics.Size.Height - 20), Color.FromOklch(.6, .15, 40));
            var result = Window.Present(new WindowFrame
            {
                Picture = _picture,
                Background = Color.FromOklch(.2, .02, 250),
                Metrics = metrics,
                FrameId = ++_frameId,
                WantsShown = wantsShown,
                Parts = parts,
            });
            if (result is PresentResult.Shown or PresentResult.Hidden)
            {
                return _frameId;
            }

            test.IsTrue(Stopwatch.GetElapsedTime(start) < PlatformTest.Patience, $"A frame is shown at some time. The last answer is {result}.");
            if (result == PresentResult.Later)
            {
                var frames = Frames.Count;
                Window.RequestFrame();
                test.Until(() => Frames.Count > frames, "FrameDue comes after PresentResult.Later and a request.");
            }
        }
    }

    public void Verify(in WindowMetrics metrics)
    {
        test.IsTrue(metrics.Scale > 0 && metrics.Size is { Width: > 0, Height: > 0 } && metrics.Pixels is { Width: > 0, Height: > 0 }, $"A window has a size: {metrics}.");
        test.IsTrue(
            Math.Abs((metrics.Size.Width * metrics.Scale) - metrics.Pixels.Width) <= 1 && Math.Abs((metrics.Size.Height * metrics.Scale) - metrics.Pixels.Height) <= 1,
            $"The size in pixels is the one in units, with the scale: {metrics}.");
    }

    public void Close()
    {
        test.Forget(this);
        Window.Dispose();
        _isClosed = true;
    }

    public void Resized(in WindowMetrics metrics)
    {
        VerifyCall();
        test.AreEqual(metrics, Window.Metrics, "Metrics in a call of Resized");
        Sizes.Add(metrics);
    }

    public void StateChanged(WindowState state)
    {
        VerifyCall();
        State = state;
    }

    public void FrameDue(in FrameTiming timing)
    {
        VerifyCall();
        Frames.Add(timing);
    }

    public void FrameShown(long frameId, in FrameTiming timing)
    {
        VerifyCall();
        Shown.Add(frameId);
    }

    public void Input(in InputEvent input) => VerifyCall();

    public void TextInput(in TextInputEvent input) => VerifyCall();

    public void CloseRequested(CloseReason reason) => VerifyCall();

    public void Exposed() => VerifyCall();

    public void DrawNow() => VerifyCall();

    private void VerifyCall()
    {
        test.VerifyThread();
        test.IsTrue(!_isClosed, "Nothing comes for a window after its Dispose.");
        _ = Window;
    }
}
