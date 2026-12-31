// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>What is selected in one text. A text has it when somebody can select in this text alone, or has selected in what is around it.</summary>
internal sealed class SelectedText(ISelectableText text, TextSelector selector)
{
    // In the whole text. A text that has changed can be shorter.
    private readonly State<TextRange> _range = new(default);

    /// <summary>Gets or sets who selects in this text alone, or <see langword="null"/> when only a visual around it does.</summary>
    public TextSelector? Own { get; set; }

    /// <summary>Gets or sets who has selected here. While nothing is selected, it is the <see cref="Own"/> one.</summary>
    public TextSelector? Selector { get; set; } = selector;

    /// <summary>Gets or sets when the <see cref="Selector"/> has selected here, as the number of its last look at all texts.</summary>
    public int MarkNumber { get; set; } = -1;

    /// <summary>Gets or sets what is selected. A function that reads it runs again when it changes.</summary>
    public TextRange Range
    {
        get
        {
            var range = _range.Value;
            return text.Shown is { } lines ? new TextRange(lines.FindCharacterStart(range.Start), lines.FindCharacterStart(range.End)) : default;
        }
        set => _range.Value = value;
    }

    /// <summary>Gets whether something is selected, also in a text without lines.</summary>
    public bool HasRange => _range.Value.Length > 0;

    /// <summary>The text leaves its window.</summary>
    public void Leave()
    {
        Own?.End();
        Range = default;
    }

    public void Draw(DrawContext context, TextLines lines, PointF64 position)
    {
        if (Range is { Length: > 0 } range)
        {
            lines.FillRange(context, range, position, Color);
        }
    }

    /// <summary>Gets the color behind what is selected.</summary>
    public ThemeColor Color => Selector?.IsUsed == true ? ThemeColor.AccentSoft : ThemeColor.Choice;
}
