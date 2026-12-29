// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.Collections;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Hosting;

/// <summary>
/// The work of the UI thread: what was posted, events, and then one frame for all changes. It waits until there is one of them.
/// </summary>
internal sealed class UILoop(WindowLoop windows, Func<Window> create) : DispatcherHost, IDisposable
{
    private readonly AutoResetEvent _signal = new(false);
    private readonly Lock _lock = new();
    private UnsafeList<UIMessage> _messages = new();
    private UnsafeList<UIMessage> _handled = new();
    private int _next;
    private Application? _application;
    private bool _isFrameRequested;
    private bool _hasRun;
    private bool _isDone;
    private volatile bool _isShutdownRequested;
    private volatile ExceptionDispatchInfo? _failure;

    /// <summary>Gets whether the application has ended.</summary>
    public bool IsDone => _isDone;

    /// <summary>Gives an event to the UI thread.</summary>
    public void Post(in UIMessage message)
    {
        lock (_lock)
        {
            // Of many moves only the last one counts.
            if (_messages.Count > 0)
            {
                ref var last = ref _messages.UnsafeGetRefAt(_messages.Count - 1);
                if (message.Kind == last.Kind && ReferenceEquals(message.View, last.View) && (message.Kind == UIMessageKind.Resized || IsMove(message) && IsMove(last)))
                {
                    last = message;
                    return;
                }
            }

            _messages.Add(message);
        }

        Wake();

        static bool IsMove(in UIMessage message) => message is { Kind: UIMessageKind.Input, Input.Kind: InputEventKind.PointerMoved };
    }

    /// <summary>Makes the turn that runs end with a frame, or the next one.</summary>
    public void RequestFrame() => _isFrameRequested = true;

    /// <summary>Ends the application after this turn.</summary>
    public void End() => _isDone = true;

    /// <summary>Ends the application. Any thread can call it.</summary>
    public void RequestShutdown()
    {
        _isShutdownRequested = true;
        Wake();
    }

    /// <summary>The whole life of the UI thread.</summary>
    public void RunThread()
    {
        try
        {
            Open();
            while (!_isDone)
            {
                Turn();
                if (!_isDone && !HasWork())
                {
                    _signal.WaitOne();
                }
            }
        }
        catch (Exception exception)
        {
            _failure = ExceptionDispatchInfo.Capture(exception);
        }
        finally
        {
            Close();
            windows.End();
        }
    }

    /// <summary>Starts the application on the calling thread, and shows its first window.</summary>
    public void Open()
    {
        Start();
        _application = new Application(this, windows);
        _application.Show(create() ?? throw new InvalidOperationException("The application has created no window."));
    }

    /// <summary>Does what is there to do, without waiting.</summary>
    public void Turn()
    {
        if (_isShutdownRequested && !_isDone)
        {
            _application!.Shutdown();
        }

        Try(static loop => loop._hasRun |= loop.RunPosted());
        RunMessages();
        while (_isFrameRequested && !_isDone)
        {
            _isFrameRequested = false;
            _hasRun = true;
            Try(static loop => loop._application!.Frame());
        }

        if (_hasRun && !_isDone)
        {
            _hasRun = false;
            Try(static loop => loop._application!.EndTurn());
        }
    }

    /// <summary>Ends the application on its thread. What was posted later does not run.</summary>
    public void Close()
    {
        _isDone = true;
        try
        {
            _application?.Release();
        }
        finally
        {
            Stop();
        }
    }

    public void ThrowIfFailed() => _failure?.Throw();

    public void Dispose() => _signal.Dispose();

    protected override void Wake()
    {
        if (windows.SingleThreadLoop is null)
        {
            _signal.Set();
        }
        else
        {
            windows.Platform.Wake();
        }
    }

    private bool HasWork()
    {
        lock (_lock)
        {
            return _messages.Count > 0 || _isFrameRequested;
        }
    }

    private void RunMessages()
    {
        lock (_lock)
        {
            (_handled, _messages) = (_messages, _handled);
        }

        _hasRun |= _handled.Count > 0;
        for (_next = 0; _next < _handled.Count && !_isDone; _next++)
        {
            Try(static loop => loop.Handle(loop._handled[loop._next]));
        }

        _handled.Clear();
    }

    private void Handle(in UIMessage message)
    {
        var window = message.View.Window;
        if (!ReferenceEquals(window.View, message.View))
        {
            // The window was closed meanwhile.
            return;
        }

        switch (message.Kind)
        {
            case UIMessageKind.Input:
                window.Dispatch(message.Input);
                break;
            case UIMessageKind.Resized:
                message.View.MetricsVersion = message.MetricsVersion;
                window.Resize(message.Metrics);
                break;
            case UIMessageKind.CloseRequested:
                window.Close();
                break;
        }
    }

    /// <summary>Runs code of the application. When it fails, the application decides whether it goes on.</summary>
    private void Try(Action<UILoop> action)
    {
        try
        {
            action(this);
        }
        catch (Exception exception) when (_application!.Report(exception))
        {
            // What has not run yet comes in the next turn.
            _hasRun = true;
        }
    }
}
