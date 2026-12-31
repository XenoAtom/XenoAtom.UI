// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>Something that the pointer does. It goes from the visual under the pointer up to the window, until one has handled it.</summary>
public struct PointerEvent
{
    internal PointerEvent(Visual source, in InputEvent input, bool isInside, in PointerPress press)
    {
        Source = source;
        PositionInWindow = input.Position;
        Button = input.Button;
        Modifiers = input.Modifiers;
        IsFromProgram = input.IsFromProgram;
        IsInside = isInside;
        Time = input.Time;
        PointerId = input.PointerId;
        Kind = input.PointerKind;
        Pressure = input.Pressure;
        HeldButtons = input.HeldButtons;
        Scroll = input.Scroll;
        ClickCount = press.ClickCount;
        IsDragging = press.IsDragging;
        PressPositionInWindow = press.IsDown ? press.Position : input.Position;
    }

    /// <summary>Gets the visual under the pointer, or the one that holds the pointer.</summary>
    public Visual Source { get; }

    /// <summary>Gets the place in the window.</summary>
    public PointF64 PositionInWindow { get; }

    /// <summary>Gets the button that has changed.</summary>
    public PointerButton Button { get; }

    /// <summary>Gets all buttons that are down after this event.</summary>
    public PointerButtons HeldButtons { get; }

    /// <summary>Gets how far to scroll.</summary>
    public ScrollDelta Scroll { get; }

    /// <summary>Gets when it happened, on the clock of the application.</summary>
    public TimeSpan Time { get; }

    /// <summary>Gets the number of the pointer. Each finger has another one.</summary>
    public long PointerId { get; }

    /// <summary>Gets what moves the pointer.</summary>
    public PointerKind Kind { get; }

    /// <summary>Gets how strong a finger or a pen presses, from 0 to 1, or 0 when nobody knows.</summary>
    public float Pressure { get; }

    /// <summary>Gets the modifier keys that are down.</summary>
    public KeyModifiers Modifiers { get; }

    /// <summary>Gets whether a program sent this, and not a person.</summary>
    public bool IsFromProgram { get; }

    /// <summary>
    /// Gets whether the pointer is over <see cref="Source"/>. It is not when a visual holds the pointer, and the pointer is somewhere else.
    /// </summary>
    public bool IsInside { get; }

    /// <summary>Gets or sets whether a visual has used this. Then the visuals above it do not get it.</summary>
    public bool IsHandled { get; set; }

    /// <summary>
    /// Gets how often the button was pressed at this place in a short time, with this press: 2 for a double click. It is 0 while no button is down.
    /// </summary>
    public int ClickCount { get; }

    /// <summary>
    /// Gets whether the pointer has moved so far since the press that the user means to drag something. It stays <see langword="true"/> until the button goes up. A hand that
    /// is not steady does not drag, and a finger needs a longer way than the mouse.
    /// </summary>
    public bool IsDragging { get; }

    /// <summary>Gets the place in the window where the button went down, or <see cref="PositionInWindow"/> while none is down.</summary>
    public PointF64 PressPositionInWindow { get; }

    /// <summary>Gets the place in a visual, where the user sees it. A visual that is on its way is not at its place in the layout yet.</summary>
    /// <param name="visual">The visual.</param>
    /// <returns>The place from its upper left corner.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    public readonly PointF64 GetPosition(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        return GetPosition(visual, visual.ToLayout(PositionInWindow));
    }

    /// <summary>
    /// Gets the place in a visual as if it were at its place in the layout. What holds something for the hand counts its way from here: nothing changes then under a hand that rests while the visual
    /// is on its way.
    /// </summary>
    internal readonly PointF64 GetHeldPosition(Visual visual) => GetPosition(visual, PositionInWindow);

    private static PointF64 GetPosition(Visual visual, PointF64 point)
    {
        var origin = visual.GetPositionInWindow();
        return new PointF64(point.X - origin.X, point.Y - origin.Y);
    }
}
