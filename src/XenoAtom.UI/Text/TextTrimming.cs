// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What a text shows that does not fit.</summary>
public enum TextTrimming : byte
{
    /// <summary>A line ends with <c>…</c>.</summary>
    End,

    /// <summary>
    /// The start and the end stay, with <c>…</c> between them, as for a path whose last part says the most. It needs a text of one line. Others end with
    /// <c>…</c>.
    /// </summary>
    Middle,

    /// <summary>Nothing says that there is more. A line that does not wrap goes on beyond the edge.</summary>
    None,
}
