// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Docking;

/// <summary>The end of the row of tabs of a group: what the open pane brings itself, and the buttons of the view.</summary>
internal sealed partial class DockHead : Visual
{
    private const double Gap = 2;

    // With less room nobody can use a field in it.
    private const double LeastTools = 60;

    private readonly Button _pin;
    private readonly Button _menu;
    private Visual? _tools;

    /// <param name="view">The view.</param>
    /// <param name="getPane">Gets the open pane of the group.</param>
    public DockHead(DockView view, Func<DockPane?> getPane)
    {
        _pin = Create(Icons.Pin, static strings => strings.PinPane, _ => view.Unfold(getPane()));
        _menu = Create(Icons.MoreVertical, static strings => strings.PaneMenu, button =>
        {
            if (getPane() is { } pane)
            {
                view.CreateMenu(pane).Open(button);
            }
        });
        AddChild(_pin);
        AddChild(_menu);

        Button Create(IconData icon, Func<UIStrings, string> getName, Action<Button> act)
        {
            var button = new Button(new Icon(icon)) { Kind = ButtonKind.Quiet, IsTool = true };
            button.Name(() => getName(UIStrings.Of(this)));
            button.Tooltip(() => getName(UIStrings.Of(this)));
            button.Clicked += (_, _) => act(button);
            return button;
        }
    }

    [Bindable(Kind = PropertyKind.Picture)]
    private partial bool HasMenu { get; set; } = true;

    [Bindable(Kind = PropertyKind.Picture)]
    private partial bool HasTools { get; set; } = true;

    /// <summary>Gets or sets where the group is.</summary>
    [Bindable]
    public partial DockGround? Ground { get; set; }

    /// <summary>Gets what the open pane brings, as it is shown.</summary>
    public Visual? Tools => _tools;

    /// <summary>Shows what belongs to the open pane.</summary>
    /// <param name="tools">What it brings, or <see langword="null"/>.</param>
    /// <param name="isAbove">Whether the group is folded, and above the others now.</param>
    public void Show(Visual? tools, bool isAbove)
    {
        _pin.IsVisible = isAbove;
        if (!ReferenceEquals(tools, _tools))
        {
            Release();
            if (tools is not null)
            {
                // The pane was in another group before.
                (tools.Parent as DockHead)?.Release();
                InsertChild(0, tools);
                _tools = tools;
            }
        }
    }

    private void Release()
    {
        if (_tools is { } old)
        {
            _tools = null;
            RemoveChild(old);
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (least, natural, height) = (0d, 0d, 0d);
        foreach (var child in Children)
        {
            var size = context.Measure(child, LayoutConstraints.Unbounded);
            if (!child.IsCollapsed)
            {
                var gap = context.Round(Gap);
                least += (ReferenceEquals(child, _tools) ? 0 : size.Natural.Width) + gap;
                natural += size.Natural.Width + gap;
                height = Math.Max(height, size.Natural.Height);
            }
        }

        return new SizeHints { Min = new SizeF64(least, height), Natural = new SizeF64(natural, height), ShrinkX = 1 };
    }

    /// <inheritdoc/>
    internal override bool ShowsChild(Visual child) => ReferenceEquals(child, _menu) ? HasMenu : !ReferenceEquals(child, _tools) || HasTools;

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        // Without room for all, first what the pane brings goes, and then the menu, which is also at the tab.
        _ = Children;
        var (right, gap) = (context.Bounds.Width, context.Round(Gap));
        var (menu, pin) = (Measure(context, _menu).Natural.Width + gap, _pin.IsCollapsed ? 0 : Measure(context, _pin).Natural.Width + gap);
        // Alone it can be cut off a little, but the keyboard does not go to one that nobody sees.
        HasMenu = _pin.IsCollapsed ? right * 2 >= menu : FitsInto(menu + pin, right);
        Place(context, _menu, HasMenu ? menu - gap : 0, ref right, gap);
        Place(context, _pin, Math.Max(0, pin - gap), ref right, gap);
        if (_tools is { } tools)
        {
            var hints = Measure(context, tools);
            HasTools = FitsInto(Math.Min(hints.Natural.Width, Math.Max(hints.Min.Width, LeastTools)) + gap, right);
            Place(context, tools, HasTools ? Math.Min(hints.Natural.Width, right - gap) : 0, ref right, gap);
        }

        static SizeHints Measure(ArrangeContext context, Visual child) => context.Measure(child, new LayoutConstraints(double.PositiveInfinity, context.Bounds.Height));

        static void Place(ArrangeContext context, Visual child, double width, ref double right, double gap)
        {
            width = Math.Min(width, Math.Max(0, right));
            context.Arrange(child, width > 0 ? new RectF64(right - width, 0, right, context.Bounds.Height) : default, HorizontalAlignment.Stretch, VerticalAlignment.Center);
            right -= width > 0 ? width + gap : 0;
        }
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        foreach (var child in Children)
        {
            if (ShowsChild(child))
            {
                context.Draw(child);
            }
        }
    }
}
