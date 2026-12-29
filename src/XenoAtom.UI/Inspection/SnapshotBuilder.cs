// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Inspection;

/// <summary>Makes a <see cref="UISnapshot"/> on the UI thread.</summary>
internal sealed class SnapshotBuilder
{
    // The texts that become the name of a button come into the list for a moment. They do not count for the limit.
    private const int RoomForNames = 64;

    private readonly SnapshotTree _tree;
    private readonly int _maxNodes;
    private readonly int _maxTextLength;
    private readonly List<UINode> _nodes = [];
    private readonly HashSet<string> _ids = [];
    private readonly SortedSet<string> _duplicateIds = new(StringComparer.Ordinal);
    private int _omittedVisuals;
    private int _cutTexts;

    private SnapshotBuilder(in SnapshotOptions options)
    {
        _tree = options.Tree;
        _maxNodes = options.MaxNodes == 0 ? SnapshotOptions.DefaultMaxNodes : options.MaxNodes;
        _maxTextLength = options.MaxTextLength == 0 ? SnapshotOptions.DefaultMaxTextLength : options.MaxTextLength;
    }

    /// <summary>Describes visuals and what is in them.</summary>
    /// <param name="roots">Visuals that are in a window. No one is in another one.</param>
    /// <param name="options">The limits.</param>
    public static UISnapshot Create(ReadOnlySpan<Visual> roots, in SnapshotOptions options)
    {
        var builder = new SnapshotBuilder(options);
        var windows = ImmutableArray.CreateBuilder<SnapshotWindow>(roots.Length);
        foreach (var root in roots)
        {
            var window = root.Window!;
            windows.Add(new SnapshotWindow(
                window.GetNodeRef(),
                window.SceneNumber,
                window.Size,
                window.Scale,
                window.IsActive,
                window.FocusedVisual?.GetNodeRef() ?? default));
            builder._ids.Clear();
            builder.Add(root, parent: 0, builder._maxNodes);
        }

        return new UISnapshot(options.Tree, windows.MoveToImmutable(), [.. builder._nodes])
        {
            OmittedVisuals = builder._omittedVisuals,
            CutTexts = builder._cutTexts,
            DuplicateIds = [.. builder._duplicateIds],
        };
    }

    /// <summary>Asks a visual what it is, and adds what the framework knows.</summary>
    public static Semantics Describe(Visual visual)
    {
        var semantics = default(Semantics);
        visual.Describe(ref semantics);
        if (visual.Name is { } name)
        {
            semantics.Name = name;
            if (semantics.Role == Role.None)
            {
                // Whoever gives a name wants to find it.
                semantics.Role = Role.Group;
            }
        }

        if (semantics.Role != Role.None && !visual.IsEffectivelyEnabled)
        {
            semantics.States |= SemanticStates.Disabled;
        }

        if (visual.IsFocused)
        {
            semantics.States |= SemanticStates.Focused;
        }

        if (semantics.Error is not null)
        {
            semantics.States |= SemanticStates.Invalid;
        }

        if (visual.IsFocusable)
        {
            semantics.Actions |= SemanticActions.Focus;
        }

        return semantics;
    }

    /// <summary>Gets whether the text in a visual is its name, and nothing that is there a second time.</summary>
    private static bool IsNamedByContent(Role role) => role is Role.Button or Role.ToggleButton or Role.Link or Role.Heading or Role.Status or Role.CheckBox
        or Role.RadioButton or Role.Switch or Role.ListItem or Role.TreeItem or Role.Cell or Role.ColumnHeader or Role.RowHeader or Role.Tab or Role.MenuItem
        or Role.ComboBox or Role.Tooltip;

    private void Add(Visual visual, int parent, int limit)
    {
        if (_nodes.Count >= limit)
        {
            Omit(visual, parent);
            return;
        }

        if (visual.Id is { } id && !_ids.Add(id))
        {
            _duplicateIds.Add(id);
        }

        var semantics = Describe(visual);
        if (semantics.Role == Role.None && _tree == SnapshotTree.Semantic)
        {
            AddChildren(visual, parent, limit);
            return;
        }

        var index = _nodes.Count;
        var target = visual.GetNodeRef();
        _nodes.Add(CreateNode(visual, target, parent, semantics));
        if (semantics.IsSecret)
        {
            return;
        }

        if (_tree == SnapshotTree.Visual || !IsNamedByContent(semantics.Role))
        {
            AddChildren(visual, target.Number, limit);
            return;
        }

        AddChildren(visual, target.Number, Math.Max(limit, _nodes.Count + RoomForNames));
        var name = TakeTexts(index + 1, target.Number);
        if (_nodes[index].Name is null && name is not null)
        {
            _nodes[index] = _nodes[index] with { Name = Cut(name) };
        }

        Trim(index, limit);
    }

