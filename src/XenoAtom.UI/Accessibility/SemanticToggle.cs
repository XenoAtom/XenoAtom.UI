// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>Whether something is on.</summary>
public enum SemanticToggle
{
    /// <summary>It cannot be turned on or off.</summary>
    None,

    /// <summary>It is off.</summary>
    Off,

    /// <summary>It is on.</summary>
    On,

    /// <summary>It is on for a part of what it stands for.</summary>
    Mixed,
}
