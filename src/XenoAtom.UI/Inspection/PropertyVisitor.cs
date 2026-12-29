// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>Looks at the properties of a visual, see <see cref="Visual.VisitProperties"/>.</summary>
public abstract class PropertyVisitor
{
    /// <summary>Looks at a property.</summary>
    /// <typeparam name="T">The type of the property.</typeparam>
    /// <param name="property">
    /// The property. <see cref="BindingAccessor.Name"/> of its accessor is the name, and <see cref="Binding{T}.IsReadOnly"/> tells that it has no
    /// public setter.
    /// </param>
    /// <param name="text">The name of the type, and what makes a text of a value and a value of a text.</param>
    /// <remarks>
    /// A class can hide a property of its base class with one of the same name. Then both come here, and the last one is the one that code sees.
    /// </remarks>
    public abstract void Visit<T>(Binding<T> property, PropertyText<T> text);
}
