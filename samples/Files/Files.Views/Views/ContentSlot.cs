// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Files.Views;

/// <summary>A visual that is at one of several places, and stays the same one with all that the user has done in it.</summary>
internal sealed class ContentSlot(Visual visual)
{
    private ZStack? _last;

    /// <summary>Takes the visual out of its last place.</summary>
    /// <returns>What holds it at the new one.</returns>
    public Visual Take()
    {
        _last?.Remove(visual);
        return _last = new ZStack(visual);
    }
}
