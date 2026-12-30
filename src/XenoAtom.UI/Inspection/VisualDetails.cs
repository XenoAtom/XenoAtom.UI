// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Inspection;

/// <summary>What a developer asks about one visual: where it is, whether it can be used, why it looks like this, and what it has.</summary>
public sealed record VisualDetails
{
    /// <summary>Gets the visual as in the visual tree.</summary>
    public required UINode Node { get; init; }

    /// <summary>Gets the name of the type with its namespace.</summary>
    public required string FullType { get; init; }

    /// <summary>Gets the size that it wants, with its margin: the answer with which it got its place.</summary>
    public required SizeHints Hints { get; init; }

    /// <summary>Gets the space around it.</summary>
    public required InsetsF64 Margin { get; init; }

    /// <summary>Gets the part of <see cref="UINode.Bounds"/> that can be seen. It is empty when there is none.</summary>
    public required RectF64 VisibleBounds { get; init; }

    /// <summary>
    /// Gets the topmost popup or dialog that lies over the part that can be seen, or none. A dialog counts everywhere, because nothing behind it can be used.
    /// </summary>
    public required NodeRef CoveredBy { get; init; }

    /// <summary>Gets whether neither it nor a visual around it is turned off. A dialog can still be in the way, see <see cref="CoveredBy"/>.</summary>
    public bool IsEffectivelyEnabled => DisabledBy.IsNone;

    /// <summary>Gets the nearest visual with <see cref="Visual.IsEnabled"/> <see langword="false"/>: this one or one around it, or none.</summary>
    public required NodeRef DisabledBy { get; init; }

    /// <summary>Gets the name of the type that draws it, or <see langword="null"/> when it draws itself.</summary>
    public required string? Renderer { get; init; }

    /// <summary>Gets the name of the theme.</summary>
    public required string Theme { get; init; }

    /// <summary>Gets the themes, skins, renderers and styles that somebody has set around it. The nearest one comes first, and wins.</summary>
    public required ImmutableArray<StyleSource> Styles { get; init; }

    /// <summary>Gets the color of each role here.</summary>
    public required ImmutableArray<RoleColor> Colors { get; init; }

    /// <summary>Gets its public properties. A secret has none.</summary>
    public required ImmutableArray<PropertyDetails> Properties { get; init; }

    /// <summary>Gets the root of the group with which it is recorded: when one visual of a group changes, all of them are recorded again.</summary>
    public required NodeRef Group { get; init; }

    /// <summary>
    /// Gets what its layout has read, and what its group has read while it was recorded. A change of one of these values wakes the run. A secret has none.
    /// </summary>
    public required ImmutableArray<RunReads> Reads { get; init; }
}
