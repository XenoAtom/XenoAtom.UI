// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>Lets the generator write an event of a visual that goes through the tree, and the fluent method for it.</summary>
/// <param name="strategy">Which visuals hear of it.</param>
/// <remarks>
/// <code>
/// public sealed partial class SongCard : Component
/// {
///     [RoutedEvent]
///     public partial event EventHandler&lt;RoutedEventArgs&gt;? Played;
///
///     protected override Visual Build() => new Button("Play").Click(() => Raise(PlayedEvent));
/// }
/// </code>
/// The class gets the field <c>ValueChangedEvent</c> for <see cref="Visual.Raise{TArgs}"/>, and each slider the method <c>OnValueChanged</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Event)]
public sealed class RoutedEventAttribute(RoutingStrategy strategy = RoutingStrategy.Bubble) : Attribute
{
    /// <summary>Gets which visuals hear of the event.</summary>
    public RoutingStrategy Strategy { get; } = strategy;
}
