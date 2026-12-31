// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The rows in the open list of a <see cref="ComboBox"/>. The field has the keyboard, and gives the list the keys that go through it.</summary>
internal sealed class ComboList : ItemsView<int, int>
{
    private readonly ComboPart _part;

    public ComboList(ComboPart part, ComboItems items) : base(items, static choice => choice)
    {
        _part = part;
        SelectionMode = SelectionMode.None;
    }

    /// <inheritdoc/>
    protected internal override bool IsFocusable => false;

    /// <summary>Shows what was found, and makes a choice the current one.</summary>
    /// <param name="choice">The choice, or -1 for none. Then the list begins with its first row.</param>
    public void Show(int choice)
    {
        if (choice >= 0 && IndexOf(choice) is >= 0 and var index)
        {
            GoTo(index);
            return;
        }

        Sync();
        SetCurrentIndex(-1);
        if (Bind.RowCount.Peek() > 0)
        {
            ScrollTo(0, Motion.None);
        }
    }

    public void Go(Key key) => GoWithKey(key);

    /// <summary>Goes to a row that somebody presses.</summary>
    public void GoTo(ComboRow row)
    {
        if (row.Bind.Index.Peek() is >= 0 and var index)
        {
            SetCurrentIndex(index);
        }
    }

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<int> item) => new ComboRow(this, _part, item);

    /// <inheritdoc/>
    private protected override string? GetDefaultText(int item) => _part.Combo.GetChoiceText(item);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin) => skin.GetListView(this);
}

/// <summary>The plate with the list. It follows the choices, and closes when nobody can choose any more.</summary>
internal sealed class ComboPanel : Visual, ILiesOver
{
    private readonly ComboPart _part;
    private Run? _update;

    public ComboPanel(ComboPart part, ComboList list)
    {
        _part = part;
        SetOnlyChild(new FloatPlate(list) { HorizontalAlignment = HorizontalAlignment.Stretch });
    }

    /// <inheritdoc/>
    public bool HasReason => _part.HasReason;

    /// <inheritdoc/>
    protected override void OnAttached() => _update = SystemWindow!.Queue.Add(_part.Update);

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _update?.Dispose();
        _update = null;
    }

    // It stands below the field, and not over it.
    (double Line, double SmallestHeight) ILiesOver.GetLine(double height, double anchorHeight) => default;

    void ILiesOver.OnPlaced(double shift)
    {
    }
}
