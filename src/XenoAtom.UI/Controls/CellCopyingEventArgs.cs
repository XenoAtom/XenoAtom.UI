// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>Says which cells somebody copies. A handler can give the clipboard more forms of them, such as HTML. One that sets <see cref="RoutedEventArgs.IsHandled"/> does all itself, or refuses.</summary>
/// <param name="ranges">The cells.</param>
/// <param name="data">What goes into the clipboard.</param>
public sealed class CellCopyingEventArgs(IReadOnlyList<CellRange> ranges, ClipboardData data) : RoutedEventArgs
{
    private ClipboardData _data = data;

    /// <summary>Gets the cells. Whole rows and columns end at the last cell that is in use.</summary>
    public IReadOnlyList<CellRange> Ranges { get; } = ranges;

    /// <summary>Gets or sets what goes into the clipboard. At first it is a text with a tab between two cells, and a line for each row.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public ClipboardData Data
    {
        get => _data;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _data = value;
        }
    }
}
