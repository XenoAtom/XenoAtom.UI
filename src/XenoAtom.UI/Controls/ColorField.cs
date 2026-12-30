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
    private ColorTextFormat _shownFormat;

    // Whether the press that has just begun has brought the keyboard.
    private bool _selectsAll;

    public ColorField(ColorPanel panel) => _panel = panel;

    /// <inheritdoc/>
    /// <remarks>Its letters have one width, so that nothing moves in it while a fader does.</remarks>
    internal override bool IsCode => true;

    /// <inheritdoc/>
    private protected override bool CanWriteText => _panel.CanChange;

    /// <inheritdoc/>
    private protected override Binding<ColorPoint> ValueProperty => new(_panel, PointAccessor.Default);

    /// <summary>Writes a color in the place of the whole text, as one change that can be undone.</summary>
    public void Replace(ColorPoint value)
    {
        Change(value);
        EndSteps();
    }

    /// <inheritdoc/>
    internal override void ReadText()
    {
        if (_panel.TextFormat != _shownFormat)
        {
            _shownFormat = _panel.TextFormat;
            ForgetText();
        }

        base.ReadText();
    }

    /// <inheritdoc/>
    /// <remarks>Who comes with a press wants to write or paste another color. A second press goes to a letter.</remarks>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        _selectsAll = e.Button == PointerButton.Left && IsFocused && Window?.HasPressMovedFocus == true;
        base.OnPointerPressed(ref e);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        base.OnPointerReleased(ref e);
        if (_selectsAll && e.Button == PointerButton.Left)
        {
            _selectsAll = false;
            if (Editor.Selection.IsEmpty)
            {
                SelectAll();
            }
        }
    }

    /// <inheritdoc/>
    private protected override bool TryRead(string text, out ColorPoint value) => _panel.TryRead(text, out value);

    /// <inheritdoc/>
    private protected override string Write(ColorPoint value)
    {
        Span<char> text = stackalloc char[ColorText.MaxLength];
        return new string(text[..WriteShort(value, text)]);
    }

    /// <inheritdoc/>
    private protected override int WriteShort(ColorPoint value, Span<char> destination)
        => _panel.TextFormat == ColorTextFormat.Hex ? ColorText.Write(value.Rgba, destination) : ColorText.WriteModel(value, destination);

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
