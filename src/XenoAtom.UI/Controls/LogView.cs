// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Shows the lines of a <see cref="LogDocument"/>, however many there are and however fast they come. It shows the newest until somebody scrolls away. Then it stays, and a bar says how many
/// new lines there are.
/// </summary>
/// <remarks>
/// <para>
/// The user can select text over many lines, with the pointer or with Shift and the keys of a list, and copy it. A whole line is copied with its time and its source. F3 goes to the next
/// match of <see cref="SearchText"/>, on a Mac also Command+G, and with Shift to the one before.
/// </para>
/// <para>A line has a color only when somebody must look at it: from <see cref="LogSeverity.Warning"/> on, and where a program has written its own colors.</para>
/// <para>
/// The filter is not asked for a place where lines are missing: this is always shown. The lines stay in the order in which they have come, so an order and groups of a list have no effect
/// here.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var log = new LogDocument();
/// var level = new State&lt;LogSeverity&gt;(LogSeverity.Trace);
///
/// new LogView(log) { Name = "Log" }.Filter(() =&gt;
/// {
///     var least = level.Value;
///     return line =&gt; line.Severity &gt;= least;
/// });
/// </code>
/// </example>
public sealed partial class LogView : ItemsView<LogLine, long>
{
    // What the list asks for: the filter of the app, and the places where lines are missing.
    private Func<LogLine, bool>? _filter;
    private Func<LogLine, bool>? _shown;

    // The offset of the last update. Another one that the list has not written itself comes from the user.
    private double _offset;

    // The number of the newest line that the user has had on the screen.
    private long _seen = -1;

    private (ThemeText Style, CultureInfo Culture, double Width) _timeWidth;

    /// <summary>Initializes a new instance of the <see cref="LogView"/> class.</summary>
    /// <param name="document">The lines. One document belongs to one view at a time.</param>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <see langword="null"/>.</exception>
    public LogView(LogDocument document) : base(new LogItems(document ?? throw new ArgumentNullException(nameof(document))), static line => line.Number)
    {
        Document = document;

        // A text is selected here, and not a row.
        SelectionMode = SelectionMode.None;
        AddChild(MorePart = new LogBar(this) { IsVisible = false });
        ContextRequested += s_openMenu;
    }

    /// <summary>Gets the lines.</summary>
    public LogDocument Document { get; }

    /// <summary>
    /// Gets or sets whether the view stays at the newest line. It ends when somebody scrolls away, goes to another line or selects a text, and begins again at the end. By default
    /// <see langword="true"/>.
    /// </summary>
    [Bindable, DefaultValue(true)]
    public partial bool IsFollowing { get; set; } = true;

    /// <summary>Gets how many lines have come below what the user has seen. It is 0 while the view follows the newest one.</summary>
    [Bindable]
    public partial int NewLineCount { get; private set; }

    /// <summary>Gets or sets the text whose matches are marked, or <see langword="null"/>. <see cref="FindNext"/> goes to them.</summary>
    [Bindable]
    public partial string? SearchText { get; set; }

    /// <summary>Gets or sets whether a search makes a difference between large and small letters. By default it does not.</summary>
    [Bindable]
    public partial bool MatchesCase { get; set; }

    /// <summary>Gets or sets what happens with a line that is longer than its place. By default it ends with <c>…</c>, so that each line has the same height.</summary>
    [Bindable, DefaultValue(TextWrapping.NoWrap)]
    public partial TextWrapping Wrapping { get; set; } = TextWrapping.NoWrap;

    /// <summary>Gets or sets whether the time of a line is shown. By default it is, when there is enough room.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool ShowsTime { get; set; } = true;

    /// <summary>Gets or sets how wide the column with the sources is. It grows with the text size. By default 64. Without a line that has a source, there is no such column.</summary>
    [Bindable, DefaultValue(64.0)]
    public partial double SourceWidth { get; set; } = 64;

    /// <summary>Gets the bar with the number of new lines. A renderer gives it its place, and it is only visible when there are some.</summary>
    public LogBar MorePart { get; }

    /// <summary>Gets whether somebody holds the lines with the pointer, so that they do not go away below it.</summary>
    [Bindable]
    private partial bool IsHeld { get; set; }

    /// <summary>Gets whether a line has had a source.</summary>
    [Bindable]
    internal partial bool HasSourceColumn { get; private set; }

    internal StringComparison SearchComparison => MatchesCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    /// <inheritdoc/>
    private protected override ItemsQuery<LogLine> Query
    {
        get
        {
            var filter = ItemFilter;
            if (filter != _filter)
            {
                (_filter, _shown) = (filter, filter is null ? null : Create(filter));
            }

            return GetFilterOnly(_shown);

            static Func<LogLine, bool> Create(Func<LogLine, bool> filter) => line => line.DroppedCount > 0 || filter(line);
        }
    }

