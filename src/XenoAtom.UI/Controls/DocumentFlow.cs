// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>A page to read, as long as it may be: texts, code, pictures and any other visual, one below the other. The user selects over all of it.</summary>
/// <remarks>
/// <para>
/// Only what can be seen has visuals, so a page of ten thousand parts is there as fast as a short one. A part that changes is measured again when somebody sees it, and what the user reads stays where it
/// is.
/// </para>
/// <para>
/// The arrows, Page Up, Page Down, Home and End scroll. With Shift they select, from the first text in the view or from where the pointer was. Tab goes to the links and controls near the view.
/// </para>
/// <para>For a short text in a view, <see cref="Paragraph"/> and <see cref="TextSelectionArea"/> are simpler.</para>
/// </remarks>
/// <example>
/// <code>
/// new DocumentFlow
/// {
///     Name = "Release notes",
///     Parts =
///     {
///         new TextPart("Release notes") { Kind = TextKind.Title },
///         new TextPart("Version 2 opens ", new ParagraphRun("large files") { IsStrong = true }, "."),
///         new CodePart("dotnet add package XenoAtom.UI") { Title = "Shell" },
///         new VisualPart(() => new Image(source)) { Text = "The new window" },
///     },
/// }
/// </code>
/// </example>
public sealed partial class DocumentFlow : ItemsView<FlowPart, FlowPart>, ITextRegion
{
    // The part at the end of the selection that moves. Its row stays.
    private ISelectableText? _held;

    private double _offset = double.NaN;
    private bool _hasFollowed;

    // Whether the app has gone to a part, and nobody knows yet whether the end is seen from there.
    private bool _isGoing;

    /// <summary>Initializes a new instance of the <see cref="DocumentFlow"/> class.</summary>
    public DocumentFlow() : this([])
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DocumentFlow"/> class.</summary>
    /// <param name="parts">The parts. The app can keep the list and change it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="parts"/> is <see langword="null"/>.</exception>
    public DocumentFlow(BindableList<FlowPart> parts) : base(new ListItems<FlowPart>(parts ?? throw new ArgumentNullException(nameof(parts))), static part => part)
    {
        Parts = parts;
        Weak = new WeakReference<DocumentFlow>(this);

        // A text is selected here, and not a row.
        SelectionMode = SelectionMode.None;
        Selector = new TextSelector(this, this);
        Selector.Listen();
    }

    /// <summary>Gets the parts, from the top to the bottom.</summary>
    public BindableList<FlowPart> Parts { get; }

    /// <summary>Gets or sets how wide the parts get. In a wider flow they stand in the middle, because nobody likes to read long lines. It grows with the text size. By default 720.</summary>
    [Bindable, DefaultValue(720.0)]
    public partial double ContentWidth { get; set; } = 720;

    /// <summary>
    /// Gets or sets whether the flow goes to its end, and stays there while something is added, such as an answer that is being written. It rests when the user scrolls away or selects something, and
    /// goes on when the user is at the end again.
    /// </summary>
    [Bindable]
    public partial bool FollowsEnd { get; set; }

    /// <summary>Gets the part at the top of the view, or <see langword="null"/>. A table of contents marks its chapter with it.</summary>
    [Bindable]
    public partial FlowPart? TopPart { get; private set; }

    /// <summary>Gets what its parts know of it.</summary>
    internal WeakReference<DocumentFlow> Weak { get; }

    /// <summary>Gets what selects in it.</summary>
    internal TextSelector Selector { get; }

    /// <summary>Gets whether nobody has gone away from the end.</summary>
    [Bindable]
    private partial bool IsAtEnd { get; set; } = true;

    /// <inheritdoc/>
    internal override bool UsesDrag => true;

    /// <inheritdoc/>
    internal override TextSelector? TextSelector => Selector;

    /// <inheritdoc/>
    /// <remarks>The parts are in their order, and have no groups.</remarks>
    private protected override ItemsQuery<FlowPart> Query => GetFilterOnly(ItemFilter);

