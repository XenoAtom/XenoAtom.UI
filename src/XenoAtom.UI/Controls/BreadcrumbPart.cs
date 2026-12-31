// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A place in a <see cref="Breadcrumb"/>, with the arrow that leads to it. The breadcrumb makes it, and <see cref="Skin.GetBreadcrumbPart"/> draws it.</summary>
public sealed partial class BreadcrumbPart : Pressable
{
    private readonly Breadcrumb _owner;
    private readonly TextBlock? _label;

    internal BreadcrumbPart(Breadcrumb owner, bool isMore)
    {
        (_owner, IsMore) = (owner, isMore);
        if (!isMore)
        {
            AddChild(_label = new TextBlock { MaxLines = 1, Trimming = TextTrimming.End }.Text(() => _owner.GetText(this)));
        }
    }

    /// <summary>Gets whether it is the outer place. It has no arrow before it.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool IsFirst { get; internal set; }

    /// <summary>Gets whether it is where somebody is.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool IsLast { get; internal set; }

    /// <summary>Gets whether it stands for the places that have no room. It has an icon instead of a <see cref="Label"/>, and opens a menu with them.</summary>
    public bool IsMore { get; }

    /// <summary>Gets the icon of the place, or <see langword="null"/>.</summary>
    public IconData? Icon => IsMore ? null : _owner.GetIcon(this);

    /// <summary>Gets the visual with the name, or <see langword="null"/> when <see cref="IsMore"/>. A renderer gives it its place and draws it.</summary>
    public Visual? Label => _label;

    /// <summary>Gets or sets what the breadcrumb keeps for the part.</summary>
    internal object? Slot { get; set; }

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <inheritdoc/>
    protected override void OnPress() => _owner.Press(this);

    /// <inheritdoc/>
    /// <remarks>It stands in a row, where a pointer that moves would leave a trail.</remarks>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetBreadcrumbPart(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = IsMore ? Role.Button : Role.Link;
        semantics.Name = IsMore ? UIStrings.Of(this).More : _owner.GetText(this);
        semantics.Actions |= SemanticActions.Press;
        if (IsLast)
        {
            semantics.States |= SemanticStates.Selected;
        }
    }
}
