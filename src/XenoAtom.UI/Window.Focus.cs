// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

public partial class Window
{
    private Visual? _focused;

    /// <summary>Gets the visual that has the keyboard, or <see langword="null"/>.</summary>
    public Visual? FocusedVisual => _focused;

    /// <summary>
    /// Gets whether a visual shows that it has the keyboard. It does after a key, and not after the pointer was used: then the user knows where it is.
    /// </summary>
    [Bindable]
    public partial bool IsFocusVisible { get; private set; }

    internal bool SetFocus(Visual? visual)
    {
        VerifyAccess();
        if (visual is not null && (!visual.IsFocusable || !visual.IsEffectivelyEnabled || !visual.IsEffectivelyVisible || !ReferenceEquals(visual.Window, this) || visual.IsLeaving || IsBehindModalLayer(visual)))
        {
            return false;
        }

        if (ReferenceEquals(visual, _focused))
        {
            return true;
        }

        var old = _focused;
        _focused = visual;
        try
        {
            if (old is not null)
            {
                old.IsFocused = false;
                old.OnFocusLost();
            }
        }
        finally
        {
            // The visual that has lost the keyboard can have given it to a third one. It can also have failed, and the new one has the keyboard nevertheless.
            if (visual is not null && ReferenceEquals(_focused, visual))
            {
                visual.IsFocused = true;
            }
        }

        return ReferenceEquals(_focused, visual);
    }

    /// <summary>Gives the keyboard to the nearest visual that can have it. When there is none, it stays where it is.</summary>
    private void FocusFrom(Visual? visual)
    {
        // The keyboard stays where it is while the user presses on a popup that cannot have it.
        for (; visual is not null; visual = visual.PlaceParent)
        {
            if (SetFocus(visual))
            {
                return;
            }
        }
    }

    /// <summary>Gives the keyboard to the next visual in the order of the tree.</summary>
    private void MoveFocus(bool isBackwards)
    {
        var root = GetFocusRoot();
        var start = _focused ?? root;
        var visual = start;
        do
        {
            visual = isBackwards ? GetPrevious(visual) : GetNext(visual, root);
            if (SetFocus(visual))
            {
                visual.ScrollIntoView();
                return;
            }
        }
        while (!ReferenceEquals(visual, start));
    }

    private static Visual GetNext(Visual visual, Visual root)
    {
        if (visual.UntrackedChildren is [var first, ..])
        {
            return first;
        }

        for (; visual.PlaceParent is { } parent; visual = parent)
        {
            var siblings = parent.UntrackedChildren;
            var index = siblings.IndexOf(visual) + 1;
            if (index < siblings.Length)
            {
                return siblings[index];
            }
        }

        return root;
    }

    private static Visual GetPrevious(Visual visual)
    {
        if (visual.PlaceParent is { } parent)
        {
            var siblings = parent.UntrackedChildren;
            var index = siblings.IndexOf(visual) - 1;
            if (index < 0)
            {
                return parent;
            }

            visual = siblings[index];
        }

        while (visual.UntrackedChildren is [.., var last])
        {
            visual = last;
        }

        return visual;
    }
}
