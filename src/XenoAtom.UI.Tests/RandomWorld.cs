// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A change of a <see cref="RandomWorld"/>. Each number is taken modulo what is possible, so it means something in each world.</summary>
internal readonly record struct RandomAction(int Kind, int Target, int What, int Value);

/// <summary>Says what a window contains, and changes this together with a window that shows it.</summary>
internal sealed class RandomWorld
{
    private const int MaxNodes = 60;

    private static readonly Theme[] s_themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato, Theme.Nocturne with { Density = Density.Compact }];

    private static readonly double[] s_lengths = [double.NaN, 0, 7.3, 20, 45.5, 90, 400];

    /// <summary>What can be set on each visual. A value is a small number.</summary>
    private static readonly (string Name, int Count, Action<Visual, int> Set)[] s_properties =
    [
        ("Own", 6, static (visual, value) => SetOwn(visual, value)),
        ("Margin", 5, static (visual, value) => visual.Margin = new InsetsF64(value * .7, value)),
        ("HorizontalAlignment", 5, static (visual, value) => visual.HorizontalAlignment = (HorizontalAlignment)value),
        ("VerticalAlignment", 5, static (visual, value) => visual.VerticalAlignment = (VerticalAlignment)value),
        ("Width", 7, static (visual, value) => visual.Width = s_lengths[value]),
        ("Height", 7, static (visual, value) => visual.Height = s_lengths[value]),
        ("MinWidth", 5, static (visual, value) => visual.MinWidth = value * 11.1),
        ("MinHeight", 5, static (visual, value) => visual.MinHeight = value * 8),
        ("MaxWidth", 7, static (visual, value) => visual.MaxWidth = s_lengths[value]),
        ("MaxHeight", 7, static (visual, value) => visual.MaxHeight = s_lengths[value]),
        ("Grow", 4, static (visual, value) => visual.Grow = value == 0 ? double.NaN : value - 1),
        ("Shrink", 4, static (visual, value) => visual.Shrink = value == 0 ? double.NaN : value - 1),
        ("IsVisible", 3, static (visual, value) => visual.IsVisible = value != 1),
        ("ClipToBounds", 2, static (visual, value) => visual.ClipToBounds = value == 1),
        ("IsEnabled", 2, static (visual, value) => visual.IsEnabled = value == 0),
        ("FlowDirection", 3, static (visual, value) => visual.FlowDirection = (FlowDirection)value),
        ("Place", 40, static (visual, value) => SetPlace(visual.Parent as Panel, visual, value)),
        ("TextKind", 9, static (visual, value) => _ = visual is TextBlock text ? text.Kind = (TextKind)value : default),
        ("Theme", 4, static (visual, value) => visual.Use(s_themes[value])),
        ("ButtonStyle", 20, static (visual, value) => visual.Use(new ButtonStyle { Height = 10 + value })),
        ("Skin", 2, static (visual, value) => visual.Use(value == 0 ? new Skin() : new DraftSkin())),
    ];

    /// <summary>Gets the number of the property that says where a visual is in its panel.</summary>
    public static int PlaceProperty { get; } = Array.FindIndex(s_properties, static property => property.Name == "Place");

    private RandomNode _root = new(0);
    private SizeF64 _size = new(300, 300);

    // What lies above the window, in the order in which it was opened. An application closes a layer when its visual is not there any more.
    private readonly List<(RandomNode Node, int Side, int Content)> _layers = [];

    /// <summary>Gets the pixels of the display in one unit.</summary>
    public double Scale { get; set; } = 1;

    /// <summary>Gets the visual that shows the tree.</summary>
    public Visual? Shown { get; private set; }

    public RandomWorld Copy()
    {
        var copy = new RandomWorld { _root = _root.Copy(), _size = _size, Scale = Scale };
        var (mine, others) = (All(), copy.All());
        copy._layers.AddRange(_layers.Select(layer => (others[mine.IndexOf(layer.Node)], layer.Side, layer.Content)));
        return copy;
    }

    /// <summary>Opens the layers in an application that has just started, after its first frame.</summary>
    public void OpenLayers()
    {
        var layers = _layers.ToArray();
        _layers.Clear();
        foreach (var (node, side, content) in layers)
        {
            OpenLayer(node, side, content);
        }
    }

    /// <summary>Gets the size of the window. As each system does it, it is a number of whole pixels.</summary>
    private SizeF64 Size => new(Math.Round(_size.Width * Scale) / Scale, Math.Round(_size.Height * Scale) / Scale);

    public Window CreateWindow() => new("Test") { Width = Size.Width, Height = Size.Height, Content = Shown = _root.Create() };

    /// <summary>Changes the tree, and what an application shows of it.</summary>
    /// <returns>What it was.</returns>
    public string Apply(RandomAction action, TestApplication? app)
    {
        var all = All();
        var panels = all.Where(static node => node.HasChildren).ToList();
        var panel = panels[action.Target % panels.Count];
        switch (action.Kind % 16)
        {
            case 0 or 1 or 2 or 3 when all.Count < MaxNodes:
                var (kind, index) = (action.What % RandomNode.KindCount, action.Value % (panel.Children.Count + 1));
                panel.Insert(index, new RandomNode(kind));
                return $"insert a {RandomNode.GetName(kind)} at {index} of {all.IndexOf(panel)}";
            case 4:
                if (panel.Children.Count == 0)
                {
                    return "nothing";
                }

                index = action.Value % panel.Children.Count;
                var removed = new List<RandomNode>();
                panel.Children[index].AddTo(removed);
                panel.RemoveAt(index);
                _layers.RemoveAll(layer => removed.Contains(layer.Node));
                return $"remove {index} of {all.IndexOf(panel)}";
            case 5:
                _size = new SizeF64(20 + (action.What % 380), 20 + (action.Value % 380));
                app?.Resize(Size);
                return $"resize to {_size}";
            case 15:
                var owner = all[action.Target % all.Count];
                var (side, content) = (action.What % 4, action.Value % 3);
                if (app is not null)
                {
                    OpenLayer(owner, side, content);
                }
                else
                {
                    _layers.Add((owner, side, content));
                }

                return $"open a layer at {all.IndexOf(owner)}, on the side {side}, with {content}";
            case 14:
                Scale = (action.What % 5) switch { 0 => 1, 1 => 1.25, 2 => 1.5, 3 => 1.75, _ => 2 };
                app?.FindWindow("Test").SetScale(Scale);
                app?.Resize(Size);
                return $"scale by {Scale}";
            case 6 or 7 when panel.Children.Count > 1:
                var (from, to) = (action.What % panel.Children.Count, action.Value % panel.Children.Count);
                panel.Move(from, to);
                return $"move {from} to {to} in {all.IndexOf(panel)}";
            default:
                var node = all[action.Target % all.Count];
                // What only one type has counts more, because it changes the tree.
                var place = action.What % 4 == 0 ? RandomNode.Own : action.What / 4 % s_properties.Length;
                var (name, count, set) = s_properties[place];
                node.Set(place, set, action.Value % count);
                return $"set {name} of {all.IndexOf(node)}, a {RandomNode.GetName(node.Kind)}, to {action.Value % count}";
        }
    }

    private List<RandomNode> All()
    {
        var all = new List<RandomNode>();
        _root.AddTo(all);
        return all;
    }

    private void OpenLayer(RandomNode node, int side, int content)
    {
        if (node.Visual is not { Window: not null, IsEffectivelyVisible: true } owner)
        {
            return;
        }

        var opened = (node, side, content);
        var layer = new Layer
        {
            Content = content switch
            {
                0 => new TextBlock(RandomNode.GetText(2)),
                1 => new Probe(60, 40) { Fill = ThemeColor.Fault },
                _ => new Plate(new Button("Go")),
            },
            Anchor = owner,
            Side = (Hosting.PopupSide)side,
        };
        layer.Closed += _ => _layers.Remove(opened);
        _layers.Add(opened);
        layer.Open(owner);
    }

    /// <summary>Gives a visual a place in a panel that has some.</summary>
    public static void SetPlace(Panel? panel, Visual visual, int value)
    {
        switch (panel)
        {
            case Grid grid:
                grid.Cell(value % 4, value / 4 % 5, 1 + (value / 20), 1 + (value % 3 / 2), visual);
                break;
            case DockLayout dock:
                _ = (value % 5) switch { 0 => dock.Center(visual), 1 => dock.Left(visual), 2 => dock.Top(visual), 3 => dock.Right(visual), _ => dock.Bottom(visual) };
                break;
        }
    }

    /// <summary>What only one type has.</summary>
    private static void SetOwn(Visual visual, int value)
    {
        switch (visual)
        {
            case VStack stack:
                (stack.Spacing, stack.Padding) = (value * 1.3, new InsetsF64(value, 0));
                break;
            case HStack stack:
                (stack.Spacing, stack.Padding) = (value * 1.3, new InsetsF64(0, value * .9));
                break;
            case WrapStack stack:
                (stack.Spacing, stack.LineSpacing, stack.IsVertical) = (value * 1.3, value, value % 2 == 1);
                break;
            case Grid grid:
                (grid.ColumnSpacing, grid.RowSpacing) = (value, value % 5 == 4 ? -value : value * .7);
                grid.Columns([.. Enumerable.Range(0, value % 4).Select(i => (i + value) % 3 == 0 ? Track.Auto : Track.Share(1 + i))]);
                grid.Rows([.. Enumerable.Range(0, value % 3).Select(i => ((i + value) % 4) switch { 0 => Track.Share(1), 1 => Track.Fixed(9.7 * value), 2 => Track.Auto.Max(40), _ => Track.Auto })]);
                break;
            case Panel panel:
                panel.Padding = new InsetsF64(value);
                break;
            case TextBlock text:
                text.Text = RandomNode.GetText(value);
                break;
            case Probe probe:
                (probe.Wanted, probe.Fill) = (new SizeF64(5 + (value * 9.7), 21 - (value * 3)), value % 2 == 0 ? ThemeColor.Accent : ThemeColor.Signal);
                break;
            case Button button:
                button.Kind = (ButtonKind)(value % 4);
                break;
        }
    }
}

