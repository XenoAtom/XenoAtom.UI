// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit;

/// <summary>A node in the words of AccessKit. It is a value, so a test sees what AccessKit gets without its library.</summary>
internal sealed record AccessNode
{
    public required ulong Id { get; init; }

    public required accesskit_role Role { get; init; }

    public ImmutableArray<ulong> Children { get; init; } = [];

    public string? Label { get; init; }

    public string? Value { get; init; }

    public string? Description { get; init; }

    /// <summary>Gets the place in the node around, in units.</summary>
    public RectF64? Bounds { get; init; }

    /// <summary>Gets the pixels in a unit, for the window. Everything in it has units.</summary>
    public double Scale { get; init; } = 1;

    /// <summary>Gets a bit for each action.</summary>
    public uint Actions { get; init; }

    public accesskit_toggled? Toggled { get; init; }

    public bool? IsSelected { get; init; }

    public bool? IsExpanded { get; init; }

    public accesskit_has_popup? Popup { get; init; }

    public accesskit_orientation? Orientation { get; init; }

    public accesskit_live? Live { get; init; }

    public bool IsDisabled { get; init; }

    public bool IsInvalid { get; init; }

    public bool IsRequired { get; init; }

    public bool IsReadOnly { get; init; }

    public bool IsBusy { get; init; }

    public bool IsModal { get; init; }

    public bool ClipsChildren { get; init; }

    public Accessibility.SemanticRange? Range { get; init; }

    public int? PositionInSet { get; init; }

    public int? SizeOfSet { get; init; }

    public int? Level { get; init; }

    public int? RowIndex { get; init; }

    public int? RowCount { get; init; }

    public int? ColumnIndex { get; init; }

    public int? ColumnCount { get; init; }

    /// <summary>Gets the row that has the keyboard for a reader while the list around it has it, or <see langword="null"/>.</summary>
    public ulong? ActiveDescendant { get; init; }

    public accesskit_text_selection? Selection { get; init; }

    /// <summary>Gets the part of the text of a field that this node is, or <see langword="null"/>.</summary>
    public TextRun? Run { get; init; }

    public ulong? NextOnLine { get; init; }

    public ulong? PreviousOnLine { get; init; }

    public bool Has(accesskit_action action) => (Actions & (1u << (int)action)) != 0;
}
