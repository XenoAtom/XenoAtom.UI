// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A place in a <see cref="NavigationList{T}"/>. The list makes it, and <see cref="Skin.GetNavigationRow"/> draws it. When it is scrolled away it gets another place.</summary>
public sealed class NavigationRow : ItemRow
{
    private readonly INavigationPlace _place;
    private readonly TextBlock _number;

    internal NavigationRow(ItemsView owner, INavigationPlace place) : base(owner)
    {
        _place = place;
        SetContent(new TextBlock(() => ShowsName ? Text : Icon is null ? StringInfo.GetNextTextElement(Text) : "") { MaxLines = 1, Trimming = TextTrimming.End });
        AddChild(_number = new TextBlock(() => NumberText ?? "") { MaxLines = 1 }.IsVisible(() => ShowsName));
        this.Tooltip(() => ShowsName ? null : Text);
    }

    /// <summary>Gets the name of the place.</summary>
    public string Text => _place.Text;

    /// <summary>Gets the icon of the place, or <see langword="null"/>.</summary>
    public IconData? Icon => _place.Icon;

    /// <summary>Gets whether the name begins behind the room for an icon. In a list with icons all names do, so that they stand below each other.</summary>
    public bool HasIconRoom => _place.HasIconRoom;

    /// <summary>Gets the number of the place as it is written, or <see langword="null"/>.</summary>
    public string? NumberText => _place.Number;

    /// <summary>Gets whether the number asks for something.</summary>
    public bool IsUrgent => _place.IsUrgent;

    /// <summary>Gets how deep the place is in others. The first level is 0.</summary>
    public int Level => _place.Level;

    /// <summary>Gets whether there is room for the name and the number.</summary>
    public bool ShowsName => _place.ShowsName;

    /// <summary>Gets the visual with the name. Where there is no room for it, it has the first letter of a place without an icon. A renderer gives it its place and draws it.</summary>
    public Visual Label => Content!;

    /// <summary>Gets the visual with the <see cref="NumberText"/>, which is empty without one, and not visible without <see cref="ShowsName"/>. A renderer gives it its place and draws it.</summary>
    public Visual NumberPart => _number;

    /// <inheritdoc/>
    internal override bool LetsActionsFloat => false;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetNavigationRow(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Name = Text;
        semantics.Value = NumberText;
    }
}

/// <summary>What a <see cref="NavigationRow"/> shows. The type of the places is only known to the list.</summary>
internal interface INavigationPlace
{
    string Text { get; }

    IconData? Icon { get; }

    bool HasIconRoom { get; }

    string? Number { get; }

    bool IsUrgent { get; }

    int Level { get; }

    bool ShowsName { get; }
}
