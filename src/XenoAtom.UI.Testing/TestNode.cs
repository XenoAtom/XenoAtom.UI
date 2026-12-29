// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Testing;

/// <summary>A visual that a test has found. Its properties say how it is now, and not how it was when it was found.</summary>
public sealed class TestNode
{
    private readonly TestApplication _app;

    internal TestNode(TestApplication app, Visual visual)
    {
        _app = app;
        Visual = visual;
    }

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
        if (!GetNode().Perform(action))
        {
            throw new InvalidOperationException($"{Visual} cannot be used now.");
        }

        _app.Turn();
    }

    private SemanticNode GetNode()
    {
        return Find(_app.Window.GetSemanticTree()) ?? throw new InvalidOperationException($"{Visual} is not in the window any more.");

        SemanticNode? Find(SemanticNode node)
        {
            if (ReferenceEquals(node.Visual, Visual))
            {
                return node;
            }

            foreach (var child in node.Children)
            {
                if (Find(child) is { } found)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
