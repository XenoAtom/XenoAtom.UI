// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

/// <summary>Something that the user drags is over a visual, or was dropped there. It is valid only during the call.</summary>
public sealed class DropEvent
{
    private PointF64 _position;
    private DropEffect _effect;

    internal DropEvent()
    {
    }

    /// <summary>Gets the visual that has the handler.</summary>
    public Visual Target { get; private set; } = null!;

    /// <summary>Gets the place of the pointer in <see cref="Target"/>.</summary>
    public PointF64 Position => GetPosition(Target);

    /// <summary>Gets the keys that the user holds.</summary>
    public KeyModifiers Modifiers { get; private set; }

    /// <summary>Gets what the source allows.</summary>
    public DropEffect Allowed { get; private set; }

    /// <summary>Gets whether it comes from another application, or from the system.</summary>
    public bool IsFromOutside { get; private set; }

    /// <summary>Gets whether somebody pastes with the keyboard or a menu. Then the user has chosen the <see cref="Effect"/> with Cut or Copy, and there is no pointer.</summary>
    public bool IsPaste { get; private set; }

    /// <summary>
    /// Gets or sets what a drop here does. At first this is what the user wants with the keys, otherwise a move in the application, and a copy from outside. Set
    /// <see cref="DropEffect.None"/> to take nothing: then the target around this one is asked. What is not <see cref="Allowed"/> becomes <see cref="DropEffect.None"/>. After the drop the
    /// source hears of it, so a drop that has failed sets <see cref="DropEffect.None"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The value has more than one effect.</exception>
    public DropEffect Effect
    {
        get => _effect;
        set
        {
            if (BitOperations.PopCount((uint)value) > 1)
            {
                throw new ArgumentException("A drop does one thing.", nameof(value));
            }

            _effect = value & Allowed;
        }
    }

    /// <summary>Gets why nothing can be dropped here, or <see langword="null"/>.</summary>
    internal string? Refusal { get; private set; }

    /// <summary>Gets or sets whether the target has made room for what is dropped, so that the room says where it lands and not <see cref="Mark"/>.</summary>
    internal bool HasRoom { get; set; }

    /// <summary>Takes nothing, as <see cref="DropEffect.None"/> does, and says why. The person reads it beside the pointer when no target around this one takes it. The other handlers of
    /// this visual are not asked then, so a document that was refused does not come as a text.</summary>
    /// <param name="reason">A few words, such as "Only pictures".</param>
    /// <exception cref="ArgumentException"><paramref name="reason"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="reason"/> is <see langword="null"/>.</exception>
    public void Refuse(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        (_effect, Refusal) = (DropEffect.None, reason);
    }

    /// <summary>
    /// Gets or sets the part of <see cref="Target"/> with a line around it, or <see langword="null"/> for all of it. A part without a width or without a height is a single line, such as the one
    /// between two rows where something goes.
    /// </summary>
    public RectF64? Mark { get; set; }

    /// <summary>Gets the place of the pointer in a visual of the same window.</summary>
    /// <param name="visual">The visual.</param>
    /// <returns>The place.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    public PointF64 GetPosition(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        var (origin, point) = (visual.GetPositionInWindow(), visual.ToLayout(_position));
        return new PointF64(point.X - origin.X, point.Y - origin.Y);
    }

    /// <param name="target">The visual with the handler.</param>
    /// <param name="position">The place in its window.</param>
    /// <param name="modifiers">The keys.</param>
    /// <param name="allowed">What the source allows.</param>
    /// <param name="isFromOutside">Whether it comes from another application.</param>
    /// <param name="style">Which keys choose the effect.</param>
    internal void Begin(Visual target, PointF64 position, KeyModifiers modifiers, DropEffect allowed, bool isFromOutside, KeyboardStyle style)
    {
        (Target, _position, Modifiers, Allowed, IsFromOutside, Mark, IsPaste) = (target, position, modifiers, allowed, isFromOutside, null, false);
        (Refusal, HasRoom) = (null, false);
        var (copies, moves) = style == KeyboardStyle.Mac
            ? ((modifiers & KeyModifiers.Alt) != 0, (modifiers & KeyModifiers.System) != 0)
            : ((modifiers & KeyModifiers.Control) != 0, (modifiers & KeyModifiers.Shift) != 0);
        var wanted = (copies, moves) switch
        {
            (true, true) => DropEffect.Link,
            (true, false) => DropEffect.Copy,
            (false, true) => DropEffect.Move,
            _ => isFromOutside ? DropEffect.Copy : DropEffect.Move,
        };

        // A key for what the source does not allow changes nothing.
        Effect = (wanted & allowed) != 0 ? wanted
            : (allowed & DropEffect.Copy) != 0 ? DropEffect.Copy
            : (allowed & DropEffect.Move) != 0 ? DropEffect.Move
            : allowed & DropEffect.Link;
    }

    /// <summary>Begins a paste: what was cut or copied goes to a target without the pointer.</summary>
    /// <param name="target">The visual with the handler.</param>
    /// <param name="effect">A move for what was cut, and a copy otherwise. It is <see cref="DropEffect.None"/> when the source does not allow it.</param>
    /// <param name="allowed">What the source allows.</param>
    /// <param name="isFromOutside">Whether it comes from another application.</param>
    internal void BeginPaste(Visual target, DropEffect effect, DropEffect allowed, bool isFromOutside)
    {
        // The place is the middle of the target, for a handler that asks for one.
        var origin = target.GetPositionInWindow();
        var size = target.Bind.Size.Peek();
        (Target, _position, Modifiers, Allowed, IsFromOutside, Mark, IsPaste) = (target, new PointF64(origin.X + size.Width / 2, origin.Y + size.Height / 2), KeyModifiers.None, effect == DropEffect.Move ? allowed : allowed & ~DropEffect.Move, isFromOutside, null, true);
        (Refusal, HasRoom) = (null, false);
        Effect = effect;
    }

    /// <summary>The rows of a list go to another place in it. This is a move also when the source allows none to others.</summary>
    internal void SetMove() => _effect = DropEffect.Move;

    /// <summary>Lets go of the visual.</summary>
    internal void End() => Target = null!;
}
