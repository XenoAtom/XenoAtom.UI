// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>One choice out of a few, all visible beside each other. <see cref="SegmentedControl{T}"/> has the value.</summary>
/// <remarks>Segments that do not fit into the width go into further rows, so each choice can always be seen.</remarks>
public abstract partial class SegmentedControl : ChoiceControl
{
    // What the last picture shows.
    private int _drawnChoice = -1;
    private SizeF64 _drawnSize;

    private protected SegmentedControl()
    {
    }

    /// <summary>Gets the choices, in their order. One can be disabled.</summary>
    public ReadOnlySpan<Visual> Segments => Children;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSegmentedControl(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.RadioGroup;

        // The control has the keyboard, and a reader says the choice.
        semantics.ActiveItem = ChosenIndex is var chosen and >= 0 && chosen < Children.Length ? Children[chosen] : null;
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Modifiers != KeyModifiers.None)
        {
            return;
        }

        var (chosen, count) = (GetChosenIndex(), Children.Length);
        var (forth, back) = IsRightToLeft ? (Key.Left, Key.Right) : (Key.Right, Key.Left);
        var next = e.Key == forth ? Find(chosen + 1, 1)
            : e.Key == back ? Find(chosen < 0 ? count - 1 : chosen - 1, -1)
            : e.Key == Key.Home ? Find(0, 1)
            : e.Key == Key.End ? Find(count - 1, -1)
            : -1;

        // At its end an arrow goes on to what is beside the control, such as the next button of a bar of tools.
        if (next >= 0 && next != chosen)
        {
            e.IsHandled = true;
            Choose(next);

            // It can be in another row, and the control can be higher than what can be seen of it.
            Children[next].ScrollIntoView();
        }
    }

    /// <summary>Adds a choice at the end.</summary>
    private protected void AddSegment(Visual content) => AddChild(new SegmentButton(this, Children.Length, content));

    /// <summary>
    /// Gets how the mark goes to the chosen segment in the next picture. It glides only to another choice: when the segments have got other places, the old
    /// one can be outside the control.
    /// </summary>
    internal Motion TakeMarkMotion()
    {
        var (choice, size) = (GetChosenIndex(), Bind.Size.Peek());
        var glides = choice != _drawnChoice && size == _drawnSize;
        (_drawnChoice, _drawnSize) = (choice, size);
        return glides ? ControlMotions.Glide : Motion.None;
    }

    /// <summary>Finds the first segment on a way that can be used.</summary>
    private int Find(int index, int step)
    {
        for (; index >= 0 && index < Children.Length; index += step)
        {
            if (Children[index] is { IsEffectivelyEnabled: true, IsEffectivelyVisible: true })
            {
                return index;
            }
        }

        return -1;
    }
}
