// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace XenoAtom.UI.Input;

/// <summary>What a window system tells about the pointer and the keyboard. It is only a value, so it can go from one thread to another.</summary>
public readonly record struct InputEvent
{
    /// <summary>Gets what happened.</summary>
    public InputEventKind Kind { get; init; }

    /// <summary>Gets when it happened, on the clock of the application: see <see cref="Hosting.ApplicationInfo.GetTime"/>.</summary>
    public TimeSpan Time { get; init; }

    /// <summary>Gets the place of the pointer in the window, in the units of the layout.</summary>
    public PointF64 Position { get; init; }

    /// <summary>Gets the number of the pointer. Each finger has another one. The mouse has 0.</summary>
    public long PointerId { get; init; }

    /// <summary>Gets what moves the pointer.</summary>
    public PointerKind PointerKind { get; init; }

    /// <summary>Gets how strong a finger or a pen presses, from 0 to 1, or 0 when nobody knows.</summary>
    public float Pressure { get; init; }

    /// <summary>Gets the button that went down or up.</summary>
    public PointerButton Button { get; init; }

    /// <summary>Gets all buttons that are down after this event.</summary>
    public PointerButtons HeldButtons { get; init; }

    /// <summary>Gets how far to scroll.</summary>
    public ScrollDelta Scroll { get; init; }

    /// <summary>Gets the key that went down or up, by its meaning in the layout of the user. Use it for shortcuts.</summary>
    public Key Key { get; init; }

    /// <summary>Gets the key that went down or up, by its place on the keyboard. Use it for a game.</summary>
    public PhysicalKey PhysicalKey { get; init; }

    /// <summary>Gets the modifier keys that are down.</summary>
    public KeyModifiers Modifiers { get; init; }

    /// <summary>Gets the lock keys that are on.</summary>
    public KeyLocks Locks { get; init; }

    /// <summary>Gets whether the key is held down, and this is not the first event.</summary>
    public bool IsRepeat { get; init; }

    /// <summary>
    /// Gets the character that this key writes when no text comes for it, or 0. A window system gives texts only after <see cref="Hosting.IPlatformWindow.SetTextInput"/>.
    /// Somebody who writes at once after the key that moves the keyboard to a field is faster than this call, and their letters come here.
    /// </summary>
    public Rune MissedCharacter { get; init; }

    /// <summary>Gets whether a program sent this, and not a person.</summary>
    public bool IsFromProgram { get; init; }

    /// <summary>
    /// Gets whether a <see cref="InputEventKind.KeyUp"/> comes although the user has not released the key, for example because the window system took it for a shortcut of its own.
    /// The controls take back what the key has begun: a button that is held down with Space goes up and is not clicked.
    /// </summary>
    public bool IsCanceled { get; init; }

    /// <summary>Gets the number of the visual that is seen at <see cref="Position"/>, or 0. For a key, it is the only one that may have the keyboard when it goes down, or 0.</summary>
    internal int Target { get; init; }

    /// <summary>
    /// Gets the number of the window in which <see cref="Target"/> is while the user drags something out of the window of the press, -1 for no window of the application, or 0 for the one that
    /// gets the event.
    /// </summary>
    internal int TargetWindow { get; init; }

    /// <summary>Gets the place in the window with the number <see cref="TargetWindow"/>.</summary>
    internal PointF64 TargetPosition { get; init; }

    internal bool IsPointer => Kind is >= InputEventKind.PointerMoved and <= InputEventKind.PointerCanceled;

    /// <summary>Gets when the first move happened that this one replaces, or <see langword="null"/> when it replaces none. The user has waited since then.</summary>
    internal TimeSpan? FirstTime { get; init; }

    /// <summary>Gets this move in the place of the one before it.</summary>
    internal InputEvent Replace(in InputEvent last) => this with { FirstTime = last.FirstTime ?? last.Time };

    /// <summary>Gets whether this move makes the one before it useless. Each point of a pen counts, because it can draw, and each move of a test or a tool.</summary>
    internal bool Replaces(in InputEvent last)
        => Kind is InputEventKind.PointerMoved or InputEventKind.DragMoved && last.Kind == Kind
            && PointerId == last.PointerId && PointerKind == last.PointerKind && PointerKind != PointerKind.Pen && HeldButtons == last.HeldButtons
            && Modifiers == last.Modifiers && !IsFromProgram && !last.IsFromProgram;
}
