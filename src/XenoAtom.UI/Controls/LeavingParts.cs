// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>
/// Takes parts out of a control while a frame is made. A part in which somebody works is hidden first: the window takes the keyboard and the pointer away after the frame, which can run code of the
/// app, and the part goes in a later one.
/// </summary>
/// <param name="owner">The control.</param>
/// <param name="remove">Takes a child out of it.</param>
internal sealed class LeavingParts(Visual owner, Func<Visual, bool> remove)
{
    private readonly List<Visual> _parts = [];

    /// <summary>Gets the parts that are still children, and hidden.</summary>
    public List<Visual> Parts => _parts;

    /// <summary>Takes a part out, now or later.</summary>
    public void Add(Visual part)
    {
        if (owner.SystemWindow?.IsUsing(part) == true)
        {
            part.IsVisible = false;
            _parts.Add(part);
        }
        else
        {
            _ = remove(part);
        }
    }

    /// <summary>Takes out those in which nobody works any more.</summary>
    public void Update()
    {
        for (var i = _parts.Count - 1; i >= 0; i--)
        {
            if (owner.SystemWindow?.IsUsing(_parts[i]) != true)
            {
                _ = remove(_parts[i]);
                _parts.RemoveAt(i);
            }
        }
    }
}