/// <summary>One visual of a <see cref="RandomWorld"/>.</summary>
internal sealed class RandomNode(int kind)
{
    /// <summary>The place of the property that means something else for each type.</summary>
    public const int Own = 0;

    private const int FirstStructure = 7;
    private const int LastStructure = 11;

    private static readonly string[] s_names = ["VStack", "HStack", "ZStack", "TextBlock", "Probe", "Button", "Plate", "If", "ComputedVisual", "Component", "ForEach", "ForEach in a row", "Grid", "DockLayout", "WrapStack"];

    private readonly SortedDictionary<int, (Action<Visual, int> Set, int Value)> _properties = [];

    // What a structure depends on: a number, and the items of a list.
    private readonly State<int> _own = new(0);
    private readonly BindableList<RandomNode> _items = [];
    private Visual? _visual;

    // The panel around the children. A structure can make it again.
    private Panel? _panel;

    public static int KindCount => s_names.Length;

    public int Kind => kind;

    /// <summary>Gets the visual that shows it now, or the last one that did.</summary>
    public Visual? Visual => _visual;

    public List<RandomNode> Children { get; } = [];

    public bool HasChildren => kind is not (3 or 4 or 5);

    private bool IsStructure => kind is >= FirstStructure and <= LastStructure;

    private bool IsList => kind is 10 or 11;

