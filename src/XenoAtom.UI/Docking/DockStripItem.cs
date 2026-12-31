// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Docking;

/// <summary>The icon of a tool in a strip at the edge of a <see cref="DockView"/>. The view makes it, and <see cref="Skin.GetDockStripItem"/> draws it.</summary>
public sealed partial class DockStripItem : Pressable
{
    private readonly DockView _view;

    internal DockStripItem(DockView view, DockPane pane)
    {
        (_view, Pane) = (view, pane);
        AddChild(BusyPart = new Spinner().IsVisible(() => pane.IsBusy));
        this.Tooltip(() => pane.Badge is { Length: > 0 } badge ? $"{pane.Title} ({badge})" : pane.Title);
        this.ContextMenu(() => view.CreateMenu(pane));
    }

    /// <summary>Gets the tool.</summary>
    public DockPane Pane { get; }

    /// <summary>Gets whether the user sees the tool now.</summary>
    [Bindable]
    public partial bool IsOpen { get; internal set; }

    /// <summary>Gets the spinner that is in the place of the icon while the tool is busy, and not visible otherwise. A renderer gives it its place and draws it.</summary>
    public Visual BusyPart { get; }

    /// <inheritdoc/>
    internal override bool IsFocusedByPress => false;

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <inheritdoc/>
    protected override int FadingStates => base.FadingStates | (IsOpen ? 4 : 0);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetDockStripItem(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.ToggleButton;
        semantics.Name = Pane.Title;
        semantics.Value = Pane.Badge;
        semantics.Actions |= SemanticActions.Press | SemanticActions.Toggle;
        semantics.Toggle = IsOpen ? SemanticToggle.On : SemanticToggle.Off;
    }

    /// <inheritdoc/>
    protected override void OnPress() => _view.UseStrip(this);
}
