// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>What a window system tells about the pointer and the keyboard. It is only a value, so it can go from one thread to another.</summary>
public readonly record struct InputEvent
{
    /// <summary>Gets what happened.</summary>
    public InputEventKind Kind { get; init; }

    /// <summary>Gets the place of the pointer in the window, in the units of the layout.</summary>
    public PointF64 Position { get; init; }

    /// <summary>Gets the button that went down or up.</summary>
    public PointerButton Button { get; init; }

    /// <summary>Gets the key that went down or up.</summary>
    public Key Key { get; init; }

    /// <summary>Gets the modifier keys that are down.</summary>
    public KeyModifiers Modifiers { get; init; }

    /// <summary>Gets whether the key is held down, and this is not the first event.</summary>
    public bool IsRepeat { get; init; }

    /// <summary>Gets whether a program sent this, and not a person.</summary>
    public bool IsFromProgram { get; init; }

    /// <summary>Gets the number of the visual that is seen at <see cref="Position"/>, or 0.</summary>
    internal int Target { get; init; }

    internal bool IsPointer => Kind is >= InputEventKind.PointerMoved and <= InputEventKind.PointerCanceled;
}
