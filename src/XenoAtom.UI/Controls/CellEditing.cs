// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What a control can say while it is the editor of a cell, in a <see cref="DataGrid{T, TKey}"/> or a <see cref="CellGrid"/>.</summary>
public static class CellEditing
{
    /// <summary>
    /// Gets the event of a control with which somebody has finished, such as with a click on a choice. When the control is the editor of a cell, the grid takes the value and the edit ends.
    /// Elsewhere nobody hears of it.
    /// </summary>
    /// <remarks>
    /// <see cref="Select{T}"/>, <see cref="ComboBox"/>, <see cref="ComboBox{T}"/>, <see cref="DatePicker"/> and <see cref="TimePicker"/> raise it for a choice from their list. A control of your own
    /// does it with <c>Raise(CellEditing.FinishedEvent)</c>, after it has its new value. An event of a control inside the editor ends nothing, because the others in it can still be needed.
    /// </remarks>
    public static RoutedEvent<EventHandler<RoutedEventArgs>> FinishedEvent { get; } = new("Finished", RoutingStrategy.Bubble);
}
