// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A color of a <see cref="ColorPanel"/> that somebody gets with a press: one of the app, or the one from before. The panel makes it, and <see cref="Skin.GetColorSwatch"/> draws it.</summary>
public sealed class ColorSwatch : Pressable
{
    private readonly ColorPanel _panel;
    private readonly Func<Color> _color;

    internal ColorSwatch(ColorPanel panel, Func<Color> color, bool isBefore)
    {
        (_panel, _color, IsBefore) = (panel, color, isBefore);
        this.Tooltip(GetText);
    }

    /// <summary>Gets the color.</summary>
    public Color Color => _color();

    /// <summary>Gets whether it is the color from before, which stands beside the one of now.</summary>
    public bool IsBefore { get; }

    /// <summary>Gets whether it is the color of now.</summary>
    public bool IsChosen => ((ColorRgba8)Color.FitTo(ColorSpace.EncodedSrgb)).Equals(_panel.Rgba);

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <inheritdoc/>
    protected override void OnPress() => _panel.Take(Color);

    /// <inheritdoc/>
    /// <remarks>It stands in a row, where a pointer that moves would leave a trail.</remarks>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetColorSwatch(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        (semantics.Role, semantics.Name) = (Role.Button, GetText());
        semantics.Actions |= SemanticActions.Press;
        if (!IsBefore && IsChosen)
        {
            semantics.States |= SemanticStates.Selected;
        }
    }

    private string GetText()
    {
        Span<char> text = stackalloc char[ColorText.HexLength];
        var hex = new string(text[..ColorText.Write((ColorRgba8)Color.FitTo(ColorSpace.EncodedSrgb), text)]);
        return IsBefore ? string.Format(null, UIStrings.Of(this).ColorBefore, hex) : hex;
    }
}