    /// <inheritdoc cref="ListView{T, TKey}.Filter(Func{T, bool})"/>
    public DocumentFlow Filter(Func<FlowPart, bool> filter)
    {
        ItemFilter = filter;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Filter(Func{Func{T, bool}})"/>
    public DocumentFlow Filter(Func<Func<FlowPart, bool>?> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        Bind.ItemFilter.BindTo(new Computed<Func<FlowPart, bool>?>(filter));
        return this;
    }

    /// <summary>Scrolls until a part is at the top, or as far as the page goes.</summary>
    /// <param name="part">The part, such as the heading of a chapter.</param>
    /// <returns>Whether the flow shows it. It can be hidden by the filter.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="part"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool GoTo(FlowPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        Update();
        if (FindIndex(part) is not (>= 0 and var index))
        {
            return false;
        }

        // Whether the end is seen from there is only known when it has arrived.
        (IsAtEnd, _isGoing) = (false, true);
        Rows.GoTo(index, Motion.None, toTop: true);
        return true;
    }

    /// <summary>Gets the text that is selected, as it is copied, or an empty one.</summary>
    /// <returns>The text, with <c>\n</c> between the parts.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public string GetSelectedText()
    {
        Update();
        using var untracked = Run.Untracked();
        return Selector.GetText();
    }

    /// <summary>Selects all parts. They are only copied by the keys of the user while the flow has the keyboard.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void SelectAllText()
    {
        Update();
        using var untracked = Run.Untracked();
        Selector.SelectAll();
    }

