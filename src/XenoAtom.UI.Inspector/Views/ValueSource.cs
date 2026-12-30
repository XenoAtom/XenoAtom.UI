// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspector.Views;

/// <summary>Where the value of a property comes from. What a developer has done comes first. All other properties are as each new visual has them.</summary>
/// <param name="Title">The title of the group.</param>
/// <param name="Word">What stands behind a number of them.</param>
/// <param name="Color">The color of a dot.</param>
/// <param name="Ink">The color of a name.</param>
internal sealed record ValueSource(string Title, string Word, ThemeColor Color, ThemeColor Ink)
{
    public static readonly ValueSource Followed = new("Follow a value", "follow a value", ThemeColor.Signal, ThemeColor.SignalInk);
    public static readonly ValueSource Set = new("Set", "set", ThemeColor.Accent, ThemeColor.AccentInk);
    public static readonly ValueSource Default = new("By default", "by default", ThemeColor.InkFaint, ThemeColor.Inherited);
}
