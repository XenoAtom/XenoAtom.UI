// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>A button of the mouse, a finger or a pen that is down.</summary>
internal struct PointerPress
{
    // How soon the next press has to come so that both are a double click, when the system does not say it.
    private static readonly TimeSpan s_doubleClickTime = TimeSpan.FromMilliseconds(500);

    /// <summary>Gets how long a button stays down for a long press.</summary>
    public static TimeSpan LongTime { get; } = TimeSpan.FromMilliseconds(500);

    private readonly TimeSpan _time;
    private readonly PointerKind _kind;
    private readonly long _id;

    /// <param name="source">The visual under the pointer.</param>
    /// <param name="input">The event.</param>
    /// <param name="last">The press before.</param>
    /// <param name="doubleClickTime">What the system says about double clicks.</param>
    public PointerPress(Visual source, in InputEvent input, in PointerPress last, TimeSpan? doubleClickTime)
    {
        (Source, Position, Button, IsFromProgram) = (source, input.Position, input.Button, input.IsFromProgram);
        (_time, _kind, _id) = (input.Time, input.PointerKind, input.PointerId);
        // A person who presses once after a program has not pressed twice.
        var isNext = last.IsDown && last.IsFromProgram == IsFromProgram && last.Button == Button && last._kind == _kind && _time - last._time <= (doubleClickTime ?? s_doubleClickTime) && !IsFar(last.Position, Position, _kind);
        ClickCount = isNext ? last.ClickCount + 1 : 1;
        Buttons = GetFlag(input.Button);
    }

    /// <summary>Gets or sets whether all have heard of it.</summary>
    public bool HasBegun { get; set; }

    /// <summary>Gets or sets the visual that was pressed, or <see langword="null"/> when nothing will be clicked.</summary>
    public Visual? Source { get; set; }

    public readonly PointerKind Kind => _kind;

    public PointF64 Position { get; }

    public PointerButton Button { get; }

    /// <summary>Gets how many presses have come one after the other, or 0 without a press.</summary>
    public int ClickCount { get; }

    public bool IsFromProgram { get; }

    public bool IsDragging { get; private set; }

    public readonly bool IsDown => ClickCount > 0;

    /// <summary>Gets or sets the buttons that are down and whose press somebody has got. One that has only closed a menu is not among them.</summary>
    public PointerButtons Buttons { get; set; }

    /// <summary>Gets whether an event comes from the same mouse, finger or pen.</summary>
    public readonly bool IsOf(in InputEvent input) => IsDown && (input.PointerKind, input.PointerId) == (_kind, _id);

    public void MoveTo(PointF64 position) => IsDragging |= IsFar(Position, position, _kind);

    public static PointerButtons GetFlag(PointerButton button) => button == PointerButton.None ? PointerButtons.None : (PointerButtons)(1 << ((int)button - 1));

    /// <summary>Gets whether the way is so long that the user wants it.</summary>
    public static bool IsFar(PointF64 from, PointF64 to, PointerKind kind)
    {
        // A finger covers what it touches, and rolls.
        var limit = kind == PointerKind.Touch ? 16 : 4;
        var (x, y) = (to.X - from.X, to.Y - from.Y);
        return x * x + y * y > limit * limit;
    }
}
