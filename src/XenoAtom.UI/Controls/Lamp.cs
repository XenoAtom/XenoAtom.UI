// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A small light with a word beside it that says the state.</summary>
/// <remarks>
/// <code>
/// new Lamp().Text(() => service.StateText).State(() => service.IsRunning ? LampState.Ok : LampState.Off)
/// </code>
/// The color is never alone, because not everybody sees it. When the word is somewhere else, such as in another column, leave out <see cref="Text"/> and give the lamp
/// the word as its <see cref="Visual.Name"/>.
/// </remarks>
public sealed partial class Lamp : Control
{
    private readonly TextBlock _label;

    /// <summary>Initializes a new instance of the <see cref="Lamp"/> class.</summary>
    public Lamp() => AddChild(_label = new TextBlock().Text(() => Text));

    /// <summary>Initializes a new instance of the <see cref="Lamp"/> class.</summary>
    /// <param name="text">The state in a word.</param>
    /// <param name="state">The light.</param>
    public Lamp(string? text, LampState state) : this() => (Text, State) = (text, state);

    /// <summary>Gets or sets the state in a word, such as "Running".</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Text { get; set; }

    /// <summary>Gets or sets the light. By default it is off.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial LampState State { get; set; }

    /// <summary>Gets the visual with the <see cref="Text"/>. A renderer gives it its place and draws it.</summary>
    public Visual Label => _label;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetLamp(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Status;
        if (State == LampState.Busy)
        {
            semantics.States |= SemanticStates.Busy;
        }
    }
}
