// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>A control with one choice out of several: <see cref="SegmentedControl"/>.</summary>
public abstract partial class ChoiceControl : Control
{
    // Whether somebody has chosen something. Only then the value outlives a hot reload: else it is the one of the new code.
    private bool _isUsed;

    private protected ChoiceControl()
    {
    }

    /// <summary>Called when somebody has chosen another value with the pointer, with a key or with a screen reader, and not when the app sets it.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Chosen;

    /// <summary>Gets the index of the choice that the control has now, or -1 when its value is none of them.</summary>
    public abstract int ChosenIndex { get; }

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

    /// <summary>Does what somebody does who chooses. Nothing happens when it is chosen already.</summary>
    internal void Choose(int index)
    {
        if (index != GetChosenIndex())
        {
            _isUsed = true;
            WriteValue(index);
            Raise(ChosenEvent);
        }
    }

    /// <summary>Gets <see cref="ChosenIndex"/>, and nobody hears of a change.</summary>
    internal int GetChosenIndex()
    {
        using var untracked = Run.Untracked();
        return ChosenIndex;
    }

    /// <summary>Sets the value to a choice, unless only the app can.</summary>
    private protected abstract void WriteValue(int index);

    /// <summary>Takes over the value of the control that was here before hot reload.</summary>
    private protected abstract void TakeValue(ChoiceControl old);
}
