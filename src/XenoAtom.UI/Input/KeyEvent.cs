// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>A key that goes down or up. It goes from the visual with the focus up to the window, until one has handled it.</summary>
public struct KeyEvent
{
    internal KeyEvent(in InputEvent input)
    {
        Key = input.Key;
        Modifiers = input.Modifiers;
        IsRepeat = input.IsRepeat;
        PhysicalKey = input.PhysicalKey;
        Locks = input.Locks;
        Time = input.Time;
        IsFromProgram = input.IsFromProgram;
    }

    /// <summary>Gets the key by its meaning in the layout of the user.</summary>
    public Key Key { get; }

    /// <summary>Gets the key by its place on the keyboard.</summary>
    public PhysicalKey PhysicalKey { get; }

    /// <summary>Gets the lock keys that are on.</summary>
    public KeyLocks Locks { get; }

    /// <summary>Gets when it happened, on the clock of the application.</summary>
    public TimeSpan Time { get; }

    /// <summary>Gets the modifier keys that are down.</summary>
    public KeyModifiers Modifiers { get; }

    /// <summary>Gets whether the key is held down, and this is not the first event.</summary>
    public bool IsRepeat { get; }

    /// <summary>Gets whether a program sent this, and not a person.</summary>
    public bool IsFromProgram { get; }

    /// <summary>Gets or sets whether a visual has used this. Then the visuals above it do not get it.</summary>
    public bool IsHandled { get; set; }
}
