// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI;

/// <summary>
/// A part of a window: a control, a panel, a text. It knows its place, draws itself and what is in it, and takes the pointer and the keyboard.
/// </summary>
/// <remarks>
/// <para>
/// A visual is made once, and lives as long as it is shown. What it measures, arranges and draws runs again only when a value has changed that it has
/// read: a property with <c>[Bindable]</c>, a <c>State</c>, the theme.
/// </para>
/// <para>All lengths are in units of 1/96 inch at a scale of 1, and all places of a visual are measured from its own top left corner.</para>
/// </remarks>
public abstract partial class Visual : DispatcherObject
{
    private UnsafeList<Visual> _children = new();
    private int _version;
    private ArrangeRun? _arrange;
    private StyleScope? _ownScope;

    // Only while the visuals around are replaced.
    private bool _isKept;

    /// <summary>Initializes a new instance of the <see cref="Visual"/> class.</summary>
    protected Visual()
    {
        (Width, Height, Grow, Shrink) = (double.NaN, double.NaN, double.NaN, double.NaN);
        (MaxWidth, MaxHeight) = (double.PositiveInfinity, double.PositiveInfinity);
        (IsEnabled, IsVisible) = (true, true);
    }

    /// <summary>
    /// Gets or sets the name that a screen reader says and by which a test finds this visual. Without one it is the text in it.
    /// </summary>
    [Bindable]
    public partial string? Name { get; set; }

    /// <summary>Gets the visual around this one, or <see langword="null"/>.</summary>
    public Visual? Parent { get; private set; }

    /// <summary>Gets the window that shows this visual, or <see langword="null"/>. For a window it is the window itself.</summary>
    public Window? Window { get; private set; }

    /// <summary>Gets the visuals in this one, in the order in which they are drawn.</summary>
    /// <remarks>The span is valid until a visual is added or removed.</remarks>
    protected internal ReadOnlySpan<Visual> Children
    {
        get
        {
            _ = ChildrenVersion;
            return _children.AsSpan();
        }
    }

    /// <summary>Gets the same without a dependency of the current run.</summary>
    internal ReadOnlySpan<Visual> UntrackedChildren => _children.AsSpan();

    /// <summary>Gets the visual in which this one has its place, or <see langword="null"/> for a window and a layer, which fill the window.</summary>
    internal Visual? PlaceParent => this is Layer ? null : Parent;

    /// <summary>Gets the number of visuals around this one.</summary>
    internal int Depth { get; private set; }

    /// <summary>Gets what this visual gets from those around it. It is there while the visual is in a window.</summary>
    internal StyleScope? Scope { get; private set; }

    /// <summary>Gets or sets the group that records this visual.</summary>
    internal RecordRun? Group { get; set; }

    /// <summary>Gets or sets the number of visuals that this one adds to the group around it, or 0 when it starts a group. Only the group run uses it.</summary>
    internal int GroupSize { get; set; }

    /// <summary>Gets whether <see cref="Group"/> starts at this visual.</summary>
    internal bool StartsGroup => Group is not null && ReferenceEquals(Group.Root, this);

    [Bindable]
    private partial int ChildrenVersion { get; set; }

    /// <summary>Makes a <see cref="TextBlock"/> of a text, so that a text can stand where a visual is expected.</summary>
    /// <param name="text">The text.</param>
    public static implicit operator Visual(string text) => new TextBlock(text);

    /// <inheritdoc/>
    public override string ToString() => Bind.Name.Peek() is { } name ? $"{GetType().Name} \"{name}\"" : GetType().Name;

    /// <summary>Adds a visual behind the others.</summary>
    /// <param name="child">The visual.</param>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is a window, or is around this visual.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="child"/> is in a visual already, or belongs to another app.</exception>
    protected void AddChild(Visual child) => InsertChild(_children.Count, child);

