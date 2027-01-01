// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Hosting;

/// <summary>What the window thread tells the UI thread. It is a value, so an event of the pointer allocates nothing.</summary>
internal readonly record struct UIMessage(WindowView View, UIMessageKind Kind)
{
    public InputEvent Input { get; init; }

    public TextInputEvent Text { get; init; }

    /// <summary>Gets the <see cref="WindowView.TextSession"/> of <see cref="Text"/>.</summary>
    public int TextSession { get; init; }

    public WindowMetrics Metrics { get; init; }

    public long MetricsVersion { get; init; }

    /// <summary>Gets the number of an input in its window, or 0.</summary>
    public long InputNumber { get; init; }

    /// <summary>Gets whether the window thread waits synchronously for whether this input was used.</summary>
    public bool IsSyncInput { get; init; }

    public WindowState State { get; init; }

    public CloseReason CloseReason { get; init; }

    public TimeSpan Time { get; init; }

    public long SceneNumber { get; init; }

    /// <summary>Gets what comes from another application, as far as the system tells it.</summary>
    public DropContent? Dropped { get; init; }

    /// <summary>Gets what another application has done with what was dragged to it.</summary>
    public DropEffect Effect { get; init; }

    /// <summary>Gets what runs, for an answer and for a tool.</summary>
    public Action? Action { get; init; }
}

internal enum UIMessageKind
{
    Input,
    TextInput,
    Resized,
    StateChanged,
    CloseRequested,
    Tick,
    SceneSeen,
    Answered,
    Scrolled,

    /// <summary>Something from another application is over the window.</summary>
    Drag,

    /// <summary>A drag of the application has gone on as a drag of the system, or that has ended, with <see cref="UIMessage.Effect"/>.</summary>
    DraggedOut,
    DragOutEnded,

    /// <summary>A tool such as the overlay does something. This is no work of the app.</summary>
    Tool,
}
