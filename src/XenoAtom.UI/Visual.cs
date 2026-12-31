// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Runtime.ExceptionServices;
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
    private bool _isLeaving;

    // Whether OnAttached was called, and OnDetached was not.
    private bool _isAttached;

    // Whether a renderer has made this visual to draw a control. It is a part of the picture of the control, and nothing for itself.
    private bool _isMadeByRenderer;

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

    /// <summary>Gets the window in which this visual is, or <see langword="null"/>. For a window it is the window itself.</summary>
    /// <remarks>In a window that stands in an area of another one, it is the inner one: what the user sees as the window of this visual.</remarks>
    public Window? Window => SystemWindow is { Inner: not null } ? FindWindow() : SystemWindow;

    /// <summary>
    /// Gets the window that the window system knows, or <see langword="null"/>. It has the queue, the scene, the keyboard and the layers of all that is in it, also of the windows in it.
    /// </summary>
    internal Window? SystemWindow { get; private set; }

    /// <summary>Gets the visuals in this one, in the order in which they are drawn.</summary>
    /// <remarks>The span is valid until a visual is added or removed.</remarks>
    protected internal ReadOnlySpan<Visual> Children
    {
        get
        {
            _ = ChildrenVersion;
            return OwnChildren.AsSpan();
        }
    }

    /// <summary>
    /// Gets the visuals directly below this one, without a dependency of the current run. They are the <see cref="Children"/>, or, while a renderer shows a control
    /// with visuals of its own, only the <see cref="ControlComposition"/> with these visuals. The children of the control are deeper in it then.
    /// </summary>
    internal ReadOnlySpan<Visual> UntrackedChildren => _children.AsSpan();

    /// <summary>Gets the <see cref="UntrackedChildren"/>, and lets the current run hear of a change.</summary>
    internal ReadOnlySpan<Visual> PlacedChildren
    {
        get
        {
            _ = ChildrenVersion;
            return _children.AsSpan();
        }
    }

    /// <summary>Gets what a renderer has made of this control, or <see langword="null"/> when the control has its children itself.</summary>
    internal ControlComposition? Composition => _children.Count == 1 ? _children[0] as ControlComposition : null;

    /// <summary>
    /// Gets whether a renderer has made this visual. Then it is no control for the pointer, for the keyboard and for a screen reader. What belongs to the control
    /// itself, such as the content of a button, is not made by a renderer, wherever it stands.
    /// </summary>
    internal bool IsMadeByRenderer => _isMadeByRenderer;

    private ref UnsafeList<Visual> OwnChildren
    {
        get
        {
            if (Composition is { } composition)
            {
                return ref composition.Parts;
            }

            return ref _children;
        }
    }

    /// <summary>Gets the visual in which this one has its place, or <see langword="null"/> for a window and a layer, which fill the window.</summary>
    internal Visual? PlaceParent => this is Layer ? null : Parent;

    /// <summary>Gets whether this visual always has pictures of its own, because they go to a window of their own.</summary>
    internal virtual bool StartsPictures => PlaceParent is null;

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

    [Bindable(Kind = PropertyKind.Children)]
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
    protected void AddChild(Visual child) => InsertChild(OwnChildren.Count, child);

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
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)OwnChildren.Count, nameof(index));
        VerifyCanAdd(child);

        // In a run that only reads this throws, and then nothing has changed.
        ChildrenVersion = ++_version;
        OwnChildren.Insert(index, child);
        child.Parent = this;

        // A part of the composition takes it before the end of the frame, and so brings it into the window.
        if (SystemWindow is { } window && Composition is null)
        {
            window.InvalidateGroups();
            child.Attach(window, Depth + 1, Scope!);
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
        var index = OwnChildren.IndexOf(child);
        if (index < 0)
        {
            return false;
        }

        if (Composition is { } composition)
        {
            ChildrenVersion = ++_version;
            composition.Parts.RemoveAt(index);
            if (ReferenceEquals(child.Parent, this))
            {
                // No part shows it.
                child.Parent = null;
                return true;
            }

            return child.Parent!.RemoveChild(child);
        }

        SystemWindow?.KeepFocusPlace(this, (int)index, child);

        // The code of the app that runs now sees the visuals as they are afterwards, and can change them again.
        ChildrenVersion = ++_version;
        _children.RemoveAt(index);
        ExceptionDispatchInfo? error = null;
        child.Detach(ref error);
        child.Parent = null;
        SystemWindow?.ForgetLost();
        SystemWindow?.InvalidateGroups();
        error?.Throw();
        return true;
    }

    /// <summary>Gets the only visual in this one, for a control with one content.</summary>
    /// <returns>The visual, or <see langword="null"/>.</returns>
    private protected Visual? GetOnlyChild() => Children is [var child, ..] ? child : null;

    /// <summary>Replaces the only visual in this one.</summary>
    private protected void SetOnlyChild(Visual? child)
    {
        var old = OwnChildren.AsSpan() is [var first, ..] ? first : null;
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

        var removed = ArrayPool<Visual>.Shared.Rent(_children.Count);
        var (removedCount, stays) = (0, 0);
        try
        {
            foreach (var child in children)
            {
                if (child._isKept)
                {
                    throw new InvalidOperationException($"{this} cannot show {child} twice.");
                }

                child._isKept = true;
                stays += child.Parent is null ? 0 : 1;
            }

            foreach (var child in _children.AsSpan())
            {
                if (child._isKept)
                {
                    stays--;
                }
                else
                {
                    removed[removedCount++] = child;
                }
            }

            if (stays != 0)
            {
                // Its parent is still this one, but it is not among the visuals any more.
                throw new InvalidOperationException($"{this} cannot show a visual again that is on its way out.");
            }

            // In a run that only reads this throws, and then nothing has changed.
            ChildrenVersion = ++_version;
        }
        catch
        {
            ArrayPool<Visual>.Shared.Return(removed, clearArray: true);
            throw;
        }
        finally
        {
            foreach (var child in children)
            {
                child._isKept = false;
            }
        }

        KeepFocusPlace(removed.AsSpan(0, removedCount), children);
        _children.Clear();
        foreach (var child in children)
        {
            _children.Add(child);
            child.Parent = this;
        }

        // From here on the code of the app runs, which can fail and can change the visuals again. All of them know their place already.
        ExceptionDispatchInfo? error = null;
        for (var i = 0; i < removedCount; i++)
        {
            removed[i].Detach(ref error);
            removed[i].Parent = null;
        }

        ArrayPool<Visual>.Shared.Return(removed, clearArray: true);
        if (SystemWindow is { } window)
        {
            window.ForgetLost();
            window.InvalidateGroups();
            AttachChildren(window, ref error);
        }

        error?.Throw();
    }

    /// <summary>Remembers where the keyboard goes when it is in a visual that is removed now: to what comes after it, or to what takes its place.</summary>
    private void KeepFocusPlace(ReadOnlySpan<Visual> removed, ReadOnlySpan<Visual> children)
    {
        if (SystemWindow is not { } window)
        {
            return;
        }

        foreach (var child in removed)
        {
            if (window.HasFocusPlaceIn(child))
            {
                var index = (int)_children.IndexOf(child);
                var place = -1;
                for (var next = index + 1; next < _children.Count && place < 0; next++)
                {
                    place = children.IndexOf(_children[next]);
                }

                window.KeepFocusPlace(this, place < 0 ? Math.Min(index, children.Length) : place, child);
                return;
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

    /// <summary>
    /// Takes over what the user has done, after hot reload has put this visual into the place of another one: how far something is scrolled, or a value that
    /// was typed. By default nothing.
    /// </summary>
    /// <param name="old">The visual before, of the same type. It has left its window, and its properties still have their values.</param>
    protected internal virtual void OnReloaded(Visual old)
    {
    }

    /// <summary>Does what a screen reader or a test asks for.</summary>
    /// <param name="request">One of the actions that <see cref="Describe"/> has named, and who asks.</param>
    /// <returns>Whether it was done.</returns>
    protected internal virtual bool OnAction(in SemanticRequest request)
    {
        switch (request.Action)
        {
            case SemanticActions.Focus:
                return Focus();
            case SemanticActions.ShowMenu:
                return RequestContext(position: null);
            case SemanticActions.ScrollIntoView:
                // Whoever asks for it goes on at once, and needs no way.
                ScrollIntoView(Motion.None);
                return true;
            default:
                return false;
        }
    }

    private Window? FindWindow()
    {
        for (var visual = this; visual is not null; visual = visual.Parent)
        {
            if (visual is Window window)
            {
                return window;
            }
        }

        return SystemWindow;
    }

    /// <summary>Gets whether this visual, or one around it, is on its way out of the window.</summary>
    internal bool IsLeaving
    {
        get
        {
            for (var visual = this; visual is not null; visual = visual.Parent)
            {
                if (visual._isLeaving)
                {
                    return true;
                }
            }

            return false;
        }
    }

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

    /// <summary>Comes into a window with all that is in this visual. An exception of <see cref="OnAttached"/> comes out when all are there.</summary>
    private protected void Attach(Window window, int depth, StyleScope parentScope)
    {
        ExceptionDispatchInfo? error = null;
        Attach(window, depth, parentScope, ref error);
        error?.Throw();
    }

    private void Attach(Window window, int depth, StyleScope parentScope, ref ExceptionDispatchInfo? error)
    {
        if (!TryAcquire(window.Application!.Dispatcher))
        {
            throw new InvalidOperationException($"{this} belongs to another app.");
        }

        if (Number == 0)
        {
            Number = window.Application.TakeNumber();
        }

        SystemWindow = window;
        Depth = depth;
        _isMadeByRenderer = this is ControlPart part ? part.Control._isMadeByRenderer : this is ControlComposition || Parent is { _isMadeByRenderer: true };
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
        _input?.Drag?.Attach(window);
        _input?.StartWatches(this, window);
        AttachChildren(window, ref error);

        // Something in this visual can have taken it out meanwhile, and even back in.
        if (ReferenceEquals(SystemWindow, window) && !_isAttached)
        {
            try
            {
                _isAttached = true;
                OnAttached();
            }
            catch (Exception exception)
            {
                error ??= ExceptionDispatchInfo.Capture(exception);
            }

            window.Application?.Changes?.Attached(this);
        }
    }

    /// <summary>Brings all visuals in this one into the window that are not there yet. Their code can add and remove others meanwhile.</summary>
    private void AttachChildren(Window window, ref ExceptionDispatchInfo? error)
    {
        var version = _version;
        for (var i = 0; i < _children.Count && ReferenceEquals(SystemWindow, window);)
        {
            if (_children[i].SystemWindow is null)
            {
                _children[i].Attach(window, Depth + 1, Scope!, ref error);
            }

            (i, version) = version == _version ? (i + 1, version) : (0, _version);
        }
    }

    /// <summary>Comes into the window of another visual without being one of its children.</summary>
    private protected void AttachLayer(Visual owner)
    {
        VerifyCanAttach(owner.SystemWindow!);
        Parent = owner;
        Attach(owner.SystemWindow!, owner.Depth + 1, owner.Scope!);
    }

    private protected void DetachLayer()
    {
        try
        {
            Detach();
        }
        finally
        {
            Parent = null;
        }
    }

    /// <summary>Leaves the window with all that is in this visual. An exception of <see cref="OnDetached"/> comes out when all have left.</summary>
    private protected void Detach()
    {
        ExceptionDispatchInfo? error = null;
        Detach(ref error);
        error?.Throw();
    }

    private void Detach(ref ExceptionDispatchInfo? error)
    {
        if (SystemWindow is null || _isLeaving)
        {
            return;
        }

        _isLeaving = true;
        SystemWindow.Application?.OnLeaving(this);
        try
        {
            SystemWindow.Forget(this);
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }

        try
        {
            // Something in this visual can have taken it out before it heard that it is in.
            if (_isAttached)
            {
                _isAttached = false;
                OnDetached();
            }
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }

        // Their code can add and remove others meanwhile.
        var version = _version;
        for (var i = 0; i < _children.Count;)
        {
            _children[i].Detach(ref error);
            (i, version) = version == _version ? (i + 1, version) : (0, _version);
        }

        if (StartsGroup)
        {
            Group!.Dispose();
        }

        Group = null;
        _input?.StopWatches();
        try
        {
            EndBuild();
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }

        foreach (var measure in _measures)
        {
            measure.Dispose();
        }

        _measures.Clear();
        _arrange!.Dispose();
        _arrange = null;

        // Code of the application, which ran since the start, can have asked for the number again.
        SystemWindow.ForgetNumber(this);
        NodeVersion++;
        (SystemWindow, Scope, Depth) = (null, null, 0);
        _isLeaving = false;
    }

    /// <summary>
    /// Lets this visual and all in it begin anew for another item: nobody has seen it, and it has another number, so that what somebody still wants from it for the item before is refused.
    /// </summary>
    internal void Renew()
    {
        if (SystemWindow is not { } window)
        {
            // Nobody outside knows a visual without a window.
            return;
        }

        window.Application?.OnLeaving(this);
        window.Renew(this);
        NodeVersion++;
        var old = Number;
        Number = window.Application!.TakeNumber();
        window.Motions.Renew(this, old);
        Scroller?.Renew();
        Group?.Invalidate();
        foreach (var child in UntrackedChildren)
        {
            child.Renew();
        }
    }

    /// <summary>
    /// Called when a person or a program does something with this visual or with one in it: it gets the keyboard or a press, is scrolled, or an action comes from a screen reader. A row hears
    /// this way that it knows something of its item.
    /// </summary>
    /// <param name="source">The visual that is used.</param>
    private protected virtual void OnUsed(Visual source)
    {
    }

    /// <summary>Tells this visual and those around it that somebody uses it.</summary>
    internal void MarkUsed()
    {
        for (var visual = this; visual is not null; visual = visual.Parent)
        {
            visual.OnUsed(this);
        }
    }

    /// <summary>Brings the visuals in this one into another order. All of them stay.</summary>
    /// <param name="children">The same visuals.</param>
    private protected void ReorderChildren(ReadOnlySpan<Visual> children)
    {
        System.Diagnostics.Debug.Assert(children.Length == _children.Count, "The same visuals.");
        if (!children.SequenceEqual(UntrackedChildren))
        {
            ChildrenVersion = ++_version;
            children.CopyTo(_children.AsSpan());
        }
    }

    /// <summary>Gets whether this is the place of a window in an area. No other visual can have one in it, and what the pointer does in it goes no further.</summary>
    internal virtual bool ShowsWindow => false;

    /// <summary>Gets whether this is a window in an area, or its place. It takes the size that it gets, and has no wishes.</summary>
    internal virtual bool TakesWholePlace => false;

    /// <summary>For a structure and a control: decides from now on what is in it.</summary>
    internal virtual void StartBuild(Window window)
    {
    }

    internal virtual void EndBuild()
    {
    }

    /// <summary>
    /// Lets a control be shown by other visuals from now on, or by its own children alone. Those that were in the window leave it, and the parts of the composition
    /// bring them back before the end of the frame. So they keep what they know, and the keyboard comes back to the one that had it.
    /// </summary>
    /// <param name="next">What a renderer has made, or <see langword="null"/>.</param>
    private protected void SetComposition(ControlComposition? next)
    {
        VerifyAccess();
        ExceptionDispatchInfo? error = null;
        try
        {
            // Before anything has gone, so that the app still hears that somebody has finished an edit.
            SystemWindow?.TakeFocusOutOf(this);
        }
        catch (Exception exception)
        {
            error = ExceptionDispatchInfo.Capture(exception);
        }

        // Their code can give this control others meanwhile, which leave too.
        var version = _version;
        for (var i = 0; i < _children.Count;)
        {
            _children[i].Detach(ref error);
            (i, version) = version == _version ? (i + 1, version) : (0, _version);
        }

        ChildrenVersion = ++_version;

        var last = Composition;
        var own = OwnChildren.ToArray();
        _children.Clear();
        if (last is not null)
        {
            last.Parent = null;
            last.Parts.Clear();
        }

        foreach (var child in own)
        {
            if (child.Parent is ControlPart place)
            {
                place._children.Clear();
                place.ChildrenVersion = ++place._version;
            }

            child.Parent = this;
        }

        if (next is not null)
        {
            next.Parent = this;
            _children.Add(next);
        }

        ref var children = ref OwnChildren;
        foreach (var child in own)
        {
            children.Add(child);
        }

        if (SystemWindow is { } window)
        {
            window.ForgetLost();
            window.InvalidateGroups();
            AttachChildren(window, ref error);
        }

        error?.Throw();
    }

    /// <summary>For a part of a composition: shows one of the children of the control, or nothing.</summary>
    /// <param name="control">The control.</param>
    /// <param name="child">The child, which can be in another part until now.</param>
    private protected void ShowPartOf(Control control, Visual? child)
    {
        if (_children is { Count: > 0 } && _children[0] is var old)
        {
            if (ReferenceEquals(old, child))
            {
                return;
            }

            try
            {
                RemoveChild(old);
            }
            finally
            {
                old.Parent = control;
            }
        }

        if (child is null)
        {
            return;
        }

        if (((Visual)control).OwnChildren.IndexOf(child) < 0)
        {
            throw new InvalidOperationException($"{child} is not in {control}. A part shows only what the control has itself.");
        }

        if (child.Parent is ControlPart other)
        {
            other.RemoveChild(child);
        }

        child.Parent = null;
        try
        {
            AddChild(child);
        }
        finally
        {
            child.Parent ??= control;
        }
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

    /// <summary>
    /// Measures, arranges and draws this visual and all in it again, although nothing has changed. The result has to be the same. A test does this to find an
    /// update that was forgotten.
    /// </summary>
    internal void LayOutAgain()
    {
        if (Scope is { } scope)
        {
            SetScope(scope);
        }
    }

    /// <summary>For a window: takes its look from another scope around it.</summary>
    private protected void SetScopeAround(StyleScope around)
    {
        if (_ownScope is { } own)
        {
            own.Parent = around;
        }

        SetScope(_ownScope ?? around);
    }

    /// <summary>The <see cref="Scope"/> is another one. Not called when the visual comes into a window.</summary>
    internal virtual void OnScopeChanged()
    {
    }

    /// <summary>What was read from the scopes around is not all that counts now, so everything runs again.</summary>
    private void SetScope(StyleScope scope)
    {
        Scope = scope;
        OnScopeChanged();
        foreach (var measure in _measures)
        {
            measure.Invalidate();
        }

        _arrange!.Invalidate();
        Group?.Invalidate();
        Scroller?.Invalidate();
        SystemWindow!.Motions.Find(Number)?.Invalidate();
        foreach (var child in UntrackedChildren)
        {
            Pass(child);
        }

        foreach (var layer in SystemWindow!.Layers)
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
    private protected void VerifyCanAdd(Visual child)
    {
        if (child is Window && !ShowsWindow)
        {
            throw new ArgumentException($"A window cannot be in another visual. Show it in a {nameof(Controls.WindowArea)}.", nameof(child));
        }

        if (child.Parent is not null)
        {
            throw new InvalidOperationException($"{child} is in {child.Parent} already. Remove it there first.");
        }

        if (child.IsSelfOrAround(this))
        {
            throw new ArgumentException($"{child} is around {this}.", nameof(child));
        }

        if (SystemWindow is not null)
        {
            child.VerifyCanAttach(SystemWindow);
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
