// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>Files and texts that the user drops from another application.</summary>
/// <remarks>
/// SDL tells what it is only at the drop: one event for each file and for each line of a text, and then one for the end. A drag that leaves the window without a drop has the same end. The drag always is a
/// copy, and SDL has no way to tell the system that a place takes nothing.
/// </remarks>
internal sealed class SdlDrops(SdlPlatform platform)
{
    private readonly List<string> _files = [];
    private readonly List<string> _lines = [];

    // The window over which something is, and the last event of it.
    private SdlWindow? _window;
    private InputEvent _last;

    /// <summary>
    /// Gets or sets the window over which the user has let go of a drag of the application itself. The system tells its end there as if it had left, when the drag allows no copy, because SDL
    /// takes nothing else. It is a drop, and the application knows what it drags.
    /// </summary>
    public SdlWindow? ReleasedOver { get; set; }

    /// <summary>Gets or sets what reads the keys during a drag of the application itself, because the system does not tell SDL of them. Without an answer, SDL knows them.</summary>
    public Func<KeyModifiers?>? ReadModifiers { get; set; }

    /// <summary>The drag of the application has ended.</summary>
    public void EndOwn() => (ReleasedOver, ReadModifiers) = (null, null);

    /// <summary>Lets the system offer the windows of the application for a drop, or not. SDL knows only all windows or none.</summary>
    public static void SetEnabled(bool isEnabled)
    {
        SDL_SetEventEnabled(SDL_EventType.SDL_EVENT_DROP_BEGIN, isEnabled);
        SDL_SetEventEnabled(SDL_EventType.SDL_EVENT_DROP_POSITION, isEnabled);
        SDL_SetEventEnabled(SDL_EventType.SDL_EVENT_DROP_COMPLETE, isEnabled);
        SDL_SetEventEnabled(SDL_EventType.SDL_EVENT_DROP_FILE, isEnabled);
        SDL_SetEventEnabled(SDL_EventType.SDL_EVENT_DROP_TEXT, isEnabled);
    }

    /// <summary>Handles an event of a drop.</summary>
    /// <param name="window">The window, or <see langword="null"/> when it is gone or the system means the whole application.</param>
    /// <param name="e">The event.</param>
    public void Handle(SdlWindow? window, in SDL_DropEvent e)
    {
        if (window is not { TakesDrops: true })
        {
            return;
        }

        switch (e.type)
        {
            case SDL_EventType.SDL_EVENT_DROP_BEGIN:
                Clear();
                break;
            case SDL_EventType.SDL_EVENT_DROP_POSITION:
                Move(window, e);
                break;
            case SDL_EventType.SDL_EVENT_DROP_FILE when GetText(e) is { Length: > 0 } path:
                _files.Add(path);
                break;
            case SDL_EventType.SDL_EVENT_DROP_TEXT when GetText(e) is { } line:
                _lines.Add(line);
                break;
            case SDL_EventType.SDL_EVENT_DROP_COMPLETE:
                Finish(window, e);
                break;
        }
    }

    /// <summary>A window goes away.</summary>
    public void Forget(SdlWindow window)
    {
        if (ReferenceEquals(window, _window))
        {
            Clear();
        }
    }

    private static unsafe string? GetText(in SDL_DropEvent e) => Marshal.PtrToStringUTF8((nint)e.data);

    private void Move(SdlWindow window, in SDL_DropEvent e)
    {
        var isNew = !ReferenceEquals(window, _window);
        var input = Create(isNew ? InputEventKind.DragEntered : InputEventKind.DragMoved, window, e);

        // macOS tells the place again and again while the pointer rests.
        if (isNew || input.Position != _last.Position || input.Modifiers != _last.Modifiers)
        {
            (_window, _last) = (window, input);
            window.Sink.Drag(input, null);
        }
    }

    private void Finish(SdlWindow window, in SDL_DropEvent e)
    {
        var files = _files.Count > 0 ? new FileList(_files) : null;
        var text = _lines.Count > 0 ? string.Join('\n', _lines) : null;
        var hasEntered = ReferenceEquals(window, _window);
        Clear();
        if (files is not null || text is not null)
        {
            window.Sink.Drag(Create(InputEventKind.Dropped, window, e), new DropContent { Files = files, Text = text });
        }
        else if (hasEntered)
        {
            window.Sink.Drag(Create(ReferenceEquals(window, ReleasedOver) ? InputEventKind.Dropped : InputEventKind.DragLeft, window, e), null);
        }
    }

    private InputEvent Create(InputEventKind kind, SdlWindow window, in SDL_DropEvent e)
    {
        var units = window.UnitsPerPoint;
        var modifiers = SDL_GetModState();
        return new InputEvent
        {
            Kind = kind,
            Time = platform.GetTime(e.timestamp),
            Position = new PointF64(e.x * units, e.y * units),
            Modifiers = ReadModifiers?.Invoke() ?? SdlKeys.GetModifiers(modifiers),
            Locks = SdlKeys.GetLocks(modifiers),
        };
    }

    private void Clear()
    {
        _files.Clear();
        _lines.Clear();
        (_window, _last) = (null, default);
    }
}