    /// <summary>Shows only some of the lines.</summary>
    /// <param name="filter">Says whether a line is there.</param>
    /// <returns>The view.</returns>
    public LogView Filter(Func<LogLine, bool> filter)
    {
        ItemFilter = filter;
        return this;
    }

    /// <summary>Shows only some of the lines, and others when a value changes that the function reads.</summary>
    /// <param name="filter">Reads the values, and makes the filter from them. A filter that is a new one looks at all lines again.</param>
    /// <returns>The view.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="filter"/> is <see langword="null"/>.</exception>
    public LogView Filter(Func<Func<LogLine, bool>?> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        Bind.ItemFilter.BindTo(new Computed<Func<LogLine, bool>?>(filter));
        return this;
    }

    /// <summary>Goes to the next match of <see cref="SearchText"/> and selects it. After the last line it goes on with the first one.</summary>
    /// <returns>Whether there is one.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool FindNext() => Find(1);

    /// <summary>Goes to the match before and selects it. Before the first line it goes on with the last one.</summary>
    /// <returns>Whether there is one.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool FindPrevious() => Find(-1);

    /// <summary>Goes to the newest line, and stays there.</summary>
    internal void GoToEnd()
    {
        Update();
        if (ItemCount > 0)
        {
            SetCurrentIndex(ItemCount - 1);
        }

        IsFollowing = true;
    }

    internal double GetTimeWidth(in ThemeText style)
    {
        var culture = CultureInfo.CurrentCulture;
        if (_timeWidth.Style != style || !ReferenceEquals(_timeWidth.Culture, culture))
        {
            var text = LogRow.FormatTime(DateTimeOffset.UnixEpoch, stackalloc char[64]);
            _timeWidth = (style, culture, SystemWindow!.Application!.Texts.Measure(new TextParts(text, style)));
        }

        return _timeWidth.Width;
    }

    /// <inheritdoc/>
    /// <remarks>What stands before a text decides how much room it has, and so where it wraps.</remarks>
    internal override int RowLook => ((int)Wrapping << 2) | (ShowsTime ? 2 : 0) | (Document.HasSources ? 1 : 0);

    /// <inheritdoc/>
    internal override void UpdateItems()
    {
        var (offset, viewport) = (ScrollPart.Offset.Y, ScrollPart.Viewport.Height);
        if (offset != _offset && offset != Rows.OwnOffset)
        {
            // Somebody has scrolled.
            IsFollowing = ScrollPart.IsAtBottom(offset);
        }

        _offset = offset;
        base.UpdateItems();
        var (isFollowing, isHeld, count) = (IsFollowing, IsHeld, ItemCount);
        HasSourceColumn = Document.HasSources;
        Rows.StaysAtEnd = isFollowing && !isHeld;
        if (isFollowing)
        {
            NewLineCount = 0;
            if (!isHeld && count > 0)
            {
                _seen = GetKey(count - 1);
                if (Bind.CurrentIndex.Peek() is >= 0 and var current && current != count - 1)
                {
                    SetCurrentIndex(count - 1);
                }
            }
        }
        else if (count > 0)
        {
            // When the oldest lines have gone, the offset goes with the others as soon as the rows have their places.
            var bottom = offset + Rows.ComingShift + viewport;
            var last = Rows.FindIndex(bottom);
            var (top, height) = Rows.GetPlace(Math.Max(0, last));

            // A line is seen when its lower edge is.
            last -= top + height > bottom + 1 ? 1 : 0;
            _seen = last >= 0 && Rows.HasHeights ? Math.Max(_seen, GetKey(last)) : _seen;
            NewLineCount = count - FindIndex(_seen + 1);
        }
        else
        {
            NewLineCount = 0;
        }

        MorePart.IsVisible = Bind.NewLineCount.Peek() > 0;
    }

    /// <summary>Finds the first line that is shown whose number is not lower than another one.</summary>
    private int FindIndex(long number)
    {
        var (start, end) = (0, Bind.ItemCount.Peek());
        while (start < end)
        {
            var middle = (start + end) / 2;
            (start, end) = GetKey(middle) < number ? (middle + 1, end) : (start, middle);
        }

        return start;
    }

    /// <summary>Brings the lines up to date before somebody uses them. New ones can wait for the next frame.</summary>
    private void Update()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        SyncItems();
    }

    /// <inheritdoc/>
    private protected override void OnWentTo(int index) => IsFollowing = index == Bind.ItemCount.Peek() - 1;

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<LogLine> item) => new LogRow(this, item);

    /// <inheritdoc/>
    private protected override bool HasRowActions => false;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetLogView(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Log;
    }
}
