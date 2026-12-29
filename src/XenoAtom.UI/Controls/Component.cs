// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A visual that an app makes from others. Derive from it to give a part of a window a name and properties of its own.</summary>
/// <example>
/// <code>
/// public sealed partial class ServiceRow : Component
/// {
///     [Bindable]
///     public partial string? Title { get; set; }
///
///     protected override Visual Build() => new HStack(
///         new TextBlock(() => Title),
///         new Button("Stop")).Spacing(8);
/// }
/// </code>
/// </example>
/// <remarks>
/// For something that draws itself, derive from <see cref="Visual"/> or <see cref="Control"/>.
/// </remarks>
public abstract class Component : Structure
{
    private bool _isBuilt;

    /// <summary>Initializes a new instance of the <see cref="Component"/> class.</summary>
    protected Component()
    {
    }

    /// <summary>Makes the content. It runs once, when the component comes into a window for the first time.</summary>
    /// <returns>The content.</returns>
    /// <remarks>
    /// The properties of the component are set then. A property that it reads here does not count when it changes later. Read it in a function, as in
    /// <c>new TextBlock(() => Title)</c>, or bind to it.
    /// </remarks>
    protected abstract Visual Build();

    internal sealed override void UpdateContent()
    {
        if (_isBuilt)
        {
            return;
        }

        using var untracked = Run.Untracked();
        SetContent(Build() ?? throw new InvalidOperationException($"{GetType()}.{nameof(Build)} has returned nothing."));
        _isBuilt = true;
    }
}