    /// <summary>Adds a visual at a place among the others.</summary>
    /// <param name="index">The place.</param>
    /// <param name="child">The visual.</param>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative or greater than the number of visuals.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is a window, or is around this visual.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="child"/> is in a visual already, or belongs to another app.</exception>
    protected void InsertChild(int index, Visual child)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(child);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)_children.Count, nameof(index));
        VerifyCanAdd(child);
        _children.Insert(index, child);
        child.Parent = this;
        ChildrenVersion = ++_version;
        if (Window is not null)
        {
            child.Attach(Window, Depth + 1, Scope!);
            Window.InvalidateGroups();
        }
    }

    /// <summary>Removes a visual.</summary>
    /// <param name="child">The visual.</param>
    /// <returns>Whether it was in this one.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    protected bool RemoveChild(Visual child)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(child);
        var index = _children.IndexOf(child);
        if (index < 0)
        {
            return false;
        }

        if (Window is { } window)
        {
            child.Detach();
            window.ForgetLost();
            window.InvalidateGroups();
        }

        _children.RemoveAt(index);
        child.Parent = null;
        ChildrenVersion = ++_version;
        return true;
    }

    /// <summary>Gets the only visual in this one, for a control with one content.</summary>
    /// <returns>The visual, or <see langword="null"/>.</returns>
    private protected Visual? GetOnlyChild() => Children is [var child, ..] ? child : null;

    /// <summary>Replaces the only visual in this one.</summary>
    private protected void SetOnlyChild(Visual? child)
    {
        var old = UntrackedChildren is [var first, ..] ? first : null;
        if (ReferenceEquals(child, old))
        {
            return;
        }

        if (old is not null)
        {
            RemoveChild(old);
        }

        if (child is not null)
        {
            AddChild(child);
        }
    }

    /// <summary>
    /// Replaces all visuals in this one at once. Those that stay are only moved: they keep the keyboard, the pointer and their runs. When one of the
    /// others cannot be added, nothing changes.
    /// </summary>
    /// <param name="children">The visuals. No one is there twice.</param>
    internal void SetChildren(ReadOnlySpan<Visual> children)
    {
        VerifyAccess();
        if (children.SequenceEqual(UntrackedChildren))
        {
            return;
        }

        foreach (var child in children)
        {
            if (!ReferenceEquals(child.Parent, this))
            {
                VerifyCanAdd(child);
            }
        }

        var isTwice = false;
        foreach (var child in children)
        {
            isTwice |= child._isKept;
            child._isKept = true;
        }

        if (isTwice)
        {
            ClearKept(children);
            throw new InvalidOperationException($"{this} cannot show the same visual twice.");
        }

        for (var i = 0; i < _children.Count; i++)
        {
            var child = _children[i];
            if (!child._isKept)
            {
                if (Window is not null)
                {
                    child.Detach();
                }

                child.Parent = null;
            }
        }

        ClearKept(children);
        _children.Clear();
        foreach (var child in children)
        {
            _children.Add(child);
        }

        ChildrenVersion = ++_version;
        Window?.ForgetLost();
        Window?.InvalidateGroups();
        foreach (var child in children)
        {
            if (child.Parent is null)
            {
                child.Parent = this;
                if (Window is { } window)
                {
                    child.Attach(window, Depth + 1, Scope!);
                }
            }
        }

        static void ClearKept(ReadOnlySpan<Visual> children)
        {
            foreach (var child in children)
            {
                child._isKept = false;
            }
        }
    }

    /// <summary>Called when this visual, or one around it, has come into a window.</summary>
    protected virtual void OnAttached()
    {
    }

    /// <summary>Called when this visual, or one around it, leaves the window.</summary>
    protected virtual void OnDetached()
    {
    }

    /// <summary>Says what this visual is, for a screen reader and for tests.</summary>
    /// <param name="semantics">The description. With the role <see cref="Role.None"/>, which it has at the start, only what is in the visual counts.</param>
    protected internal virtual void Describe(ref Semantics semantics)
    {
    }

    /// <summary>Does what a screen reader or a test asks for.</summary>
    /// <param name="request">One of the actions that <see cref="Describe"/> has named, and who asks.</param>
    /// <returns>Whether it was done.</returns>
    protected internal virtual bool OnAction(in SemanticRequest request) => request.Action == SemanticActions.Focus && Focus();

    /// <summary>Gets whether this visual is another one, or around it.</summary>
    internal bool IsSelfOrAround(Visual? visual)
    {
        for (; visual is not null; visual = visual.Parent)
        {
            if (ReferenceEquals(visual, this))
            {
                return true;
            }
        }

        return false;
    }

    private protected void Attach(Window window, int depth, StyleScope parentScope)
    {
        if (!TryAcquire(window.Application!.Dispatcher))
        {
            throw new InvalidOperationException($"{this} belongs to another app.");
        }

        if (Number == 0)
        {
            Number = window.Application.TakeNumber();
        }

        Window = window;
        Depth = depth;
        if (_ownScope is not null)
        {
            _ownScope.Parent = parentScope;
        }

        Scope = _ownScope ?? parentScope;

        // The parent starts it with the first place, so what is never shown costs nothing.
        _arrange = new ArrangeRun(this);
        if (PlaceParent is null)
        {
            // Nobody asks the window or a layer for its size, or gives it a place.
            _arrange.Start();
            var measure = new MeasureRun(this, index: 0) { Askers = 1u << MeasureRun.NoAsker };
            _measures.Add(measure);
            window.Queue.Enqueue(measure);
        }

        StartBuild(window);
        for (var i = 0; i < _children.Count; i++)
        {
            _children[i].Attach(window, depth + 1, Scope);
        }

        OnAttached();
    }

    /// <summary>Comes into the window of another visual without being one of its children.</summary>
    private protected void AttachLayer(Visual owner)
    {
        VerifyCanAttach(owner.Window!);
        Parent = owner;
        Attach(owner.Window!, owner.Depth + 1, owner.Scope!);
    }

    private protected void DetachLayer()
    {
        Detach();
        Parent = null;
    }

    private protected void Detach()
    {
        Window!.Forget(this);
        OnDetached();
        for (var i = 0; i < _children.Count; i++)
        {
            // When one could not come into the window, those after it are not there.
            if (_children[i].Window is not null)
            {
                _children[i].Detach();
            }
        }

        if (StartsGroup)
        {
            Group!.Dispose();
        }

        Group = null;
        EndBuild();
        foreach (var measure in _measures.AsSpan())
        {
            measure.Dispose();
        }

        _measures.Clear();
        _arrange!.Dispose();
        _arrange = null;

        // Code of the application, which ran since the start, can have asked for the number again.
        Window.ForgetNumber(this);
        NodeVersion++;
        (Window, Scope, Depth) = (null, null, 0);
    }

    /// <summary>For a structure: decides from now on what is in it.</summary>
    internal virtual void StartBuild(Window window)
    {
    }

    internal virtual void EndBuild()
    {
    }

    /// <summary>Gets the scope for what this visual <c>Use</c>s.</summary>
    internal StyleScope GetOwnScope()
    {
        VerifyAccess();
        if (_ownScope is null)
        {
            _ownScope = new StyleScope();
            if (Scope is { } around)
            {
                _ownScope.Parent = around;
                SetScope(_ownScope);
            }
        }

        return _ownScope;
    }

    /// <summary>What was read from the scopes around is not all that counts now, so everything runs again.</summary>
    private void SetScope(StyleScope scope)
    {
        Scope = scope;
        foreach (var measure in _measures.AsSpan())
        {
            measure.Invalidate();
        }

        _arrange!.Invalidate();
        Group?.Invalidate();
        foreach (var child in UntrackedChildren)
        {
            Pass(child);
        }

        foreach (var layer in Window!.Layers)
        {
            if (ReferenceEquals(layer.Parent, this))
            {
                Pass(layer);
            }
        }

        void Pass(Visual child)
        {
            if (child._ownScope is { } own)
            {
                own.Parent = ReferenceEquals(own.Parent, scope.Parent) ? scope : own.Parent;
                child.SetScope(own);
            }
            else
            {
                child.SetScope(scope);
            }
        }
    }

    /// <summary>Makes sure that nothing changes when a visual cannot come into this one.</summary>
    private void VerifyCanAdd(Visual child)
    {
        if (child is Window)
        {
            throw new ArgumentException("A window cannot be in another visual.", nameof(child));
        }

        if (child.Parent is not null)
        {
            throw new InvalidOperationException($"{child} is in {child.Parent} already. Remove it there first.");
        }

        if (child.IsSelfOrAround(this))
        {
            throw new ArgumentException($"{child} is around {this}.", nameof(child));
        }

        if (Window is not null)
        {
            child.VerifyCanAttach(Window);
        }
    }

    /// <summary>Makes sure that nothing changes when a visual cannot come into a window.</summary>
    private void VerifyCanAttach(Window window)
    {
        if (OwnerDispatcher is { } owner && !ReferenceEquals(owner, window.Application!.Dispatcher))
        {
            throw new InvalidOperationException($"{this} belongs to another app.");
        }

        foreach (var child in UntrackedChildren)
        {
            child.VerifyCanAttach(window);
        }
    }
}
