// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>Says which value somebody has chosen.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="value">The value.</param>
public sealed class ChosenEventArgs<T>(T value) : RoutedEventArgs
{
    /// <summary>Gets the value that somebody has chosen. A control whose value follows a function keeps the old one until the app does something.</summary>
    public T Value { get; } = value;
}
