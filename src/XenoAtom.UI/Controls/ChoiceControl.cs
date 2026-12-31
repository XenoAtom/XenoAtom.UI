// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What the controls with one choice out of several have in common: <see cref="SegmentedControl"/> and <see cref="Select"/>.</summary>
public abstract partial class ChoiceControl : Control, ICanBeEmpty
{
    // Whether somebody has chosen something. Only then the value outlives a hot reload: else it is the one of the new code.
    private bool _isUsed;

    private protected ChoiceControl()
    {
    }

    /// <summary>Gets the index of the choice that the control has now, or -1 when its value is none of them.</summary>
    public abstract int ChosenIndex { get; }

    bool ICanBeEmpty.HasNoValue => ChosenIndex < 0;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is ChoiceControl { _isUsed: true } control)
        {
            _isUsed = true;
            TakeValue(control);
        }
    }

    /// <summary>Does what somebody does who chooses. Nothing happens when the control has this value already.</summary>
    internal void Choose(int index)
    {
        if (!HasValue(index))
        {
            _isUsed = true;
            TakeChoice(index);
        }
    }

    /// <summary>Gets <see cref="ChosenIndex"/>, and nobody hears of a change.</summary>
    internal int GetChosenIndex()
    {
        using var untracked = Run.Untracked();
        return ChosenIndex;
    }

    /// <summary>Gets whether the control has the value of a choice, and nobody hears of a change. Two choices can have the same value.</summary>
    private protected abstract bool HasValue(int index);

    /// <summary>Sets the value to a choice, unless only the app can, and tells the app which one it is.</summary>
    private protected abstract void TakeChoice(int index);

    /// <summary>Takes over the value of the control that was here before hot reload.</summary>
    private protected abstract void TakeValue(ChoiceControl old);
}
