// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Controls;

/// <summary>Makes the rows of a <see cref="PropertyGrid"/> from the properties of a visual.</summary>
public static class PropertyList
{
    /// <summary>Gets the public properties of a visual that can be bound, in a group for each class. The class of the visual comes first.</summary>
    /// <param name="visual">The visual.</param>
    /// <returns>The properties. What has a secret, such as a <see cref="PasswordBox"/>, has none.</returns>
    /// <remarks>
    /// No reflection is needed: the generator has written which ones there are. An app that uses this contains the editors of all types. One that makes its rows itself contains only
    /// those that it names.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public static IReadOnlyList<Property> Of(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        visual.VerifyAccess();
        using var untracked = Run.Untracked();
        var semantics = default(Semantics);
        visual.Describe(ref semantics);
        if (semantics.IsSecret)
        {
            return [];
        }

        var reader = new Reader();
        visual.VisitProperties(reader);
        return reader.GetProperties();
    }

    private sealed class Reader : PropertyVisitor
    {
        // A class that writes the method itself does not have to tell its name.
        private readonly List<List<Property>> _types = [[]];
        private string _type = "";

        public override void VisitType(string name)
        {
            _type = name;
            _types.Add([]);
        }

        public override void Visit<T>(Binding<T> property, PropertyText<T> text)
        {
            // One that hides the property of a base class comes later.
            var name = property.Accessor.Name;
            foreach (var type in _types)
            {
                type.RemoveAll(other => other.Name == name);
            }

            _types[^1].Add(Create(property, text, _type));
        }

        public override void VisitDefault<T>(Binding<T> property, PropertyText<T> text)
        {
            foreach (var type in _types)
            {
                if (type.FindIndex(other => other.Name == property.Accessor.Name) is >= 0 and var index)
                {
                    type[index] = Create(property, text, type[index].Group);
                }
            }
        }

        public Property[] GetProperties()
        {
            _types.Reverse();
            return [.. _types.SelectMany(static type => type)];
        }

        private static VisualProperty<T> Create<T>(Binding<T> property, PropertyText<T> text, string? group) => text.TryGetDefault(out var start)
            ? new VisualProperty<T>(property, text) { Group = group, Default = start }
            : new VisualProperty<T>(property, text) { Group = group };
    }
}

/// <summary>A property of a visual, with the editor that fits its type.</summary>
internal sealed class VisualProperty<T>(Binding<T> property, PropertyText<T> text) : Property<T>(property.Accessor.Name, property)
{
    /// <inheritdoc/>
    public override bool IsReadOnly => property.IsReadOnly || !text.CanParse || base.IsReadOnly;

    /// <inheritdoc/>
    internal override Visual CreateEditor()
    {
        if (typeof(T) == typeof(bool))
        {
            return new Switch { HorizontalAlignment = HorizontalAlignment.Start }.IsOn(As<bool>());
        }

        if (typeof(T) == typeof(int))
        {
            return new NumberBox<int>(As<int>());
        }

        if (typeof(T) == typeof(DateOnly))
        {
            return new DatePicker(As<DateOnly>());
        }

        if (typeof(T) == typeof(DateOnly?))
        {
            var date = new DatePicker(As<DateOnly?>()) { IsOptional = true };
            return date.Placeholder(() => UIStrings.Of(date).NotSet);
        }

        if (typeof(T) == typeof(TimeOnly))
        {
            return new TimePicker(As<TimeOnly>());
        }

        if (typeof(T) == typeof(TimeOnly?))
        {
            var time = new TimePicker(As<TimeOnly?>()) { IsOptional = true };
            return time.Placeholder(() => UIStrings.Of(time).NotSet);
        }

        if (typeof(T) == typeof(Color))
        {
            // The control says nowhere whether it wants an alpha.
            return new ColorPicker(As<Color>());
        }

        return text.Names is { } names ? CreateSelect(names) : CreateTextBox();
    }

    /// <inheritdoc/>
    internal override string? GetText(UIStrings strings) => property.GetValue() switch
    {
        Delegate function => FunctionPlace.Describe(function),
        bool isOn => isOn ? strings.Yes : strings.No,
        var value when IsNothing(value) => null,
        var value => text.Format(value),
    };

    private static bool IsNothing(T value) => value is null or double.NaN or float.NaN;

    /// <summary>The type is the same one, but only the caller knows it.</summary>
    private Binding<TOther> As<TOther>() => (Binding<TOther>)(object)property;

    private TextBox<T> CreateTextBox()
    {
        var box = new TextBox<T>(TryRead, Write, property.Peek());
        return box.Placeholder(() => UIStrings.Of(box).NotSet).Value(property);
    }

    private Select<string> CreateSelect(string[] names)
    {
        Select<string> select = null!;
        select = new Select<string>(new Computed<string>(() => text.Format(property.GetValue()) ?? ""), name => typeof(T) != typeof(bool?) ? name : name == bool.TrueString ? UIStrings.Of(select).Yes : UIStrings.Of(select).No, names);
        select.Placeholder(() => UIStrings.Of(select).NotSet);
        select.Chosen += (_, e) =>
        {
            if (text.TryParse(e.Value, out var value))
            {
                property.SetValue(value);
            }
        };
        return select;
    }

    // An empty field is no value, where there can be none.
    private bool TryRead(string input, [MaybeNullWhen(false)] out T value)
        => input.Length == 0
            ? text.TryParse(null, out value) || text.TryParse(typeof(T) == typeof(double) || typeof(T) == typeof(float) ? "NaN" : "", out value)
            : text.TryParse(input, out value);

    private string Write(T value) => IsNothing(value) ? "" : text.Format(value) ?? "";
}
