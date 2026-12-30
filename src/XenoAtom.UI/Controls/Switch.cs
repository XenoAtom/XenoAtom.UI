// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Turns something on and off that counts at once. What counts when a form is applied is a <see cref="CheckBox"/>.</summary>
/// <remarks>
/// <code>
/// new Switch("Start with the system").IsOn(settings.Bind.StartsWithSystem)
/// </code>
/// The label stands at the start and the switch at the end, so in a stack the switches stand below each other.
/// </remarks>
public sealed partial class Switch : Toggleable
{
    /// <summary>Initializes a new instance of the <see cref="Switch"/> class. Without a label it needs a <see cref="Visual.Name"/>.</summary>
    public Switch()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Switch"/> class.</summary>
    /// <param name="content">The label. It can be pressed too.</param>
    public Switch(Visual content) => Content = content;

    /// <summary>Initializes a new instance of the <see cref="Switch"/> class.</summary>
    /// <param name="text">The label.</param>
    /// <param name="description">A quiet line below the label that says more.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public Switch(string text, string description) => Content = new DescribedText(text, description);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSwitch(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Switch;
    }
}
