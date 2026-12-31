// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Docking;

/// <summary>The icons at an edge: the tools of this side and of the top from the top on, and those of the bottom from the bottom on.</summary>
internal sealed partial class DockStrip : Visual
{
    private const double Gap = 2;
    private const double Side = 3;

    private readonly Button _more;
    private readonly Menu _menu = new();
    private readonly DockView _view;

    public DockStrip(DockView view)
    {
        _view = view;
        FocusScope = FocusScope.Group;
        _more = new Button(new Icon(Icons.More)) { Kind = ButtonKind.Quiet, IsTool = true }.Name(() => UIStrings.Of(this).AllTools).Tooltip(() => UIStrings.Of(this).AllTools);
        _more.Clicked += (_, _) => OpenAll();
    }

    /// <summary>Gets or sets how many of the icons stand at the top.</summary>
    [Bindable]
    private partial int UpperCount { get; set; }

    /// <summary>Gets or sets how many have room.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    private partial int ShownCount { get; set; }

    /// <summary>Gets the width of a strip.</summary>
    public static double GetWidth(ArrangeContext context) => context.Round(TimbreDockStripItem.GetSide(context.Sizes) + (2 * Side));

    /// <summary>Shows icons.</summary>
    /// <param name="upper">Those at the top.</param>
    /// <param name="lower">Those at the bottom.</param>
    public void Show(List<DockStripItem> upper, List<DockStripItem> lower)
    {
        var next = new Visual[upper.Count + lower.Count + 1];
        for (var i = 0; i < next.Length - 1; i++)
        {
            next[i] = i < upper.Count ? upper[i] : lower[i - upper.Count];
        }

        next[^1] = _more;
        SetChildren(next);
        UpperCount = upper.Count;
    }

    /// <summary>Lets go of the icons that another strip shows next.</summary>
    public void Remove(List<DockStripItem> icons)
    {
        foreach (var icon in icons)
        {
            if (ReferenceEquals(icon.Parent, this))
            {
                RemoveChild(icon);
            }
        }
    }

    /// <inheritdoc/>
    internal override bool ShowsChild(Visual child) => ReferenceEquals(child, _more) ? ShownCount < Children.Length - 1 : UntrackedChildren.IndexOf(child) < ShownCount;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Name) = (Role.ToolBar, UIStrings.Of(this).AllTools);

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var items = Children[..^1];
        var (bounds, gap, side) = (context.Bounds, context.Round(Gap), context.Round(Side));
        var size = context.Round(TimbreDockStripItem.GetSide(context.Sizes));
        var room = (int)Math.Max(0, Math.Floor((bounds.Height - (2 * side) + gap) / (size + gap)));
        var count = items.Length <= room ? items.Length : Math.Max(0, room - 1);
        ShownCount = count;
        var upper = Math.Min(UpperCount, count);
        for (var i = 0; i < items.Length; i++)
        {
            var top = i < upper ? side + (i * (size + gap)) : bounds.Height - side - ((count - i) * (size + gap)) + gap;
            context.Arrange(items[i], i < count ? RectF64.FromSize(side, top, size, size) : default, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        // With all the others gone from the end, the button stands behind the upper ones.
        context.Arrange(_more, count < items.Length ? RectF64.FromSize(side, side + (upper * (size + gap)), size, size) : default, HorizontalAlignment.Center, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        // What slides out from below it is hidden here.
        context.Fill(context.Bounds, ThemeColor.Chassis);
        foreach (var child in Children)
        {
            if (ShowsChild(child))
            {
                context.Draw(child, ThemeColor.InkSoft);
            }
        }
    }

    private void OpenAll()
    {
        _menu.Clear();
        foreach (var child in UntrackedChildren)
        {
            if (child is DockStripItem item)
            {
                _menu.Add(new MenuItem(new Command(item.Pane.Bind.Title.Peek(), () => _view.UseStrip(item)) { Icon = item.Pane.Bind.Icon.Peek(), CheckedWhen = () => item.IsOpen }));
            }
        }

        _menu.Open(_more);
    }
}
