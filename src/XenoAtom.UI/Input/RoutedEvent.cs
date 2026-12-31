// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>
/// The name and the way of an event that goes through the tree of visuals. <see cref="Visual.AddHandler"/> takes it to listen at a visual around the one where it happens.
/// There is one object for each event of a class.
/// </summary>
public abstract class RoutedEvent
{
    private protected RoutedEvent(string name, RoutingStrategy strategy)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        (Name, Strategy) = (name, strategy);
    }

    /// <summary>Gets the name, such as <c>Clicked</c>.</summary>
    public string Name { get; }

    /// <summary>Gets which visuals hear of it.</summary>
    public RoutingStrategy Strategy { get; }

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>An event that goes through the tree of visuals, with the type of its handlers.</summary>
/// <typeparam name="THandler">The type of the handlers.</typeparam>
/// <param name="name">The name, such as <c>Clicked</c>.</param>
/// <param name="strategy">Which visuals hear of it.</param>
/// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
/// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
public sealed class RoutedEvent<THandler>(string name, RoutingStrategy strategy) : RoutedEvent(name, strategy)
    where THandler : Delegate;