    public static string GetName(int kind) => s_names[kind];

    public static string GetText(int value) => string.Join(' ', Enumerable.Range(0, 1 + (value * 2)).Select(static i => new string((char)('a' + i), 1 + (i % 5))));

    public void AddTo(List<RandomNode> all)
    {
        all.Add(this);
        Children.ForEach(child => child.AddTo(all));
    }

    public RandomNode Copy()
    {
        var copy = new RandomNode(kind);
        foreach (var (place, property) in _properties)
        {
            copy._properties.Add(place, property);
        }

        copy._own.Value = _own.Peek();
        copy.Children.AddRange(Children.Select(static child => child.Copy()));
        copy._items.AddRange(copy.Children);
        return copy;
    }

    public Visual Create()
    {
        _visual = kind switch
        {
            0 => _panel = CreateStack(),
            1 => _panel = new HStack(CreateChildren()),
            2 => _panel = new ZStack(CreateChildren()),
            3 => new TextBlock(GetText(2)),
            4 => new Probe(20, 9),
            5 => new Button(GetText(1)),
            6 => new Plate(_panel = CreateStack()),
            7 => new If(() => _own.Value % 3 != 1, () => _panel = CreateStack(), static () => "else").KeepsContent(() => _own.Value >= 3),
            8 => new ComputedVisual(() => (_own.Value % 3) switch
            {
                0 => _panel = CreateStack(),
                1 => _panel = new HStack(CreateChildren()),
                _ => null,
            }),
            9 => new RandomComponent(() => _panel = CreateStack()),
            10 => new ForEach<RandomNode, RandomNode>(_items, static node => node, static node => node.Value.Create()),
            12 => _panel = CreateGrid(),
            13 => _panel = Place(new DockLayout()),
            14 => _panel = new WrapStack(CreateChildren()),
            _ => new ForEach<RandomNode, RandomNode>(() => _items.Where(_ => _own.Value != 1), static node => node, static node => node.Value.Create(), new HStack { Spacing = 3 }),
        };
        foreach (var (place, (set, value)) in _properties)
        {
            if (place != Own || !IsStructure)
            {
                set(_visual, value);
            }
        }

        return _visual;
    }

