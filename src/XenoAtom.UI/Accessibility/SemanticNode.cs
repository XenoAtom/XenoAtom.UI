// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace XenoAtom.UI.Accessibility;

/// <summary>
/// A visual as a screen reader or a test sees it. The tree is made when somebody asks for it with <see cref="Window.GetSemanticTree"/>, and says how
/// things were at this moment.
/// </summary>
public sealed class SemanticNode
{
    private SemanticNode(Visual visual, in Semantics semantics, string? name, IReadOnlyList<SemanticNode> children)
    {
        Visual = visual;
        Role = semantics.Role;
        Name = name;
        Value = semantics.Value;
        States = semantics.States;
        Actions = semantics.Actions;
        Children = children;
        var (position, size) = (visual.GetPositionInWindow(), visual.Size);
        Bounds = RectF64.FromSize(position.X, position.Y, size.Width, size.Height);
    }

    /// <summary>Gets the visual that it describes.</summary>
    public Visual Visual { get; }

    /// <summary>Gets what it is.</summary>
    public Role Role { get; }

    /// <summary>Gets its name, or <see langword="null"/>.</summary>
    public string? Name { get; }

    /// <summary>Gets its value, or <see langword="null"/>.</summary>
    public string? Value { get; }

    /// <summary>Gets its states.</summary>
    public SemanticStates States { get; }

    /// <summary>Gets what can be done with it.</summary>
    public SemanticActions Actions { get; }

    /// <summary>Gets its place in the window.</summary>
    public RectF64 Bounds { get; }

    /// <summary>Gets the nodes in it.</summary>
    public IReadOnlyList<SemanticNode> Children { get; }

    /// <summary>Does something with the visual, as it is now.</summary>
    /// <param name="action">One of <see cref="Actions"/>.</param>
    /// <returns>Whether it was done. It is not when the visual has left the window, or cannot be used now.</returns>
    /// <exception cref="ArgumentException">The visual does not have this action.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Perform(SemanticActions action)
    {
        Visual.VerifyAccess();
        if (action == SemanticActions.None || (action & (action - 1)) != 0 || (Actions & action) == 0)
        {
            throw new ArgumentException($"{Visual} does not have the action {action}.", nameof(action));
        }

        if (Visual.Window is null || !Visual.IsEffectivelyEnabled || !Visual.IsEffectivelyVisible)
        {
            return false;
        }

        Visual.OnAction(action);
        return true;
    }

    /// <summary>Writes this node and those in it, one in each line.</summary>
    /// <returns>The lines.</returns>
    public override string ToString()
    {
        var text = new StringBuilder();
        Write(this, 0);
        return text.ToString();

        void Write(SemanticNode node, int depth)
        {
            if (depth > 0)
            {
                text.Append('\n');
            }

            text.Append(' ', depth * 2).Append(node.Role);
            if (node.Name is not null)
            {
                text.Append(" \"").Append(node.Name).Append('"');
            }

            if (node.Value is not null)
            {
                text.Append(" = \"").Append(node.Value).Append('"');
            }

            if (node.States != SemanticStates.None)
            {
                text.Append(" (").Append(node.States).Append(')');
            }

            foreach (var child in node.Children)
            {
                Write(child, depth + 1);
            }
        }
    }

    internal static SemanticNode Create(Window window)
    {
        var nodes = new List<SemanticNode>();
        Add(window, nodes);
        return nodes[0];
    }

    private static void Add(Visual visual, List<SemanticNode> nodes)
    {
        if (!visual.IsVisible)
        {
            return;
        }

        var semantics = default(Semantics);
        visual.Describe(ref semantics);
        if (semantics.Role == Role.None && visual.Name is null)
        {
            AddChildren(visual, nodes);
            return;
        }

        if (semantics.Role == Role.None)
        {
            // Whoever gives a name wants to find it.
            semantics.Role = Role.Group;
        }

        if (!visual.IsEffectivelyEnabled)
        {
            semantics.States |= SemanticStates.Disabled;
        }

        if (visual.IsFocused)
        {
            semantics.States |= SemanticStates.Focused;
        }

        if (visual.IsFocusable)
        {
            semantics.Actions |= SemanticActions.Focus;
        }

        var children = new List<SemanticNode>();
        AddChildren(visual, children);
        var name = visual.Name ?? semantics.Name;
        if (semantics.Role is not (Role.Window or Role.Group or Role.Text))
        {
            // The text in a button is its name, and nothing that is there a second time.
            var texts = children.Where(static node => node.Role == Role.Text).Select(static node => node.Name);
            name ??= string.Join(' ', texts) is { Length: > 0 } text ? text : null;
            children.RemoveAll(static node => node.Role == Role.Text);
        }

        nodes.Add(new SemanticNode(visual, semantics, name, children));
    }

    private static void AddChildren(Visual visual, List<SemanticNode> nodes)
    {
        foreach (var child in visual.UntrackedChildren)
        {
            Add(child, nodes);
        }
    }
}
