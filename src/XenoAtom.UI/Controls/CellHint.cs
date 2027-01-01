// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Controls;

/// <summary>Says below a cell for a few seconds why something was not done.</summary>
/// <param name="grid">The grid.</param>
internal sealed class CellHint(Visual grid)
{
    private static readonly TimeSpan s_time = TimeSpan.FromSeconds(5);

    private Layer? _layer;
    private UITimer? _timer;

    /// <summary>Shows a message, in the place of the last one.</summary>
    /// <param name="window">The window of the grid.</param>
    /// <param name="message">The message.</param>
    /// <param name="cell">The place of the cell in the grid, or <see langword="null"/> when nobody sees it.</param>
    public void Show(Window window, string message, RectF64? cell)
    {
        Close();
        window.Announce(message, isUrgent: true);
        var size = grid.Bind.Size.Peek();
        var point = cell is { } bounds ? new PointF64(Math.Clamp(bounds.Left, 0, size.Width), Math.Clamp(bounds.Bottom, 0, size.Height)) : default;
        var text = new TextBlock { Text = message, MaxWidth = 320 };
        var plate = new FloatPlate(text) { IsSmall = true, IsHitTestVisible = false, Padding = new InsetsF64(8, 5) };
        Layer.OpenFloat(FloatKind.Tooltip, plate, grid, new FloatPlace(grid, PopupSide.Bottom, new InsetsF64(0, 4)) { Point = point }, isDismissedOutside: false, layer =>
        {
            _layer = layer;
            layer.Closed += _ => _layer = null;
        });
        (_timer ??= new UITimer(s_time, Close)).Start();
    }

    public void Close()
    {
        _timer?.Stop();
        _layer?.Close();
    }
}
