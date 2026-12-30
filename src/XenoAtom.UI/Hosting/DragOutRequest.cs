// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>
/// What goes on as a drag of the system when the pointer leaves all windows of the application. Only the drag of the application creates one, so NativeAOT leaves the drag of the system out of an
/// application that drags nothing.
/// </summary>
/// <param name="time">The time of the event of the pointer with which the drag has begun.</param>
internal abstract class DragOutRequest(TimeSpan time)
{
    // The window thread gives it to the system while the application can end the drag, so the first one of the two decides.
    private int _state;

    /// <summary>Gets the time of the event of the pointer with which the drag has begun. A button that changes later ends it, also when the application has not heard of that yet.</summary>
    public TimeSpan Time => time;

    /// <summary>The window thread wants to give it to the system. It is tried once in a drag.</summary>
    /// <returns>Whether it may.</returns>
    public bool TryTake() => Interlocked.CompareExchange(ref _state, State.Taken, State.Waiting) == State.Waiting;

    /// <summary>The system has not taken it, so the drag stays in the application.</summary>
    /// <returns>Whether the application has ended the drag meanwhile, and waits to hear of the end.</returns>
    public bool Refuse() => Interlocked.Exchange(ref _state, State.Refused) == State.Left;

    /// <summary>The application ends the drag.</summary>
    /// <returns>Whether this is its end. Otherwise the system has it already, and tells the end.</returns>
    public bool TryWithdraw()
        => Interlocked.CompareExchange(ref _state, State.Withdrawn, State.Waiting) == State.Waiting || Interlocked.CompareExchange(ref _state, State.Left, State.Taken) != State.Taken;

    /// <summary>Begins the drag of the system, on the window thread.</summary>
    /// <param name="window">The window of the press.</param>
    /// <returns>Whether it has begun.</returns>
    public abstract bool TryStart(IPlatformWindow window);

    private static class State
    {
        public const int Waiting = 0;
        public const int Taken = 1;
        public const int Refused = 2;
        public const int Withdrawn = 3;
        public const int Left = 4;
    }
}

/// <summary>The files and the text of what is dragged.</summary>
internal sealed class ContentDragOut(DropContent content, TimeSpan time) : DragOutRequest(time)
{
    public override bool TryStart(IPlatformWindow window) => window.DragOut(content);
}
