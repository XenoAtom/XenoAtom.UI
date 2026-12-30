// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Phases;

/// <summary>
/// The <see cref="BindableAttribute.Kind"/> of the properties that the phases of the framework read. The tree knows which runs these are, so a visual notifies
/// them itself, and nobody keeps a list of readers for each property of each visual. <c>Visual.Notify.cs</c> says who that is, once for the read and once for
/// the write. The tests run with a check that finds a difference between the two.
/// </summary>
internal static class PropertyKind
{
    /// <summary>The size that a visual wants: its own measuring and the panel around it.</summary>
    public const int Size = 1;

    /// <summary>What a panel uses to share its room: the measuring and the arranging of the panel.</summary>
    public const int Share = 2;

    /// <summary>Where a visual stands in its place: the arranging of the panel.</summary>
    public const int Place = 3;

    /// <summary>Whether a visual is there: all of its phases, and the panel around it.</summary>
    public const int Visibility = 4;

    /// <summary>What only the picture depends on.</summary>
    public const int Picture = 5;

    /// <summary>The place that a visual has got: the picture around it.</summary>
    public const int Position = 6;

    /// <summary>The size that a visual has got: its own arranging and its picture.</summary>
    public const int Bounds = 7;

    /// <summary>The visuals in a visual: all of its phases. For a structure also the panel around it, because it is there only with a content.</summary>
    public const int Children = 8;

    /// <summary>What a visual itself reads to measure and to arrange, such as a text or a spacing.</summary>
    public const int Content = 9;

    /// <summary>The scale of a window: all phases of all visuals in it.</summary>
    public const int Scale = 10;
}
