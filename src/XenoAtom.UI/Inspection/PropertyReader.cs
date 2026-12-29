// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Inspection;

/// <summary>Reads all properties of a visual.</summary>
internal sealed class PropertyReader : PropertyVisitor
{
    private readonly List<PropertyDetails> _properties = [];

    public static ImmutableArray<PropertyDetails> Read(Visual visual)
    {
        var reader = new PropertyReader();
        visual.VisitProperties(reader);
        return [.. reader._properties];
    }

    public override void Visit<T>(Binding<T> property, PropertyText<T> text)
    {
        var name = property.Accessor.Name;

        // One that hides the property of a base class comes later.
        _properties.RemoveAll(other => other.Name == name);
        _properties.Add(new PropertyDetails(name, text.TypeName, text.Format(property.Peek()), !property.IsReadOnly && text.CanParse, property.IsBound));
    }
}
