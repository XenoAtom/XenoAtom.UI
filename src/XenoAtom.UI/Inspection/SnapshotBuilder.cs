// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Inspection;

/// <summary>Makes a <see cref="UISnapshot"/> on the UI thread.</summary>
internal sealed class SnapshotBuilder
{
    // The texts that become the name of a button come into the list for a moment. They do not count for the limit. This many are more than a name has.
    private const int RoomForNames = 1000;

    // What only touches the edge at which it is cut off has a length of 0, or of the last digit of a sum.
    private const double LeastLength = 1e-6;

    private readonly SnapshotTree _tree;
    private readonly int _maxNodes;
    private readonly int _maxTextLength;
    private readonly IReadOnlySet<int>? _open;
    private readonly List<UINode> _nodes = [];
    private readonly HashSet<string> _ids = [];
    private readonly SortedSet<string> _duplicateIds = new(StringComparer.Ordinal);
    private bool _isInSecret;

    // While the name of a visual is collected, the layers of what is in it wait. A tooltip is no part of the name.
    private readonly List<Layer> _waitingLayers = [];
    private bool _isInName;
    private int _omittedVisuals;
    private int _cutTexts;

    // It has the descriptions already, for updates. Then a place is the one at the end of a motion, in the node around.
    private readonly SemanticUpdates? _updates;

    /// <summary>Initializes a new instance of the <see cref="SnapshotBuilder"/> class that makes the tree of a window again and again.</summary>
    public SnapshotBuilder(SemanticUpdates updates) : this(new SnapshotOptions { MaxNodes = int.MaxValue, MaxTextLength = int.MaxValue }) => _updates = updates;

    private SnapshotBuilder(in SnapshotOptions options)
    {
        _tree = options.Tree;
        _maxNodes = options.MaxNodes == 0 ? SnapshotOptions.DefaultMaxNodes : options.MaxNodes;
        _maxTextLength = options.MaxTextLength == 0 ? SnapshotOptions.DefaultMaxTextLength : options.MaxTextLength;
        _open = options.Open;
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
            var window = root.SystemWindow!;
            windows.Add(new SnapshotWindow(
                window.GetNodeRef(),
                window.SceneNumber,
                window.Size,
                window.Scale,
                window.IsActive,
                window.FocusedVisual?.GetNodeRef() ?? default));
            builder._ids.Clear();
            builder._isInSecret = Secrets.Find(root) is { } secret && !ReferenceEquals(secret, root);
            builder.Add(root, parent: 0, builder._maxNodes);
        }

