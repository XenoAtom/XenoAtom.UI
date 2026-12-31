// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Gets each public bindable property of a visual with its type, without reflection: the generator writes <see cref="Visual.VisitProperties"/>, which calls it for each one. The tools that
/// show and set properties derive from it, and begin with <see cref="VisitProperties"/>.
/// </summary>
public abstract class PropertyVisitor
{
    /// <summary>Looks at all properties of a visual, also when it is in no window. Those of a visual for a secret come here too: a tool that shows them to others leaves such a visual out.</summary>
    /// <param name="visual">The visual.</param>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void VisitProperties(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        visual.VerifyAccess();
        visual.VisitProperties(this);
    }

    /// <summary>Begins with the properties that a class declares itself. The base class comes first.</summary>
    /// <param name="name">The name of the class, such as <c>TextBox</c>.</param>
    public virtual void VisitType(string name)
    {
    }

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

    /// <summary>Looks at a property of a base class that begins with another value in this class, because the constructor sets it.</summary>
    /// <typeparam name="T">The type of the property.</typeparam>
    /// <param name="property">The property. It was in <see cref="Visit{T}"/> before.</param>
    /// <param name="text">The same as in <see cref="Visit{T}"/>, with the default of this class.</param>
    public virtual void VisitDefault<T>(Binding<T> property, PropertyText<T> text)
    {
    }
}
