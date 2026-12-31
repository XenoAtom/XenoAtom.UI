// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Docking;

/// <summary>The end of the row of tabs of a group: what the open pane brings itself, and the buttons of the view.</summary>
internal sealed class DockHead : Visual
{
    private const double Gap = 2;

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
    protected override void OnArrange(ArrangeContext context)
    {
        // The buttons are at the end, and the tools of the pane get what is left.
        var (right, gap) = (context.Bounds.Width, context.Round(Gap));
        var children = Children;
        for (var i = children.Length - 1; i >= 0; i--)
        {
            var child = children[i];
            var width = context.Measure(child, new LayoutConstraints(double.PositiveInfinity, context.Bounds.Height)).Natural.Width;
            width = child.IsCollapsed ? 0 : Math.Min(width, Math.Max(0, right - gap));
            context.Arrange(child, new RectF64(right - width, 0, right, context.Bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
            right -= child.IsCollapsed ? 0 : width + gap;
        }
    }
}
