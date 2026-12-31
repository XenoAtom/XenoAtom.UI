// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Names and values, each with the editor that fits its type. A dot says that a value is not the default, and a press on it brings the default back.</summary>
/// <example>
/// <code>
/// new PropertyGrid(
///     new NumberProperty&lt;int&gt;("Memory", limits.Bind.Memory) { Group = "Limits", Unit = "MiB", Default = 64 },
///     new SwitchProperty("Restart", limits.Bind.Restarts) { Group = "Limits" });
/// new PropertyGrid(PropertyList.Of(control));
/// </code>
/// </example>
/// <remarks>
/// Each group has a title that opens and closes it, and a closed one has no editors. The user makes the names wider at the line between them and the values. For a form that people fill in,
/// with help and errors in sight, there are <see cref="Form"/> and <see cref="Field"/>.
/// </remarks>
public sealed partial class PropertyGrid : Visual
{
    // The ring of the control with the keyboard is outside of it, and what scrolls is cut off at its edges.
    private const double RingRoom = 4;

    private readonly SearchBox _search;
    private readonly ScrollViewer _scroller;
    private readonly PropertyRows _rows;

    // The names of the groups in their order, and the empty string for the one without a title.
    private readonly Computed<List<(string Name, List<Property> Properties)>> _groups;

    /// <summary>Initializes a new instance of the <see cref="PropertyGrid"/> class.</summary>
    /// <param name="properties">The properties. <see cref="Properties"/> can have others later, or a list that changes.</param>
    public PropertyGrid(params ReadOnlySpan<Property> properties) : this((IReadOnlyList<Property>)properties.ToArray())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="PropertyGrid"/> class.</summary>
    /// <param name="properties">The properties, such as those that <see cref="PropertyList.Of"/> gets.</param>
    /// <exception cref="ArgumentNullException"><paramref name="properties"/> is <see langword="null"/>.</exception>
    public PropertyGrid(IReadOnlyList<Property> properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        Properties = properties;
        _groups = new Computed<List<(string, List<Property>)>>(FindGroups);
        // The names are here, so nobody has to wait for the answer.
        _search = new SearchBox { Delay = TimeSpan.Zero };
        _search.IsVisible(() => ShowsSearch);
        _search.Placeholder(() => UIStrings.Of(this).Search);
        AddChild(_search);
        AddChild(_scroller = new ScrollViewer(_rows = new PropertyRows(this) { Margin = new InsetsF64(RingRoom) }));
    }

    /// <summary>Gets or sets the properties. The control follows a <see cref="BindableList{T}"/>, and keeps the row of a <see cref="Property"/> that is still there.</summary>
    [Bindable]
    public partial IReadOnlyList<Property>? Properties { get; set; }

    /// <summary>Gets or sets whether there is a field to search for a name.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool ShowsSearch { get; set; }

    /// <summary>Gets or sets how much of the width the names have, from 0 to 1. The user changes it.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double NameShare { get; set; } = .4;

    /// <summary>Gets the names of the groups that are closed. An app can change it, and save it.</summary>
    public ItemSelection<string> ClosedGroups { get; } = new();

    /// <summary>Gets the field to search for a name, which is there while <see cref="ShowsSearch"/> is <see langword="true"/>.</summary>
    public SearchBox SearchPart => _search;

    /// <summary>Gets the part that scrolls.</summary>
    public ScrollViewer ScrollPart => _scroller;

    /// <summary>Gets whether somebody searches. Then all groups are open.</summary>
    private bool IsSearching => ShowsSearch && _search.Term.Length > 0;

    internal IEnumerable<string> GroupNames => _groups.Value.Select(static group => group.Name);

