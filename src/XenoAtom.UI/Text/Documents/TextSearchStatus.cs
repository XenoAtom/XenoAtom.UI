// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>How far an editor is with a <see cref="TextSearch"/>.</summary>
public enum TextSearchStatus
{
    /// <summary>Nobody looks for something.</summary>
    None,

    /// <summary>Another thread looks for the matches. Those in view can be marked already.</summary>
    Running,

    /// <summary>All matches are known. After a change of the text it stays so, and the number of matches follows a moment later.</summary>
    Done,

    /// <summary>The pattern needs more than a second for a line, and the search was ended.</summary>
    TooSlow,
}
