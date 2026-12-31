// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>How much room controls take: little to have much on one screen, more for a pointer, and the most for fingers. <see cref="Theme.Density"/> has it.</summary>
public enum Density
{
    /// <summary>For much information on one screen: a control is 24 units high.</summary>
    Compact,

    /// <summary>For a pointer: a control is 28 units high.</summary>
    Regular,

    /// <summary>For fingers: a control is 40 units high.</summary>
    Touch,
}