        return new UISnapshot(options.Tree, windows.MoveToImmutable(), [.. builder._nodes])
        {
            OmittedVisuals = builder._omittedVisuals,
            CutTexts = builder._cutTexts,
            DuplicateIds = [.. builder._duplicateIds],
        };
    }

    /// <summary>Describes a window for an update.</summary>
    /// <returns>The nodes, until the next call.</returns>
    public ReadOnlySpan<UINode> Describe(Window window)
    {
        _nodes.Clear();
        _ids.Clear();
        _duplicateIds.Clear();
        Add(window, parent: 0, _maxNodes);
        return CollectionsMarshal.AsSpan(_nodes);
    }

    /// <summary>Asks a visual what it is, and adds what the framework knows.</summary>
    public static Semantics Describe(Visual visual)
    {
        var semantics = default(Semantics);
        visual.Describe(ref semantics);
        if (visual.IsMadeByRenderer && !semantics.IsSecret)
        {
            // It is only a part of the picture of a control, which says itself what it is.
            return default;
        }

        if (visual.Parent is Field label && (ReferenceEquals(visual, label.LabelPart) || ReferenceEquals(visual, label.NotePart)))
        {
            // The control says it. A tool must not see a text that quotes a password, also not in a picture.
            return label.IsSecretPart(visual) ? new Semantics { Role = Role.Group, IsSecret = true } : default;
        }

        AddField(visual, ref semantics);
        if (visual.Name is { } name)
        {
            semantics.Name = name;
            if (semantics.Role == Role.None)
            {
                // Whoever gives a name wants to find it.
                semantics.Role = Role.Group;
            }
        }

        if (semantics.IsSecret)
        {
            if (semantics.Role == Role.None)
            {
                // It needs a node, so that nothing of what is in it becomes a part of the one around it.
                semantics.Role = Role.Group;
            }
            else if (semantics.Role == Role.Text)
            {
                // The name of a text is the text. One that somebody has given is not.
                semantics.Value ??= visual.Name is null ? semantics.Name : null;
                semantics.Name = visual.Name;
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

        // Nobody knows whether the hint of a secret repeats it.
        if (semantics is { Role: not Role.None, IsSecret: false } && visual.Input?.Tooltip?.Text is { } hint && hint != semantics.Name)
        {
            semantics.Help ??= hint;
        }

        if (semantics.Role != Role.None && visual.Input?.Find(Visual.ContextRequestedEvent) is not null)
        {
            semantics.Actions |= SemanticActions.ShowMenu;
        }

        if (semantics.Role != Role.None && IsScrolled(visual))
        {
            semantics.Actions |= SemanticActions.ScrollIntoView;
        }

        return semantics;
    }

    /// <summary>Adds what a field says about its control: to the control, or to the field when it has several controls, or one that is named by the text in it.</summary>
    private static void AddField(Visual visual, ref Semantics semantics)
    {
        if (visual is Field own)
        {
            var control = default(Semantics);
            own.Control?.Describe(ref control);
            if (!(own.Control is { IsEffectivelyVisible: true } && IsOneWithLabel(own.Control, control.Role)) && (own.Label ?? own.Help ?? own.ShownError) is not null)
            {
                (semantics.Role, semantics.Name, semantics.Help, semantics.Error) = (Role.Group, own.Label, Hide(own, own.Help), Hide(own, own.ShownError));
            }
        }
        else if (IsOneWithLabel(visual, semantics.Role) && Field.FindAround(visual) is { } field)
        {
            semantics.Name ??= field.Label;

            // What the field shows comes before an example in the control, and before what the control has found.
            semantics.Help = Hide(field, field.Help) ?? semantics.Help;
            semantics.Error = Hide(field, field.Error) ?? semantics.Error;
        }

        static string? Hide(Field field, string? text) => field.IsQuotingSecret(text) ? "•••" : text;

        // A switch or a lamp without a text of its own has no other name than the label.
        static bool IsOneWithLabel(Visual? control, Role role)
            => role == Role.ComboBox || (role != Role.None && (!IsNamedByContent(role) || control is null || !HasText(control)));

        // A text can come from a function, which only the text itself runs.
        static bool HasLetters(TextBlock label)
        {
            var semantics = default(Semantics);
            label.Describe(ref semantics);
            return !string.IsNullOrEmpty(semantics.Name);
        }

        static bool HasText(Visual around)
        {
            foreach (var child in around.PlacedChildren)
            {
                if (child.IsVisible && (child.Name is not null || (child is TextBlock label && HasLetters(label)) || HasText(child)))
                {
                    return true;
                }
            }

            return false;
        }
    }

    private static bool IsScrolled(Visual visual)
    {
        for (var around = visual; around is not null; around = around.PlaceParent)
        {
            if (around.ScrolledBy is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets what is left of a visual when all that is around it has cut something off. It has no width or no height when nothing is.</summary>
    public static RectF64 GetVisibleBounds(Visual visual) => visual.IsEffectivelyVisible ? GetClippedBounds(visual) : default;

    /// <summary>Gets the same for a visual that the window may still show, although it is hidden since a moment.</summary>
    public static RectF64 GetClippedBounds(Visual visual) => GetClippedBounds(visual, isAtRest: false);

    private static RectF64 GetClippedBounds(Visual visual, bool isAtRest)
    {
        var bounds = GetBounds(visual, isAtRest);

        // A layer is not cut by what is around its owner.
        var isInLayer = false;
        for (var around = visual; around is not null; around = around.Parent)
        {
            if (((around.ClipToBounds || around is Window) && !isInLayer) || ReferenceEquals(around, visual.SystemWindow))
            {
                bounds = RectF64.Intersect(bounds, GetBounds(around, isAtRest));
            }

            if (!isInLayer && around.ScrolledBy is { } scroller)
            {
                bounds = RectF64.Intersect(bounds, GetViewport(around, scroller, isAtRest));
            }

            if (around is Layer { WindowPlace: { } place })
            {
                // It has a window of its own, which can lie beside this one.
                return RectF64.Intersect(bounds, place);
            }

            isInLayer |= around is Layer;
        }

        return bounds;
    }

    /// <summary>Gets the part of the window in which a visual that scrolls can be seen.</summary>
    private static RectF64 GetViewport(Visual scrolled, ScrollLink scroller, bool isAtRest)
    {
        var viewer = GetBounds(scrolled.PlaceParent!, isAtRest);
        return scroller.Viewport.Offset(new SizeF64(viewer.Left, viewer.Top));
    }

    /// <summary>
    /// Finds what lies over a part of the window that shows a visual: a popup, another window of a <see cref="WindowArea"/>, or a dialog, which keeps everything behind it from being used.
    /// </summary>
    /// <returns>The topmost one, or <see langword="null"/>. Visuals of the same layer that are drawn over each other are not looked at.</returns>
    public static Visual? FindOver(Visual visual, RectF64 part)
    {
        var root = visual;
        while (root is not Layer && root.Parent is { } parent)
        {
            root = parent;
        }

        var layers = visual.SystemWindow!.Layers;
        for (var i = layers.Count - 1; i >= 0 && !ReferenceEquals(layers[i], root); i--)
        {
            var layer = layers[i];
            if (layer.IsVisible && layer.Content.IsHitTestVisible && (layer.IsModal || RectF64.Intersect(GetBounds(layer.Content), part) is { Width: > 0, Height: > 0 }))
            {
                return layer;
            }
        }

        // The area nearest to the root has the windows that lie on top.
        Visual? found = null;
        for (var (inside, around) = (visual, visual.Parent); around is not null; (inside, around) = (around, around.Parent))
        {
            if (around is WindowArea { Borders: var borders })
            {
                found = FindIn(borders, inside) ?? found;
            }
            else if (around is Window { Over: WindowArea { Borders: var last } over } && !ReferenceEquals(over, inside))
            {
                // These lie over the whole content.
                found = FindIn(last, inside) ?? found;
            }
        }

        return found;

        Visual? FindIn(List<WindowBorder> borders, Visual inside)
        {
            for (var i = borders.Count - 1; i >= 0 && !ReferenceEquals(borders[i], inside); i--)
            {
                if (borders[i] is { IsEffectivelyVisible: true, IsHitTestVisible: true } border && RectF64.Intersect(GetBounds(border.ShownWindow), part) is { Width: > 0, Height: > 0 })
                {
                    return border.ShownWindow;
                }
            }

            return null;
        }
    }

    /// <summary>Gets the part of the coordinates of a window that is seen in one piece: the window, or a popup that has a window of its own.</summary>
    public static RectF64 GetSurface(Visual visual)
    {
        for (var around = visual; around is not null; around = around.Parent)
        {
            if (around is Layer { WindowPlace: { } place })
            {
                return place;
            }
        }

        return visual.SystemWindow!.Bounds;
    }

    /// <summary>Gets the place of a visual in its window, where the user sees it.</summary>
    public static RectF64 GetBounds(Visual visual) => visual.GetSeenBounds();

    private static RectF64 GetBounds(Visual visual, bool isAtRest) => isAtRest ? new RectF64(visual.GetPositionInWindow(), visual.Bind.Size.Peek()) : visual.GetSeenBounds();

    /// <summary>Gets whether nobody may read a visual.</summary>
    public static bool IsSecret(Visual visual) => Secrets.Find(visual) is not null;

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

        var semantics = Ask(visual);
        if (_isInSecret)
        {
            // Somebody asks for a part of a secret. It is there, and tells nothing.
            semantics = new Semantics { Role = semantics.Role, IsSecret = true, States = semantics.States };
        }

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

        var isClosed = _open?.Contains(target.Number) == false;
        if (_tree == SnapshotTree.Visual || !IsNamedByContent(semantics.Role))
        {
            if (!isClosed)
            {
                AddChildren(visual, target.Number, limit);
            }
            else if (HasNode(visual))
            {
                _nodes[index] = _nodes[index] with { IsCut = true };
            }

            return;
        }

        var isOutermost = !_isInName;
        _isInName = true;
        AddChildren(visual, target.Number, Math.Max(limit, _nodes.Count + RoomForNames));
        var name = TakeTexts(index + 1, target.Number);
        if (_nodes[index].Name is null && name is not null)
        {
            _nodes[index] = _nodes[index] with { Name = Cut(name) };
        }

        if (isClosed)
        {
            // What is in it was only there for the name.
            var isCut = _nodes.Count > index + 1 || (isOutermost && _waitingLayers.Count > 0);
            _nodes.RemoveRange(index + 1, _nodes.Count - index - 1);
            _nodes[index] = _nodes[index] with { IsCut = isCut };
            if (isOutermost)
            {
                _waitingLayers.Clear();
                _isInName = false;
            }

            return;
        }

        Trim(index, limit);
        if (isOutermost)
        {
            _isInName = false;
            for (var i = index + 1; i < _nodes.Count; i++)
            {
                // A text that has not become a part of a name.
                if (_nodes[i].Role == Role.Text)
                {
                    _nodes[i] = _nodes[i] with { Name = Cut(_nodes[i].Name) };
                }
            }

            var layers = _waitingLayers.ToArray();
            _waitingLayers.Clear();
            foreach (var layer in layers)
            {
                Add(layer, target.Number, limit);
            }
        }
    }

    private void AddChildren(Visual visual, int parent, int limit)
    {
        foreach (var child in visual.UntrackedChildren)
        {
            // Nobody perceives what is not visible, and a row in the hand is in its list already. Both are a part of the tree.
            if ((child.IsPresent && !(visual is DragCard card && ReferenceEquals(card.SecondRow, child))) || _tree == SnapshotTree.Visual)
            {
                Add(child, parent, limit);
            }
        }

        // A menu belongs to its button.
        foreach (var layer in visual.SystemWindow!.Layers)
        {
            // One that stands at a secret is left out as what is in the secret.
            if (!ReferenceEquals(layer.Parent, visual) || IsSecret(layer))
            {
                continue;
            }

            if (_isInName)
            {
                _waitingLayers.Add(layer);
            }
            else
            {
                Add(layer, parent, limit);
            }
        }
    }

    /// <summary>Gets whether something in a visual has a node.</summary>
    private bool HasNode(Visual visual)
    {
        foreach (var child in visual.UntrackedChildren)
        {
            if (_tree == SnapshotTree.Visual || (child.IsPresent && (Ask(child).Role != Role.None || HasNode(child))))
            {
                return true;
            }
        }

        foreach (var layer in visual.SystemWindow!.Layers)
        {
            if (ReferenceEquals(layer.Parent, visual) && !IsSecret(layer))
            {
                return true;
            }
        }

        return false;
    }

    private UINode CreateNode(Visual visual, NodeRef target, int parent, in Semantics semantics)
    {
        var label = semantics.LabeledBy is { } labeledBy && ReferenceEquals(labeledBy.SystemWindow, visual.SystemWindow) && !IsSecret(labeledBy) ? labeledBy : null;
        var name = semantics.Name ?? (label is null ? null : Ask(label).Name);
        return new UINode
        {
            Target = target,
            Parent = parent,
            Type = GetTypeName(visual),
            Id = visual.Id,
            Role = semantics.Role,
            // A text that can become a part of a name is cut together with the others.
            Name = _isInName && semantics.Role == Role.Text ? name : Cut(name),
            Value = Cut(semantics is { IsSecret: true, Value: { } secret } ? new string('•', secret.Length) : semantics.Value),
            ValuePart = semantics.ValuePart,
            Range = semantics.IsSecret ? null : semantics.Range,
            Toggle = semantics.Toggle,
            Selection = semantics.Selection,
            Position = semantics.Position,
            Level = semantics.Level,
            ItemCount = semantics.ItemCount,
            // A field without a label often has its name as the placeholder too, and nobody wants to hear it twice.
            Help = semantics.Help == semantics.Name ? null : Cut(HideSecret(semantics, semantics.Help)),
            Error = Cut(HideSecret(semantics, semantics.Error)),
            LabeledBy = label?.GetNodeRef() ?? default,
            ActiveItem = semantics.ActiveItem is { } active && ReferenceEquals(active.SystemWindow, visual.SystemWindow) ? active.GetNodeRef() : default,
            IsSecret = semantics.IsSecret,
            States = semantics.States,
            Actions = semantics.Actions,
            Bounds = _updates is null ? GetBounds(visual) : GetBoundsIn(visual, parent),
            IsVisible = visual.IsEffectivelyVisible && GetClippedBounds(visual, isAtRest: _updates is not null) is { Width: > LeastLength, Height: > LeastLength },
        };
    }

    private Semantics Ask(Visual visual) => _updates is null ? Describe(visual) : _updates.Get(visual);

    /// <summary>
    /// Gets the place in the node around. It comes from the places between the two alone: with a difference of two places in the window, a node would seem to move
    /// in its parent when the parent moves, because of the last digit.
    /// </summary>
    private static RectF64 GetBoundsIn(Visual visual, int parent)
    {
        double x = 0, y = 0;
        for (var around = visual; around is not null && around.Number != parent; around = around.PlaceParent)
        {
            var position = around.Bind.Position.Peek();
            var shift = around.ScrolledBy?.PeekShift() ?? default;
            (x, y) = (x + position.X + shift.Width, y + position.Y + shift.Height);
            if (around.PlaceParent is null && visual.SystemWindow!.FindTarget(parent) is { } owner)
            {
                // A layer has its place in the window, and belongs to another visual.
                var origin = owner.GetPositionInWindow();
                (x, y) = (x - origin.X, y - origin.Y);
            }
        }

        return new RectF64(new PointF64(x, y), visual.Bind.Size.Peek());
    }

    /// <summary>A text about a secret, such as the error of a check, can repeat its value.</summary>
    private static string? HideSecret(in Semantics semantics, string? text)
        => semantics is { IsSecret: true, Value: { Length: > 0 } secret } ? SecretText.HideQuote(text, secret) : text;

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
                // The name of a picture is there for the same reason as a text: a button with only an icon. One that does something itself stays, and the action
                // of each node in what scrolls is none of its own.
                isTaken = node is { Role: Role.Text, IsSecret: false }
                    || (node is { Role: Role.Image, IsSecret: false, Name.Length: > 0 } && (node.Actions & ~SemanticActions.ScrollIntoView) == SemanticActions.None);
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
        if (_nodes.Count <= first)
        {
            return;
        }

        var parents = new HashSet<int>();
        for (var i = first; i < _nodes.Count; i++)
        {
            parents.Add(_nodes[i].Parent);
        }

        _omittedVisuals += _nodes.Count - first;
        _nodes.RemoveRange(first, _nodes.Count - first);
        for (var i = index; i < first; i++)
        {
            if (parents.Contains(_nodes[i].Number))
            {
                _nodes[i] = _nodes[i] with { IsCut = true };
            }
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

    /// <summary>Gets the name of a type as in C#, without its arguments.</summary>
    public static string GetTypeName(object value)
    {
        var name = value.GetType().Name;
        var end = name.IndexOf('`');
        return end < 0 ? name : name[..end];
    }

    /// <summary>Finds the innermost visual at a place in the window, also one that takes no pointer. Of a secret it finds nothing that is in it.</summary>
    public static Visual? FindVisual(Window window, PointF64 position)
    {
        // What goes out of the window cannot be seen there, except a popup with a window of its own.
        var isInWindow = GetBounds(window).Contains(position);
        Visual? found = null;
        for (var i = window.Layers.Count - 1; i >= 0 && found is null; i--)
        {
            // A layer is as large as the window. What counts is in it, unless nothing behind it can be used.
            var layer = window.Layers[i];
            found = (isInWindow || layer.HasWindow) && Find(layer) is { } inLayer and not Layer { IsModal: false } ? inLayer : null;
        }

        found ??= isInWindow ? Find(window) : null;
        return found is null ? null : Secrets.Find(found) ?? found;

        Visual? Find(Visual visual)
        {
            var isInside = GetBounds(visual).Contains(position);
            if (!visual.IsPresent || (visual.ClipToBounds && !isInside) || (visual.ScrolledBy is { } scroller && !GetViewport(visual, scroller, isAtRest: false).Contains(position)))
            {
                return null;
            }

            var children = visual.UntrackedChildren;
            for (var i = children.Length - 1; i >= 0; i--)
            {
                if (Find(children[i]) is { } inChild)
                {
                    return inChild;
                }
            }

            return isInside ? visual : null;
        }
    }
}
