// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Gallery.Looks;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Shell;

/// <summary>One property that the person can change, with the editor that fits its type. It also follows the property when the control changes it.</summary>
/// <param name="Name">The name of the property in C#.</param>
/// <param name="Editor">The editor.</param>
internal sealed record Knob(string Name, Visual Editor)
{
    public static Knob Switch(string name, Binding<bool> property)
        => new(name, Segments.Create(() => property.GetValue(), value => property.SetValue(value), ("false", false), ("true", true)));

    public static Knob Choice<T>(string name, Binding<T> property)
        where T : struct, Enum
        => new(name, Segments.Create(() => property.GetValue(), value => property.SetValue(value), [.. Enum.GetValues<T>().Select(static value => (value.ToString(), value))]));

    public static Knob Choice<T>(string name, Binding<T> property, params (string, T)[] values)
        => new(name, Segments.Create(() => property.GetValue(), value => property.SetValue(value), values));

    public static Knob Text(string name, Binding<string> property) => new(name, new TextBox { Name = name, Width = 200 }.Text(property));

    public static Knob Number(string name, Binding<double> property, double min, double max)
        => new(name, TextBox.For<double>().Name(name).Width(80).Value(property).InvalidText("Use a number.").Validate(
            value => value >= min && value <= max ? null : string.Create(CultureInfo.InvariantCulture, $"Use a number from {min} to {max}.")));

    /// <summary>Something that can only be seen.</summary>
    public static Knob Value(string name, Func<string> read) => new(name, new TextBlock(() => read()).Kind(TextKind.Code).Color(ThemeColor.InkSoft));
}
