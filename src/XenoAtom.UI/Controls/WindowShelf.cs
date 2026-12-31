// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Controls;

/// <summary>The windows of a <see cref="WindowArea"/> that the user has put away, as buttons at its lower edge.</summary>
internal sealed class WindowShelf : Visual
{
    private readonly WrapStack _buttons = new() { Spacing = 6, LineSpacing = 6, Padding = new InsetsF64(8) };
    private readonly List<(WindowBorder Border, Button Button)> _shown = [];

    public WindowShelf()
    {
        IsVisible = false;
        AddChild(_buttons);
    }

    /// <summary>Shows one button for each window that is put away.</summary>
    public void Show(List<WindowBorder> borders)
    {
        for (var i = _shown.Count - 1; i >= 0; i--)
        {
            var (border, button) = _shown[i];
            if (!border.IsOnShelf || !borders.Contains(border))
            {
                _shown.RemoveAt(i);
                _buttons.Remove(button);
            }
        }

        foreach (var border in borders)
        {
            if (border.IsOnShelf && !_shown.Exists(shown => ReferenceEquals(shown.Border, border)))
            {
                var button = new Button(new TextBlock { Trimming = TextTrimming.End, Wrapping = TextWrapping.NoWrap }.Text(() => border.ShownWindow.Title)) { MaxWidth = 200 };
                button.Click(border.Restore);
                _shown.Add((border, button));
                _buttons.Add(button);
            }
        }

        IsVisible = _shown.Count > 0;
    }
}
