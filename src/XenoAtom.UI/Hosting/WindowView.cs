// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Hosting;

/// <summary>
/// The side of a window that lives on the window thread. It draws the newest scene, and says what is under the pointer in the scene that the user sees.
/// </summary>
internal sealed class WindowView(Window window, UILoop ui, WindowLoop windows, WindowRequest request) : IWindowSink
{
    // How long a window that is resized waits for its content. This is the time of a frame at 60 Hz.
    private static readonly TimeSpan s_resizePatience = TimeSpan.FromMilliseconds(16);

    private readonly PictureRecorder _frame = new();
    private readonly AutoResetEvent _published = new(false);
    private IPlatformWindow? _platformWindow;
    private bool _hasScene;
    private bool _isDrawing;
    private long _sentMetrics;

    // The last event of the pointer. While the pointer rests, another visual can come under it.
    private InputEvent _pointer;
    private bool _hasPointer;

    public Window Window => window;

    public SceneBuffers Scenes { get; } = new();

    /// <summary>Gets or sets the number of the metrics that the UI thread knows. Only the UI thread uses it.</summary>
    public long MetricsVersion { get; set; }

    /// <summary>Gets whether the window does not show its scene yet.</summary>
    public bool NeedsFrame { get; private set; }

    /// <summary>Creates the window. Its first scene makes it visible.</summary>
    public void Create()
    {
        _platformWindow = windows.Platform.Create(request, this);
        windows.Add(this);
        Resized(_platformWindow.Metrics);
    }

    public void Destroy()
    {
        if (_platformWindow is { } platformWindow)
        {
            _platformWindow = null;
            windows.Remove(this);
            platformWindow.Dispose();
            _published.Dispose();
        }
    }

    /// <summary>Called on the UI thread, with a scene in the buffers.</summary>
    public void Publish()
    {
        Scenes.Publish();
        try
        {
            _published.Set();
        }
        catch (ObjectDisposedException)
        {
            // The window system has failed. The application hears of it soon.
        }

        windows.Platform.Wake();
    }

    /// <summary>Called on the UI thread.</summary>
    public void SetTitle(string title)
    {
        if (title != request.Title)
        {
            request = request with { Title = title };
            windows.Post(() => _platformWindow?.SetTitle(title));
        }
    }

    public void Resized(in WindowMetrics metrics)
    {
        ui.Post(new UIMessage(this, UIMessageKind.Resized) { Metrics = metrics, MetricsVersion = ++_sentMetrics });
        NeedsFrame = _hasScene;
    }

    public void Input(in InputEvent input)
    {
        if (!input.IsPointer)
        {
            ui.Post(new UIMessage(this, UIMessageKind.Input) { Input = input });
            return;
        }

        _hasPointer = input.Kind is not (InputEventKind.PointerLeft or InputEventKind.PointerCanceled);
        _pointer = input with { Target = _hasPointer ? Scenes.Front.HitTest(input.Position) : 0 };
        ui.Post(new UIMessage(this, UIMessageKind.Input) { Input = _pointer });
    }

    public void CloseRequested() => ui.Post(new UIMessage(this, UIMessageKind.CloseRequested));

    public void Exposed() => NeedsFrame = _hasScene;

    public void DrawNow()
    {
        if (_isDrawing || _platformWindow is null)
        {
            return;
        }

        if (windows.SingleThreadLoop is { } loop)
        {
            loop.Turn();
        }
        else
        {
            var start = Environment.TickCount64;
            while (GetNewestMetrics() < _sentMetrics)
            {
                var rest = s_resizePatience - TimeSpan.FromMilliseconds(Environment.TickCount64 - start);
                if (rest <= TimeSpan.Zero || !_published.WaitOne(rest))
                {
                    break;
                }
            }
        }

        Draw();
    }

    /// <summary>Shows the newest scene when the window does not show it yet.</summary>
    public void Draw()
    {
        if (_platformWindow is not { } platformWindow || _isDrawing)
        {
            return;
        }

        TakeScene();
        if (!NeedsFrame)
        {
            return;
        }

        // The driver can send another event while it shows the frame.
        _isDrawing = true;
        try
        {
            var scene = Scenes.Front;
            var frames = window.Frames;
            frames?.BeginFrame(scene.Number);
            _frame.Clear();
            foreach (ref readonly var node in scene.Nodes)
            {
                _frame.Draw(node.Segment.Recorder, Matrix3x2F64.CreateTranslation(node.Offset.X, node.Offset.Y));
            }

            // An event during the call can ask for another frame, so the result must not replace what the event has set.
            NeedsFrame = false;
            frames?.BeginPresent();
            var result = platformWindow.Present(_frame, scene.Background);
            frames?.EndFrame(isShown: result == PresentResult.Shown);
            NeedsFrame |= result == PresentResult.Again;
        }
        finally
        {
            _isDrawing = false;
        }
    }

    private long GetNewestMetrics()
    {
        TakeScene();
        return Scenes.Front.MetricsVersion;
    }

    private void TakeScene()
    {
        if (!Scenes.TryTake())
        {
            return;
        }

        _hasScene = true;
        NeedsFrame = true;
        if (_hasPointer && Scenes.Front.HitTest(_pointer.Position) is var target && target != _pointer.Target)
        {
            _pointer = _pointer with { Kind = InputEventKind.PointerMoved, Button = PointerButton.None, Target = target };
            ui.Post(new UIMessage(this, UIMessageKind.Input) { Input = _pointer });
        }
    }
}
