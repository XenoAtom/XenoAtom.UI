// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>What can be done with a visual without a pointer and without a key.</summary>
[Flags]
public enum SemanticActions
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Give it the keyboard.</summary>
    Focus = 1,

    /// <summary>Press it.</summary>
    Press = 2,
}
