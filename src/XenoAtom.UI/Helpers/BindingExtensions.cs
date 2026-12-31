// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive.Inspection;

namespace XenoAtom.UI;

/// <summary>What a control asks about its properties when a person changes one of them.</summary>
/// <example><code>
/// public sealed partial class Pin : Pressable
/// {
///     [Bindable]
///     public partial bool IsOn { get; set; }
///
///     protected override ControlRenderer GetRenderer(Skin skin) => throw new NotImplementedException();
///
///     protected override void OnPress() => Bind.IsOn.SetByUser(!IsOn);
/// }
/// </code></example>
public static class BindingExtensions
{
    /// <summary>Gets whether a person can change a property. They cannot while it follows a function or another value that can only be read, and a write would throw.</summary>
    /// <param name="property">The property.</param>
    /// <returns>Whether a write goes somewhere: into the property itself, or into the value that it follows.</returns>
    /// <exception cref="ArgumentException"><paramref name="property"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public static bool CanBeWritten(this Binding property)
    {
        using var untracked = Run.Untracked();
        return ReactiveInspector.GetOrigin(property).Kind is ValueOriginKind.Own or ValueOriginKind.Writable or ValueOriginKind.Override;
    }

    /// <inheritdoc cref="CanBeWritten(Binding)"/>
    /// <typeparam name="T">The type of the property.</typeparam>
    public static bool CanBeWritten<T>(this Binding<T> property) => CanBeWritten((Binding)property);

    /// <summary>Writes what a person has changed. While the property follows a function it stays as it is.</summary>
    /// <param name="property">The property.</param>
    /// <param name="value">The new value.</param>
    /// <typeparam name="T">The type of the property.</typeparam>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the current run cannot change it.</exception>
    public static void SetByUser<T>(this Binding<T> property, T value)
    {
        if (!property.IsBound || property.CanBeWritten())
        {
            property.SetValue(value);
        }
    }
}
