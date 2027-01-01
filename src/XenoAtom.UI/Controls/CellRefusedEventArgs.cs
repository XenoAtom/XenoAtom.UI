// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>Says why a <see cref="CellGrid"/> has not done what somebody wanted. One that sets <see cref="RoutedEventArgs.IsHandled"/> shows it itself, and the grid shows no hint.</summary>
/// <param name="cell">The cell that it is about.</param>
/// <param name="message">The reason.</param>
public sealed class CellRefusedEventArgs(CellAddress cell, string message) : RoutedEventArgs
{
    /// <summary>Gets the cell that it is about.</summary>
    public CellAddress Cell { get; } = cell;

    /// <summary>Gets the reason, as the user reads it.</summary>
    public string Message { get; } = message;
}
