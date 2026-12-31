// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A day in the month of a <see cref="DatePicker"/>. The month makes it, and <see cref="Skin.GetCalendarDay"/> draws it. In another month it is another day.</summary>
public sealed partial class CalendarDay : Pressable
{
    private readonly MonthPanel _month;
    private readonly TextBlock _label;

    internal CalendarDay(MonthPanel month)
    {
        _month = month;
        AddChild(_label = new TextBlock { Kind = TextKind.Numeric, MaxLines = 1, Wrapping = TextWrapping.NoWrap });
    }

    /// <summary>Gets the date.</summary>
    [Bindable]
    public partial DateOnly Date { get; private set; }

    /// <summary>Gets whether it is in the month that is shown, and not in the one before or after it.</summary>
    [Bindable]
    public partial bool IsInMonth { get; private set; }

    /// <summary>Gets whether it is the day of now.</summary>
    [Bindable]
    public partial bool IsToday { get; private set; }

    /// <summary>Gets whether it is the date that the field has.</summary>
    [Bindable]
    public partial bool IsChosen { get; private set; }

    /// <summary>Gets the visual with the number. A renderer gives it its place and draws it.</summary>
    public Visual Label => _label;

    /// <inheritdoc/>
    /// <remarks>The arrows go from one day to the others.</remarks>
    internal override bool IsFocusStop => _month.IsCurrent(this);

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <summary>Makes it another day.</summary>
    internal void Set(DateOnly date, string text, bool isInMonth, bool isToday, bool isChosen, bool isEnabled)
    {
        (Date, IsInMonth, IsToday, IsChosen, IsEnabled, IsVisible) = (date, isInMonth, isToday, isChosen, isEnabled, true);
        _label.Text = text;
    }

    /// <inheritdoc/>
    protected override void OnPress() => _month.Take(this);

    /// <inheritdoc/>
    /// <remarks>It stands in a row, where a pointer that moves would leave a trail.</remarks>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetCalendarDay(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.ListItem;
        semantics.Name = _month.GetName(Date);
        semantics.Help = IsToday ? UIStrings.Of(this).Today : null;
        semantics.Actions |= SemanticActions.Press;
        if (IsChosen)
        {
            semantics.States |= SemanticStates.Selected;
        }
    }
}