    public void Insert(int index, RandomNode child)
    {
        Children.Insert(index, child);
        _items.Insert(index, child);
        if (!IsList)
        {
            _panel?.Insert(index, child.Create());
            child.SetPlace(_panel);
        }
    }

    public void RemoveAt(int index)
    {
        Children.RemoveAt(index);
        _items.RemoveAt(index);
        if (!IsList && _panel is { } panel)
        {
            panel.Remove(panel.Children[index]);
        }
    }

    public void Move(int from, int to)
    {
        var child = Children[from];
        Children.RemoveAt(from);
        Children.Insert(to, child);
        _items.Move(from, to);
        if (!IsList && _panel is { } panel)
        {
            var visual = panel.Children[from];
            panel.Remove(visual);
            panel.Insert(to, visual);
            child.SetPlace(panel);
        }
    }

    public void Set(int place, Action<Visual, int> set, int value)
    {
        _properties[place] = (set, value);
        if (place == Own && IsStructure)
        {
            _own.Value = value;
        }
        else if (_visual is not null)
        {
            set(_visual, value);
        }
    }

    /// <summary>Says where the visual is in a panel that has places.</summary>
    private void SetPlace(Panel? panel)
    {
        var place = _properties.TryGetValue(RandomWorld.PlaceProperty, out var property) ? property.Value : 0;
        RandomWorld.SetPlace(panel, _visual!, place);
    }

    private Grid CreateGrid() => Place(new Grid { ColumnSpacing = 2 }.Columns(Track.Auto, Track.Share(1), Track.Share(2).Min(10).Max(70)).Rows(Track.Share(1), Track.Fixed(13.3)));

    private T Place<T>(T panel)
        where T : Panel
    {
        foreach (var child in Children)
        {
            panel.Add(child.Create());
            child.SetPlace(panel);
        }

        return panel;
    }

    // A structure calls this in its run, and must not depend on the list of the model.
    private VStack CreateStack() => new(CreateChildren());

    private Visual[] CreateChildren() => [.. Children.Select(static child => child.Create())];

    private sealed class RandomComponent(Func<Visual> build) : Component
    {
        protected override Visual Build() => build();
    }
}
