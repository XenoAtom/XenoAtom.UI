// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What the header of a group looks like. The list says it, because it knows what is below it. One that is more than half as high as the list never stays at the top.</summary>
public enum ListHeaderKind
{
    /// <summary>A quiet surface of its own. It stays at the top while its items are scrolled, and hides what goes on below it.</summary>
    Band,

    /// <summary>Only the text, on a plate that floats. It stays at the top too, so it has the color of this plate behind it.</summary>
    Float,

    /// <summary>Only the text. It scrolls with its items, and nothing is behind it.</summary>
    Plain,

    /// <summary>A line instead of the text, because there is no room for a name. It scrolls with its items.</summary>
    Line,
}
