// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>A visual that a test has found. Its properties say how it is now, and not how it was when it was found.</summary>
public sealed class TestNode
{
    private readonly TestApplication _app;

    internal TestNode(TestApplication app, NodeRef target)
    {
        _app = app;
        Target = target;
        Visual = app.Inspector.GetVisual(target)!;
    }

    /// <summary>Gets the value by which <see cref="TestApplication.Inspector"/> knows the visual.</summary>
    public NodeRef Target { get; }

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    /// <summary>Gets the name.</summary>
    /// <exception cref="InvalidOperationException">The visual is not in the window any more.</exception>
    public string? Name => GetNode().Name;

    /// <summary>Gets the value.</summary>
    /// <exception cref="InvalidOperationException">The visual is not in the window any more.</exception>
    public string? Value => GetNode().Value;

    /// <summary>Gets the states.</summary>
    /// <exception cref="InvalidOperationException">The visual is not in the window any more.</exception>
    public SemanticStates States => GetNode().States;

    /// <summary>Gets the place in the window.</summary>
    /// <exception cref="InvalidOperationException">The visual is not in the window any more.</exception>
    public RectF64 Bounds => GetNode().Bounds;

    /// <summary>Presses it as a screen reader does, without a pointer. <see cref="Click"/> uses the pointer.</summary>
    /// <exception cref="InvalidOperationException">It cannot be used now, or is not in the window any more.</exception>
    /// <exception cref="ArgumentException">It cannot be pressed at all.</exception>
    public void Press() => Perform(SemanticActions.Press);

    /// <summary>Gives it the keyboard.</summary>
    /// <exception cref="InvalidOperationException">It cannot be used now, or is not in the window any more.</exception>
    /// <exception cref="ArgumentException">It never has the keyboard.</exception>
    public void Focus() => Perform(SemanticActions.Focus);

    /// <summary>Moves the pointer to its center.</summary>
    /// <exception cref="InvalidOperationException">The visual is not in the window any more.</exception>
    public void Hover() => _app.MovePointer(Bounds.Center);

    /// <summary>Moves the pointer to its center, presses the left button and lets it go.</summary>
    /// <remarks>When something else lies over the center, that gets the click, as for a user.</remarks>
    /// <exception cref="InvalidOperationException">The visual is not in the window any more.</exception>
    public void Click()
    {
        var center = Bounds.Center;
        _app.MovePointer(center);
        _app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left });
        _app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Left });
    }

    private void Perform(SemanticActions action)
    {
        _ = GetNode();
        if (!_app.Inspector.Perform(Target, action, ActionOrigin.Test))
        {
            throw new InvalidOperationException($"{Visual} cannot be used now.");
        }

        _app.Turn();
    }

    private UINode GetNode() => _app.Window.GetSemanticTree().TryGetNode(Target.Number, out var node) && node.Target == Target
        ? node
        : throw new InvalidOperationException($"{Visual} is not in the window any more.");
}
