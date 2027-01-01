// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What the <see cref="ItemsView{T, TKey}.ItemFilter"/> does in a tree.</summary>
public enum TreeFilterMode
{
    /// <summary>It counts for each item alone: one that it takes out goes with all that is in it. This is for items that nobody should see, such as hidden folders.</summary>
    Levels,

    /// <summary>
    /// It is a search: what matches is there with the items around it, which are open, and with all that is in it. What was open before is so again after the search. It looks only at items that
    /// are here, and loads none. What comes in pages is not looked at, because the server has to do it.
    /// </summary>
    WithParents,
}
