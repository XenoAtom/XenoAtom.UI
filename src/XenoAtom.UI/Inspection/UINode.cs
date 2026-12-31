// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Inspection;

/// <summary>A visual at the moment of a <see cref="UISnapshot"/>. It is a value without a reference to the visual.</summary>
public readonly record struct UINode
{
    /// <summary>Gets the visual.</summary>
    public NodeRef Target { get; init; }

    /// <summary>Gets the number of the visual.</summary>
    public int Number => Target.Number;

    /// <summary>Gets the number of the node around this one, or 0 for a root of the snapshot.</summary>
    public int Parent { get; init; }

    /// <summary>Gets the name of the type, such as <c>Button</c>.</summary>
    public string Type { get => field ?? ""; init; }

    /// <summary>Gets <see cref="Visual.Id"/>, or <see langword="null"/>.</summary>
    public string? Id { get; init; }

    /// <summary>Gets what it is.</summary>
    public Role Role { get; init; }

    /// <summary>Gets its name, or <see langword="null"/>.</summary>
    public string? Name { get; init; }

    /// <summary>Gets its value, or <see langword="null"/>. A secret has a dot for each character.</summary>
    public string? Value { get; init; }

    /// <summary>Gets which part of its text <see cref="Value"/> is, or <see langword="null"/> when it is all of it. A limit of the snapshot does not count: what it cuts off ends with <c>…</c>.</summary>
    public SemanticValuePart? ValuePart { get; init; }

    /// <summary>Gets its number and the range of it, or <see langword="null"/>.</summary>
    public SemanticRange? Range { get; init; }

    /// <summary>Gets whether it is on.</summary>
    public SemanticToggle Toggle { get; init; }

    /// <summary>Gets the part of its value that is selected, or <see langword="null"/>.</summary>
    public SemanticSelection? Selection { get; init; }

    /// <summary>Gets its place in a list, or <see langword="null"/>.</summary>
    public SemanticPosition? Position { get; init; }

    /// <summary>Gets how deep an item of a tree is in others, or <see langword="null"/>. It is 0 for those that are in no other one.</summary>
    public int? Level { get; init; }

    /// <summary>Gets how many items it has, also those without a visual, or <see langword="null"/> when it is not a list.</summary>
    public int? ItemCount { get; init; }

    /// <summary>Gets the row to which the keys have gone in a list that has the keyboard itself, or none.</summary>
    public NodeRef ActiveItem { get; init; }

    /// <summary>Gets what helps to use it, or <see langword="null"/>.</summary>
    public string? Help { get; init; }

    /// <summary>Gets what is wrong with its value, or <see langword="null"/>.</summary>
    public string? Error { get; init; }

    /// <summary>Gets the visual that is its label, or none.</summary>
    public NodeRef LabeledBy { get; init; }

    /// <summary>Gets whether nobody may read its value.</summary>
    public bool IsSecret { get; init; }

    /// <summary>Gets its states.</summary>
    public SemanticStates States { get; init; }

    /// <summary>Gets what can be done with it.</summary>
    public SemanticActions Actions { get; init; }

    /// <summary>Gets its place in the window.</summary>
    public RectF64 Bounds { get; init; }

    /// <summary>
    /// Gets whether a part of it can be seen: it is in the window, neither it nor what is around it is hidden, and nothing around it cuts it off
    /// completely. What lies on top of it does not count.
    /// </summary>
    public bool IsVisible { get; init; }

    /// <summary>Gets whether the limit of the snapshot has left out something in it.</summary>
    public bool IsCut { get; init; }

    /// <summary>Writes it in one line, as <see cref="UISnapshot.ToString()"/> does.</summary>
    /// <returns>The line.</returns>
    public override string ToString() => SnapshotWriter.Write(this);
}