    private void AddChildren(Visual visual, int parent, int limit)
    {
        foreach (var child in visual.UntrackedChildren)
        {
            // Nobody perceives what is not visible, but it is a part of the tree.
            if (child.IsVisible || _tree == SnapshotTree.Visual)
            {
                Add(child, parent, limit);
            }
        }

        // A menu belongs to its button.
        foreach (var layer in visual.Window!.Layers)
        {
            if (ReferenceEquals(layer.Parent, visual))
            {
                Add(layer, parent, limit);
            }
        }
    }

    private UINode CreateNode(Visual visual, NodeRef target, int parent, in Semantics semantics)
    {
        var (position, size) = (visual.GetPositionInWindow(), visual.Size);
        var bounds = RectF64.FromSize(position.X, position.Y, size.Width, size.Height);
        var label = semantics.LabeledBy is { } labeledBy && ReferenceEquals(labeledBy.Window, visual.Window) ? labeledBy : null;
        return new UINode
        {
            Target = target,
            Parent = parent,
            Type = GetTypeName(visual),
            Id = visual.Id,
            Role = semantics.Role,
            Name = Cut(semantics.Name ?? (label is null ? null : Describe(label).Name)),
            Value = semantics is { IsSecret: true, Value: { } secret } ? new string('•', Math.Min(secret.Length, _maxTextLength)) : Cut(semantics.Value),
            Range = semantics.IsSecret ? null : semantics.Range,
            Toggle = semantics.Toggle,
            Selection = semantics.Selection,
            Position = semantics.Position,
            ItemCount = semantics.ItemCount,
            Help = Cut(semantics.Help),
            Error = Cut(semantics.Error),
            LabeledBy = label?.GetNodeRef() ?? default,
            IsSecret = semantics.IsSecret,
            States = semantics.States,
            Actions = semantics.Actions,
            Bounds = bounds,
            IsVisible = CanBeSeen(visual, bounds),
        };
    }

    /// <summary>Gets whether a part of a visual is left when all that is around it has cut something off.</summary>
    private static bool CanBeSeen(Visual visual, RectF64 bounds)
    {
        for (var around = visual; around is not null; around = around.Parent)
        {
            if (!around.IsVisible)
            {
                return false;
            }

            if (around.ClipToBounds || around is Window)
            {
                var (position, size) = (around.GetPositionInWindow(), around.Size);
                bounds = RectF64.Intersect(bounds, RectF64.FromSize(position.X, position.Y, size.Width, size.Height));
            }
        }

        return bounds.Width > 0 && bounds.Height > 0;
    }

    /// <summary>Removes the texts of a visual from the list.</summary>
    /// <returns>The texts, or <see langword="null"/>.</returns>
    private string? TakeTexts(int start, int parent)
    {
        List<string>? texts = null;
        var write = start;
        var isTaken = false;
        for (var read = start; read < _nodes.Count; read++)
        {
            var node = _nodes[read];
            if (node.Parent == parent)
            {
                isTaken = node.Role == Role.Text;
                if (isTaken && !string.IsNullOrEmpty(node.Name))
                {
                    (texts ??= []).Add(node.Name);
                }
            }

            // What is in a text goes with it.
            if (!isTaken)
            {
                _nodes[write++] = node;
            }
        }

        _nodes.RemoveRange(write, _nodes.Count - write);
        return texts is null ? null : string.Join(' ', texts);
    }

    /// <summary>Removes the nodes that had only a place because of a name.</summary>
    private void Trim(int index, int limit)
    {
        var first = Math.Max(index + 1, limit);
        if (_nodes.Count > first)
        {
            _omittedVisuals += _nodes.Count - first;
            _nodes.RemoveRange(first, _nodes.Count - first);
            _nodes[index] = _nodes[index] with { IsCut = true };
        }
    }

    private void Omit(Visual visual, int parent)
    {
        _omittedVisuals += Count(visual);
        for (var i = _nodes.Count - 1; i >= 0; i--)
        {
            if (_nodes[i].Number == parent)
            {
                _nodes[i] = _nodes[i] with { IsCut = true };
                break;
            }
        }

        static int Count(Visual visual)
        {
            var count = 1;
            foreach (var child in visual.UntrackedChildren)
            {
                count += Count(child);
            }

            return count;
        }
    }

    private string? Cut(string? text)
    {
        if (text is null || text.Length <= _maxTextLength)
        {
            return text;
        }

        _cutTexts++;
        var length = char.IsHighSurrogate(text[_maxTextLength - 1]) ? _maxTextLength - 1 : _maxTextLength;
        return string.Concat(text.AsSpan(0, length), "…");
    }

    private static string GetTypeName(Visual visual)
    {
        var name = visual.GetType().Name;
        var end = name.IndexOf('`');
        return end < 0 ? name : name[..end];
    }
}
