// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.Reactive.Inspection;

namespace XenoAtom.UI.Inspection;

/// <summary>Reads all properties of a visual.</summary>
internal sealed class PropertyReader(SourceReader sources) : PropertyVisitor
{
    private readonly List<PropertyDetails> _properties = [];

    public static ImmutableArray<PropertyDetails> Read(Visual visual, SourceReader sources)
    {
        var reader = new PropertyReader(sources);
        visual.VisitProperties(reader);
        return [.. reader._properties];
    }

    public override void Visit<T>(Binding<T> property, PropertyText<T> text)
    {
        var name = property.Accessor.Name;

        // One that hides the property of a base class comes later.
        _properties.RemoveAll(other => other.Name == name);
        var kind = ReactiveInspector.GetOrigin(property).Kind;
        string? value = null, error = null;
        try
        {
            value = text.Format(property.Peek());
        }
        catch (Exception exception)
        {
            // The function of the app has failed, or reads the property itself. The others can still be told.
            error = $"{exception.GetType().Name}: {exception.Message}";
        }

        var origin = kind == ValueOriginKind.Own ? null : sources.Read(property);
        var hasSetter = !property.IsReadOnly && text.CanParse;
        _properties.Add(new PropertyDetails(
            name,
            text.TypeName,
            origin is { IsSecret: true } ? null : value,
            CanSet: hasSetter && kind is not (ValueOriginKind.Function or ValueOriginKind.ReadOnly),
            property.IsBound)
        {
            CanOverride = hasSetter,
            IsOverridden = kind == ValueOriginKind.Override,
            IsSecret = origin is { IsSecret: true },
            Origin = origin,
            Error = origin is { IsSecret: true } ? null : error,
        });
    }
}
