// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Accessibility;

/// <summary>What a screen reader, a test or an agent asks a visual to do.</summary>
/// <param name="Action">One action.</param>
/// <param name="Value">
/// The value for <see cref="SemanticActions.SetValue"/>, or the index for <see cref="SemanticActions.GoToItem"/>, otherwise <see langword="null"/>. A value is what a person
/// would type, so a field reads it in its own culture. A <see cref="Slider"/> has no text, and takes a number in the invariant culture.
/// </param>
/// <param name="Origin">Who asks.</param>
public readonly record struct SemanticRequest(SemanticActions Action, string? Value, ActionOrigin Origin)
{
    /// <summary>
    /// Gets the value as a number, or <see langword="null"/> when who asks has given a text. A screen reader gives a number to what has a range. <see cref="Value"/> is then
    /// this number in the invariant culture.
    /// </summary>
    public double? Number { get; init; }
}