    /// <summary>Selects nothing any more.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ClearSelection()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        Selector.Clear();
    }

    /// <inheritdoc/>
    private protected override bool HasRowActions => false;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetDocumentFlow(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        (semantics.Role, semantics.ActiveItem) = (Role.Document, null);
        semantics.States |= SemanticStates.ReadOnly;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        Update();
        Selector.Press(ref e);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e) => Selector.Move(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e) => Selector.Release(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => Selector.Cancel();

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (IsFocused)
        {
            Update();
            Selector.KeyDown(ref e);
        }

        if (!e.IsHandled)
        {
            ScrollPart.ScrollWithKey(ref e);
        }
    }

    /// <inheritdoc/>
    /// <remarks>Nobody finds a part with its first letters.</remarks>
    protected internal override TextInputRequest? GetTextInput() => null;

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e)
    {
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost() => Selector.LoseFocus();

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        Selector.End();
        base.OnDetached();
    }

    /// <inheritdoc/>
    protected internal override void OnFocusGot() => Selector.GetFocus();

    /// <inheritdoc/>
    /// <remarks>Tab goes through all links and controls of a page, and not only through those of one part.</remarks>
    internal override bool TakesTab(ItemRow row) => true;

    /// <inheritdoc/>
    internal override CursorShape? FindCursor(Visual hovered, PointF64 position)
    {
        if (Selector.IsDragging)
        {
            return CursorShape.Text;
        }

        if (!IsEffectivelyEnabled || !TakesPointerOf(hovered) || (FindRow(hovered) as FlowRow)?.Bind.TextPart.Peek() is not { } text)
        {
            return null;
        }

        var (origin, size) = (text.GetPositionInWindow(), text.Bind.Size.Peek());
        return RectF64.FromSize(origin.X, origin.Y, size.Width, size.Height).Contains(position) ? CursorShape.Text : null;
    }

    /// <inheritdoc/>
    internal override void UpdateItems()
    {
        var offset = ScrollPart.Offset.Y;
        if (offset != _offset && offset != Rows.OwnOffset && !double.IsNaN(_offset))
        {
            // Somebody has scrolled.
            (IsAtEnd, _isGoing) = (ScrollPart.IsAtBottom(offset), false);
        }
        else if (_isGoing && !Rows.IsOnWay)
        {
            (IsAtEnd, _isGoing) = (!Selector.HasRange && ScrollPart.IsAtBottom(offset), false);
        }

        _offset = offset;
        var follows = FollowsEnd;
        if (follows && !_hasFollowed && !Selector.HasRange)
        {
            IsAtEnd = true;
        }

        _hasFollowed = follows;
        base.UpdateItems();
        Rows.StaysAtEnd = follows && IsAtEnd;
        TopPart = Rows.HasHeights && Rows.FindIndex(offset + Rows.ComingShift + 1) is >= 0 and var top ? GetItem(top) : null;
    }

    /// <inheritdoc/>
    private protected override void OnWentTo(int index) => IsAtEnd = index == Bind.ItemCount.Peek() - 1;

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<FlowPart> item) => new FlowRow(this, item);

    /// <inheritdoc/>
    void ITextRegion.AddTexts(TextOrder order)
    {
        Rows.Track();
        if (Bind.ItemCount.Peek() is not (> 0 and var count))
        {
            return;
        }

        // Those with a row, the first and the last one, and both ends with what is beside them.
        var rows = Rows.Rows;
        using var buffer = new PooledBuffer<int>(rows.Length + 8);
        var indices = buffer.Span;
        var used = 0;
        (indices[used++], indices[used++]) = (0, count - 1);
        foreach (var row in rows)
        {
            indices[used++] = row.Bind.Index.Peek();
        }

        var (anchor, active) = Selector.Ends;
        AddEnd(anchor, indices);
        AddEnd(active, indices);
        indices = indices[..used];
        indices.Sort();
        var group = order.BeginGroup(ScrollPart);
        var last = -1;
        foreach (var index in indices)
        {
            if (index > last)
            {
                last = index;
                Add(order, index);
            }
        }

        order.EndGroup(group);

        void AddEnd(ISelectableText? end, Span<int> places)
        {
            if (end is FlowPart part && FindIndex(part) is >= 0 and var index)
            {
                for (var i = Math.Max(0, index - 1); i <= Math.Min(count - 1, index + 1); i++)
                {
                    places[used++] = i;
                }
            }
        }
    }

    /// <inheritdoc/>
    void ITextRegion.AddAllTexts(TextOrder order)
    {
        var group = order.BeginGroup(ScrollPart);
        for (var i = 0; i < Bind.ItemCount.Peek(); i++)
        {
            Add(order, i);
        }

        order.EndGroup(group);
    }

    /// <inheritdoc/>
    void ITextRegion.Show(ISelectableText text) => Rows.GoTo(((FlowPart)text).Index, Motion.None);

    /// <inheritdoc/>
    void ITextRegion.Hold(ISelectableText? text)
    {
        if (Selector.HasRange && Bind.IsAtEnd.Peek())
        {
            // Who has selected something wants to read it.
            IsAtEnd = false;
        }

        if (!ReferenceEquals(_held, text))
        {
            _held = text;
            SetCurrentIndex(text is FlowPart part ? part.Index : -1);
            if (text is null && ScrollPart.IsAtBottom(ScrollPart.Bind.Offset.Peek().Y))
            {
                // Nothing came meanwhile, or the user has read it.
                IsAtEnd = true;
            }
        }
    }

    /// <inheritdoc/>
    bool ITextRegion.TakesPointerOf(Visual visual) => TakesPointerOf(visual);

    private void Add(TextOrder order, int index)
    {
        var part = GetItem(index);
        (part.Flow, part.Index) = (Weak, index);
        if (part.Row?.ContentPart is ScrollViewer view && part is CodePart)
        {
            var group = order.BeginGroup(view);
            order.Add(part);
            order.EndGroup(group);
        }
        else
        {
            order.Add(part);
        }
    }

    private bool TakesPointerOf(Visual visual)
    {
        for (var inner = visual; inner is not null && !ReferenceEquals(inner, this); inner = inner.PlaceParent)
        {
            // A link gives a press back when the pointer moves on.
            if (inner is not (ParagraphLink or FlowRow) && AreaTexts.KeepsPointer(inner))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Finds the row of a part, or -1.</summary>
    private int FindIndex(FlowPart part)
    {
        var count = Bind.ItemCount.Peek();
        if ((uint)part.Index < (uint)count && ReferenceEquals(GetItem(part.Index), part))
        {
            return part.Index;
        }

        for (var i = 0; i < count; i++)
        {
            if (ReferenceEquals(GetItem(i), part))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Brings the parts up to date before somebody uses them. New ones can wait for the next frame.</summary>
    private void Update()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        SyncItems();
    }
}
