// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>Says what a visual is. <see cref="Visual.Describe"/> fills it.</summary>
public struct Semantics
{
    /// <summary>Gets or sets what the visual is.</summary>
    public Role Role { get; set; }

    /// <summary>
    /// Gets or sets its name. <see cref="Visual.Name"/> comes first. Without any name it is the one of <see cref="LabeledBy"/>, and for a control such
    /// as a button the text in it.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>Gets or sets its value as text, such as the text in a field.</summary>
    public string? Value { get; set; }

    /// <summary>
    /// Gets or sets which part of its text <see cref="Value"/> is, or <see langword="null"/> when it is all of it. A visual that tells only a part does not have
    /// <see cref="SemanticActions.SetValue"/>: who writes back what they have read would delete the rest.
    /// </summary>
    public SemanticValuePart? ValuePart { get; set; }

    /// <summary>Gets or sets its number and the range of it, or <see langword="null"/>.</summary>
    public SemanticRange? Range { get; set; }

    /// <summary>Gets or sets whether it is on.</summary>
    public SemanticToggle Toggle { get; set; }

    /// <summary>Gets or sets the part of <see cref="Value"/> that is selected, or <see langword="null"/>.</summary>
    public SemanticSelection? Selection { get; set; }

    /// <summary>Gets or sets its place in a list, or <see langword="null"/>.</summary>
    public SemanticPosition? Position { get; set; }

    /// <summary>Gets or sets how deep an item of a tree is in others, or <see langword="null"/>. It is 0 for those that are in no other one.</summary>
    public int? Level { get; set; }

    /// <summary>Gets or sets how many items it has, also those without a visual, or <see langword="null"/> when it is not a list.</summary>
    public int? ItemCount { get; set; }

    /// <summary>
    /// Gets or sets the row to which the keys have gone in a list that has the keyboard itself, or <see langword="null"/>. A screen reader tells it as if it had the keyboard.
    /// </summary>
    public Visual? ActiveItem { get; set; }

    /// <summary>Gets or sets what helps to use it, or <see langword="null"/>.</summary>
    public string? Help { get; set; }

    /// <summary>Gets or sets what is wrong with its value, or <see langword="null"/>. With a text here the framework adds <see cref="SemanticStates.Invalid"/>.</summary>
    public string? Error { get; set; }

    /// <summary>Gets or sets the visual that is its label, or <see langword="null"/>.</summary>
    public Visual? LabeledBy { get; set; }

    /// <summary>
    /// Gets or sets whether nobody may read it, such as a password. Then only the number of characters of <see cref="Value"/> is told, and nothing of
    /// what is in the visual.
    /// </summary>
    public bool IsSecret { get; set; }

    /// <summary>Gets or sets its states. The framework adds <see cref="SemanticStates.Disabled"/> and <see cref="SemanticStates.Focused"/>.</summary>
    public SemanticStates States { get; set; }

    /// <summary>Gets or sets what can be done with it. The framework adds <see cref="SemanticActions.Focus"/>.</summary>
    public SemanticActions Actions { get; set; }
}
