// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Testing;

/// <summary>A state of a control in a <see cref="StateSheet"/>.</summary>
/// <param name="Name">What the sheet writes above it.</param>
/// <param name="Set">Brings the control into the state. It gets the application and the control.</param>
public sealed record ControlState(string Name, Action<TestApplication, TestNode> Set)
{
    /// <summary>Gets the control as it is.</summary>
    public static ControlState Normal { get; } = new("Normal", static (_, _) => { });

    /// <summary>Gets the control below the pointer.</summary>
    public static ControlState Hovered { get; } = new("Hovered", static (app, node) => app.MovePointer(node.Bounds.Center));

    /// <summary>Gets the control with the button of the pointer down.</summary>
    public static ControlState Pressed { get; } = new("Pressed", static (app, node) =>
    {
        app.MovePointer(node.Bounds.Center);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = node.Bounds.Center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
    });

    /// <summary>Gets the control to which Tab has come.</summary>
    public static ControlState Focused { get; } = new("Focused", static (app, _) => app.PressKey(Key.Tab));

    /// <summary>Gets the control that cannot be used now.</summary>
    public static ControlState Disabled { get; } = new("Disabled", static (app, node) => app.Inspector.GetVisual(node.Target)!.IsEnabled = false);

    internal static ImmutableArray<ControlState> GetFor(Visual control)
    {
        var states = ImmutableArray.CreateBuilder<ControlState>();
        states.Add(Normal);
        if (control.IsPointerTarget)
        {
            states.AddRange(Hovered, Pressed);
        }

        if (control.IsFocusable)
        {
            states.Add(Focused);
        }

        if (control.IsPointerTarget || control.IsFocusable)
        {
            states.Add(Disabled);
        }

        return states.ToImmutable();
    }
}
