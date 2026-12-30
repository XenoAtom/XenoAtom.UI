// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A button that stays down while something is on, such as bold text. What counts at once and stands in a list of settings is a <see cref="Switch"/>.</summary>
/// <remarks>
/// <code>
/// new ToggleButton("Follow").IsOn(isFollowing)
/// </code>
/// For a <see cref="Input.Command"/> that turns something on and off, use a <see cref="Button"/>.
/// </remarks>
public sealed partial class ToggleButton : Toggleable
{
    /// <summary>Initializes a new instance of the <see cref="ToggleButton"/> class.</summary>
    public ToggleButton()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ToggleButton"/> class.</summary>
    /// <param name="content">What is on it, such as a text. With only an <see cref="Icon"/> it is a square, and needs a <see cref="Visual.Name"/>.</param>
    public ToggleButton(Visual content) => Content = content;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetToggleButton(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.ToggleButton;
    }
}
