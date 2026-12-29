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
    /// Gets or sets its name. <see cref="Visual.Name"/> comes first, and without any name it is the text in the visual.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>Gets or sets its value, such as the text in a field.</summary>
    public string? Value { get; set; }

    /// <summary>Gets or sets its states. The framework adds <see cref="SemanticStates.Disabled"/> and <see cref="SemanticStates.Focused"/>.</summary>
    public SemanticStates States { get; set; }

    /// <summary>Gets or sets what can be done with it. The framework adds <see cref="SemanticActions.Focus"/>.</summary>
    public SemanticActions Actions { get; set; }
}
