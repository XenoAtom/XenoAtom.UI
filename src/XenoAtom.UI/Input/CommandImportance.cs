// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>Says which commands come first where there is no room for all of them, such as in a status bar.</summary>
public enum CommandImportance
{
    /// <summary>One of many.</summary>
    Normal,

    /// <summary>Only for those who look for it, such as in a list of all commands.</summary>
    Low,

    /// <summary>One of the few that users need most.</summary>
    High,
}
