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
        var origin = visual.GetPositionInWindow();
        return new PointF64(_position.X - origin.X, _position.Y - origin.Y);
    }

    /// <param name="target">The visual with the handler.</param>
    /// <param name="position">The place in its window.</param>
    /// <param name="modifiers">The keys.</param>
    /// <param name="allowed">What the source allows.</param>
    /// <param name="isFromOutside">Whether it comes from another application.</param>
    /// <param name="style">Which keys choose the effect.</param>
    internal void Begin(Visual target, PointF64 position, KeyModifiers modifiers, DropEffect allowed, bool isFromOutside, KeyboardStyle style)
    {
        (Target, _position, Modifiers, Allowed, IsFromOutside, Mark) = (target, position, modifiers, allowed, isFromOutside, null);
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

    /// <summary>The rows of a list go to another place in it. This is a move also when the source allows none to others.</summary>
    internal void SetMove() => _effect = DropEffect.Move;

    /// <summary>Lets go of the visual.</summary>
    internal void End() => Target = null!;
}
