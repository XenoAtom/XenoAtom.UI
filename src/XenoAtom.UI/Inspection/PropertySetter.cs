// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>Writes a property by its name.</summary>
internal sealed class PropertySetter(string name, string? value) : PropertyVisitor
{
    // With the same name in a base class, the last one counts.
    private Action? _set;

    /// <exception cref="ArgumentException">The visual has no such property.</exception>
    /// <exception cref="FormatException">The text is no value of the property.</exception>
    /// <exception cref="InvalidOperationException">The property cannot be set.</exception>
    public static void Set(Visual visual, string name, string? value)
    {
        var setter = new PropertySetter(name, value);
        visual.VisitProperties(setter);
        if (setter._set is null)
        {
            throw new ArgumentException($"{visual} has no property {name}.", nameof(name));
        }

        setter._set();
    }

    public override void Visit<T>(Binding<T> property, PropertyText<T> text)
    {
        if (property.Accessor.Name == name)
        {
            _set = () => Set(property, text);
        }
    }

    private void Set<T>(Binding<T> property, PropertyText<T> text)
    {
        if (property.IsReadOnly)
        {
            throw new InvalidOperationException($"{property} has no public setter.");
        }

        if (!text.CanParse)
        {
            throw new InvalidOperationException($"{property} has the type {text.TypeName}, which no text can say.");
        }

        if (!text.TryParse(value, out var parsed))
        {
            throw new FormatException(value is null ? $"{property} cannot be null." : $"'{value}' is no {text.TypeName}, as {property} needs it.");
        }

        property.SetValue(parsed);
    }
}
