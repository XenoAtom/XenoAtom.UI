// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A thin line between two groups. It is as long as its place.</summary>
/// <remarks>
/// <code>
/// new VStack(sound, new Rule(), network).Spacing(16)
/// </code>
/// </remarks>
public sealed partial class Rule : Control
{
    /// <summary>Initializes a new instance of the <see cref="Rule"/> class.</summary>
    public Rule() => HorizontalAlignment = HorizontalAlignment.Stretch;

    /// <summary>Gets whether the line goes from the top to the bottom, between visuals that stand side by side. By default it goes from the left to the right.</summary>
    public bool IsVertical
    {
        get;
        init
        {
            field = value;
            (HorizontalAlignment, VerticalAlignment) = value ? (HorizontalAlignment.Auto, VerticalAlignment.Stretch) : (HorizontalAlignment.Stretch, VerticalAlignment.Auto);
        }
    }

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetRule(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Separator;
}
