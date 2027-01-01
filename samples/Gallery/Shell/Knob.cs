// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Shell;

/// <summary>One property that the person can change, with the editor that fits its type. It also follows the property when the control changes it.</summary>
/// <param name="Name">The name of the property in C#.</param>
/// <param name="Editor">The editor.</param>
internal sealed record Knob(string Name, Visual Editor)
{
    /// <summary>What a person reads for a property without a value.</summary>
    public const string NotSet = "Not set";

    public static Knob Switch(string name, Binding<bool> property)
        => new(name, new Switch { Name = name, HorizontalAlignment = HorizontalAlignment.Start }.IsOn(property));

    /// <summary>Takes a property away that the control has, such as a function, and gives it back.</summary>
    public static Knob Switch<T>(string name, Binding<T> property, T none = default!)
        where T : class?
    {
        var given = property.GetValue();
        var button = new Switch { Name = name, IsOn = true, HorizontalAlignment = HorizontalAlignment.Start };
        return new(name, button.OnToggled(_ => property.SetValue(button.IsOn ? given : none)));
    }

    public static Knob Choice<T>(string name, Binding<T> property)
        where T : struct, Enum
        => new(name, new SegmentedControl<T>(property, Enum.GetValues<T>()) { Name = name });

    public static Knob Choice<T>(string name, Binding<T> property, params (string, T)[] values)
        => new(name, new SegmentedControl<T>(property, value => Array.Find(values, choice => EqualityComparer<T>.Default.Equals(choice.Item2, value)).Item1, Array.ConvertAll(values, static choice => choice.Item2)) { Name = name });

    public static Knob Text(string name, Binding<string> property) => new(name, new TextBox { Name = name, Width = 200 }.Text(property));

    public static Knob Number(string name, Binding<double> property, double min, double max)
    {
        var range = new RangeAccessor(property, min, max);
        return new(name, TextBox.For<double>().Name(name).Width(80).Value(range.Binding).InvalidText("Use a number.").Validate(
            value => range.IsInRange(value) ? null : string.Create(CultureInfo.InvariantCulture, $"Use a number from {min} to {max}.")));
    }

    /// <summary>Something that can only be seen.</summary>
    public static Knob Value(string name, Func<string> read) => new(name, new TextBlock(() => read()).Kind(TextKind.Code).Color(ThemeColor.InkSoft));

    /// <inheritdoc cref="Value(string, Func{string})"/>
    public static Knob Value(string name, Func<bool> read) => Value(name, () => read() ? "Yes" : "No");

    /// <summary>The place of an item that can only be seen.</summary>
    public static Knob Index(string name, Func<int> read) => Value(name, () => read() is >= 0 and var index ? $"{index}" : "None");
}
