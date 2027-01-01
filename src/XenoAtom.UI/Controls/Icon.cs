// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows an icon in the color of the text around it.</summary>
/// <remarks>
/// <code>
/// new HStack(new Icon(Icons.Warning) { Color = ThemeColor.CautionInk }, new TextBlock("The disk is nearly full.")) { Spacing = 6 }
/// </code>
/// The theme decides how large it is: <see cref="ThemeSizes.SmallIcon"/> in a label, such as the one of a button, or beside a caption, and <see cref="ThemeSizes.Icon"/> elsewhere. For
/// another size, set <see cref="Visual.Width"/> and <see cref="Visual.Height"/>.
/// <para>
/// A screen reader says nothing about an icon beside a word. One that stands alone needs a <see cref="Visual.Name"/>, or the button around it does.
/// </para>
/// </remarks>
public sealed partial class Icon : Visual
{
    /// <summary>Initializes a new instance of the <see cref="Icon"/> class.</summary>
    public Icon()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Icon"/> class.</summary>
    /// <param name="data">The shape, or <see langword="null"/> for an empty place.</param>
    public Icon(IconData? data) => Data = data;

    /// <summary>Gets or sets the shape, such as <see cref="Icons.Save"/>. With <see langword="null"/>, its place stays empty.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial IconData? Data { get; set; }

    /// <summary>Gets or sets the color. By default the visual around decides, as for a text.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var side = context.TextKind is TextKind.Label or TextKind.LabelStrong or TextKind.Caption ? context.Sizes.SmallIcon : context.Sizes.Icon;
        return new SizeHints(new SizeF64(side, side));
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (Data is { } data)
        {
            context.Icon(data, context.Bounds, Color);
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        if (Name is not null)
        {
            semantics.Role = Role.Image;
        }
    }
}
