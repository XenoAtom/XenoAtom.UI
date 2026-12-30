// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace XenoAtom.UI;

public partial class Visual
{
    // Few visuals have effects, so the others do not even have a field for them.
    private static readonly ConditionalWeakTable<Visual, VisualEffects> s_effects = [];

    private bool _hasEffects;

    // Whether what is directly in this visual glides, comes and goes as a structure wants it: this one, or the one around it.
    private bool _movesChildren;

    /// <summary>
    /// Gets or sets how this visual goes to another place that the layout gives it. By default it is there at once.
    /// </summary>
    /// <remarks>
    /// When the visual becomes larger, it shows more and more of its new picture, so a text never stretches. When it becomes smaller, it is so at once.
    ///
    /// Only the picture takes time. In a <see cref="Controls.ForEach{T, TKey}"/> each row glides too.
    /// <see cref="Position"/> is the new place at once, and the pointer finds the visual where it is seen. When the size of the window changes, the visual
    /// follows without a motion.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public Motion Animation
    {
        get => GetEffects().Animation;
        set
        {
            GetEffects().Animation = value;
            MoveRows();
        }
    }

    /// <summary>
    /// Gets or sets how visible this visual and everything in it is, from 0 to 1. By default 1. It fades as one picture, so its parts do not show through each other. With 0
    /// it is not seen, but it keeps its room and still gets the pointer: see <see cref="IsVisible"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public double Opacity
    {
        get => GetEffects().Opacity;
        set => GetEffects().Opacity = value;
    }

    /// <summary>Gets the effects, or <see langword="null"/> when nobody has asked for them.</summary>
    internal VisualEffects? Effects => _hasEffects && s_effects.TryGetValue(this, out var effects) ? effects : null;

    /// <summary>Gets the effects, and creates them when there are none.</summary>
    internal VisualEffects GetEffects()
    {
        VerifyAccess();
        if (Effects is { } effects)
        {
            return effects;
        }

        effects = new VisualEffects();
        s_effects.Add(this, effects);
        _hasEffects = true;

        // Nobody could read them until now. The visual around says where this one is.
        PlaceParent?.Group?.Invalidate();
        return effects;
    }

    /// <summary>Gets whether this visual is a group of its own in a scene, because it can move or fade.</summary>
    /// <param name="owner">The structure that decides how it comes and goes, or <see langword="null"/>.</param>
    internal bool HasMover(out Visual? owner)
    {
        owner = PlaceParent is { _movesChildren: true } parent ? (parent.HasContentOnly ? parent : parent.Parent) : null;
        return _hasEffects || owner is not null;
    }

    /// <summary>For a list: lets its rows glide too.</summary>
    private protected virtual void MoveRows()
    {
    }

    /// <summary>Says that what is directly in this visual can move.</summary>
    internal void MoveChildren()
    {
        if (!_movesChildren)
        {
            _movesChildren = true;
            Group?.Invalidate();
        }
    }

    /// <summary>Gets where this visual is in the last frame that the user has seen. Something that moves is not at its place in the layout yet.</summary>
    internal RectF64 GetSeenBounds()
    {
        if (Window is not { Motions: { IsEmpty: false } motions })
        {
            return new RectF64(GetPositionInWindow(), Size);
        }

        motions.Refresh();
        var bounds = new RectF64(default, Bind.Size.Peek());
        for (var visual = this; visual is not null; visual = visual.PlaceParent)
        {
            bounds = motions.Find(visual.Number)?.Move(bounds) ?? bounds;
            var position = visual.Bind.Position.Peek();
            bounds = bounds.Offset(new SizeF64(position.X, position.Y));
        }

        return bounds;
    }
}