    /// <summary>Gets whether there are properties, but none that somebody searches.</summary>
    internal bool FindsNothing => IsSearching && _groups.Value.Count == 0;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Group;

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        base.OnReloaded(old);
        if (old is PropertyGrid grid)
        {
            ClosedGroups.Add(grid.ClosedGroups.Keys);
            if (((Binding)Bind.NameShare).CanBeWritten() && grid._rows.IsUsed)
            {
                NameShare = grid.NameShare;
            }
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => StackLayout.Measure(context, Children, 8, isVertical: true);

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var bounds = context.Bounds;
        var top = 0.0;
        if (ShowsSearch)
        {
            var height = Math.Min(bounds.Height, context.Measure(_search, new LayoutConstraints(bounds.Width, double.PositiveInfinity)).Natural.Height);
            context.Arrange(_search, new RectF64(0, 0, bounds.Width, height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            top = Math.Min(bounds.Height, height + context.Round(8));
        }

        context.Arrange(_scroller, new RectF64(0, top, bounds.Width, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <summary>Makes what a group shows.</summary>
    internal Visual CreateGroup(string name)
    {
        if (name.Length == 0)
        {
            return CreateRows(name);
        }

        var group = new Collapsible(name, () => CreateRows(name)) { IndentsContent = false }.IsExpanded(() => IsSearching || !ClosedGroups.Contains(name));
        group.Toggled += (_, _) =>
        {
            if (!IsSearching && !ClosedGroups.Remove(name))
            {
                ClosedGroups.Add(name);
            }
        };
        return group;
    }

    private Visual CreateRows(string name) => new ForEach<Property, Property>(() => Find(name), static property => property, property => new PropertyRow(this, property.Peek()));

    private List<Property> Find(string group)
    {
        foreach (var (name, properties) in _groups.Value)
        {
            if (name == group)
            {
                return properties;
            }
        }

        return [];
    }

    private List<(string Name, List<Property> Properties)> FindGroups()
    {
        var groups = new List<(string Name, List<Property> Properties)>();
        var term = IsSearching ? PaletteSearch.Fold(_search.Term) : "";
        foreach (var property in Properties ?? [])
        {
            if (term.Length > 0 && PaletteSearch.GetScore(PaletteSearch.Fold(property.Name), term) == 0)
            {
                continue;
            }

            var name = property.Group ?? "";
            var index = groups.FindIndex(group => group.Name == name);
            if (index < 0)
            {
                // The group without a title comes first.
                index = name.Length == 0 ? 0 : groups.Count;
                groups.Insert(index, (name, []));
            }

            groups[index].Properties.Add(property);
        }

        return groups;
    }
}

/// <summary>The groups of a <see cref="PropertyGrid"/>, and above them what moves the line between the names and the values.</summary>
internal sealed partial class PropertyRows : Visual, ISplit
{
    private readonly PropertyGrid _grid;
    private readonly ForEach<string, string> _groups;
    private readonly SplitterHandle _handle;
    private readonly If _note;

    public PropertyRows(PropertyGrid grid)
    {
        _grid = grid;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_groups = new ForEach<string, string>(() => grid.GroupNames, static name => name, name => grid.CreateGroup(name.Peek())));
        AddChild(_note = new If(() => grid.FindsNothing, () => new TextBlock(() => UIStrings.Of(this).NoPropertyFound).Color(ThemeColor.InkSoft)));

        // It is above the rows.
        AddChild(_handle = new SplitterHandle(this, this));
    }

    /// <summary>Gets whether somebody has moved the line.</summary>
    public bool IsUsed { get; private set; }

    /// <summary>Gets where the line is, and how far it can go.</summary>
    [Bindable]
    private partial SplitterRoom Room { get; set; }

    bool ISplit.IsVertical => false;

    SplitterRoom ISplit.Room => Room;

    bool ISplit.CanMove => Room.CanMove && ((Binding)_grid.Bind.NameShare).CanBeWritten();

    bool ISplit.HasSeam => !_grid.FindsNothing;

    void ISplit.MoveTo(double length)
    {
        var room = Bind.Room.Peek();
        if (room.CanMove && !double.IsNaN(length) && ((Binding)_grid.Bind.NameShare).CanBeWritten())
        {
            IsUsed = true;
            _grid.NameShare = PropertyShape.GetShare(Scope!.Sizes, room.Total, Math.Clamp(length, room.Min, room.Max));
        }
    }

    (double Share, bool IsUsed) ISplit.Peek() => (_grid.Bind.NameShare.Peek(), IsUsed);

    void ISplit.GoBack((double Share, bool IsUsed) before, double moved)
    {
        if (_grid.Bind.NameShare.Peek() == moved && ((Binding)_grid.Bind.NameShare).CanBeWritten())
        {
            (_grid.NameShare, IsUsed) = before;
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        _ = context.Measure(_handle, context.Constraints);
        var groups = context.Measure(_groups, context.Constraints);
        return groups.Union(context.Measure(_note, context.Constraints));
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var (bounds, sizes) = (context.Bounds, Scope!.Sizes);
        var seam = context.Measure(_handle, new LayoutConstraints(bounds.Size)).Natural.Width;
        context.Arrange(_groups, bounds, HorizontalAlignment.Stretch, VerticalAlignment.Top);
        context.Arrange(_note, bounds, HorizontalAlignment.Start, VerticalAlignment.Top);

        // The line lies in the middle of the gap between a name and its value.
        var end = context.Round(PropertyShape.GetNameEnd(sizes, bounds.Width, _grid.NameShare) + ((PropertyShape.Gap - seam) / 2));
        var reach = context.Round((PropertyShape.Gap - seam) / 2);
        var height = _groups.Size.Height;
        context.Arrange(_handle, new RectF64(end - reach, 0, end + seam + reach, height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        var (least, most) = PropertyShape.GetLimits(sizes, bounds.Width);
        Room = new SplitterRoom(PropertyShape.GetNameEnd(sizes, bounds.Width, _grid.NameShare), bounds.Width, least, most, seam);
    }
}
