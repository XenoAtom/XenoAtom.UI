// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docking;

/// <summary>Says which tools have an icon in the strips at the edges of a <see cref="DockView"/>.</summary>
public enum DockStripMode
{
    /// <summary>Those that are folded. Without one there is no strip. An icon opens its tool above the others, and it goes when the keyboard leaves it.</summary>
    Folded,

    /// <summary>All tools at the sides. An icon folds the group of its tool, and brings it back into the layout.</summary>
    Always,
}
