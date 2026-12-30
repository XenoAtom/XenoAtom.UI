// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>The text of the color of a <see cref="ColorPanel"/>.</summary>
internal sealed class ColorField : ValueField<ColorPoint>
{
    private readonly ColorPanel _panel;

    public ColorField(ColorPanel panel) => _panel = panel;

    /// <inheritdoc/>
    /// <remarks>Its letters have one width, so that nothing moves in it while a fader does.</remarks>
    internal override bool IsCode => true;

    /// <inheritdoc/>
    private protected override bool CanWriteText => _panel.CanChange;

    /// <inheritdoc/>
    private protected override Binding<ColorPoint> ValueProperty => new(_panel, PointAccessor.Default);

    /// <inheritdoc/>
    private protected override bool TryRead(string text, out ColorPoint value) => _panel.TryRead(text, out value);

    /// <inheritdoc/>
    private protected override string Write(ColorPoint value)
    {
        Span<char> text = stackalloc char[ColorText.MaxLength];
        return new string(text[..ColorText.Write(value.Rgba, text)]);
    }

    /// <inheritdoc/>
    private protected override int WriteShort(ColorPoint value, Span<char> destination) => ColorText.Write(value.Rgba, destination);

    /// <inheritdoc/>
    private protected override string GetInvalidText() => UIStrings.Of(this).InvalidColor;

    /// <inheritdoc/>
    private protected override TextInputKind GetKind() => TextInputKind.Text;

    private sealed class PointAccessor() : BindingAccessor<ColorPoint>("Value", isReadOnly: false, isCorrected: false)
    {
        public static readonly PointAccessor Default = new();

        /// <inheritdoc/>
        public override ColorPoint GetValue(object owner) => ((ColorPanel)owner).Point;

        /// <inheritdoc/>
        public override void SetValue(object owner, ColorPoint value) => ((ColorPanel)owner).Set(value, isWritten: true);
    }
}
