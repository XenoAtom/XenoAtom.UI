// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>The times from which somebody can choose in a <see cref="TimePicker"/>.</summary>
internal sealed class TimeList : ItemsView<TimeOnly, TimeOnly>
{
    // How many times are seen after the current one, so that it is in the middle.
    private const int RowsAfter = 4;

    private readonly BindableList<TimeOnly> _times;
    private readonly Action<TimeOnly> _choose;
    private TimeText? _text;
    private bool _isPressed;

    public TimeList(Action<TimeOnly> choose) : this([], choose)
    {
    }

    private TimeList(BindableList<TimeOnly> times, Action<TimeOnly> choose) : base(new ListItems<TimeOnly>(times), static time => time)
    {
        (_times, _choose) = (times, choose);
        Activated += (_, e) => choose(e.Value);
    }

    /// <summary>Shows the times.</summary>
    /// <param name="text">How they are written.</param>
    /// <param name="chosen">The time of the field. When a row has it, it is the selected one.</param>
    /// <param name="near">The time to which the keys go: to its row, or to the last one before it.</param>
    /// <param name="first">The first time.</param>
    /// <param name="last">The last time that there can be.</param>
    /// <param name="step">The time between two of them.</param>
    public void Show(TimeText text, TimeOnly? chosen, TimeOnly near, TimeOnly first, TimeOnly last, TimeSpan step)
    {
        _text = text;
        _times.Clear();
        var index = 0;
        var ticks = Math.Max(step.Ticks, TimeSpan.TicksPerMinute);
        for (var time = first.Ticks; time <= last.Ticks; time += ticks)
        {
            index = time <= near.Ticks ? _times.Count : index;
            _times.Add(new TimeOnly(time));
            if (ticks > last.Ticks - time)
            {
                // A very long step would go beyond all numbers.
                break;
            }
        }

        Sync();
        ShowChosen(chosen);
        if (_times.Count > 0)
        {
            GoTo(index);
        }
    }

    /// <summary>Selects the row with a time, when there is one. The current row stays.</summary>
    public void ShowChosen(TimeOnly? chosen)
    {
        if (chosen is { } value && _times.Contains(value))
        {
            Selection.Set(value);
        }
        else
        {
            Selection.Clear();
        }
    }

    /// <summary>Gets the keyboard, and shows the current time with others before and after it.</summary>
    public void TakeKeyboard()
    {
        Focus();
        if (Bind.CurrentIndex.Peek() is >= 0 and var current)
        {
            ScrollTo(Math.Min(current + RowsAfter, _times.Count - 1), Motion.None);
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin) => skin.GetListView(this);

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<TimeOnly> item)
    {
        var row = new ListRow(this);
        row.SetContent(new TextBlock(() => _text!.Write(item.Value)) { Kind = TextKind.Numeric });
        return row;
    }

    /// <inheritdoc/>
    private protected override string? GetDefaultText(TimeOnly item) => _text!.Write(item);

    /// <inheritdoc/>
    private protected override bool OnRowPressed(ItemRow row, in PointerEvent e)
    {
        _isPressed = true;
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        // A finger has pressed the row only when it goes up without having scrolled.
        base.OnPointerReleased(ref e);
        if (_isPressed && e.Button == PointerButton.Left)
        {
            (_isPressed, e.IsHandled) = (false, true);
            if (e.IsInside)
            {
                ChooseCurrent();
            }
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        _isPressed = false;
        base.OnPointerCanceled();
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e is { Key: Key.Space, Modifiers: KeyModifiers.None } && !IsTyping(e.Time))
        {
            e.IsHandled = true;
            if (!e.IsRepeat)
            {
                ChooseCurrent();
            }

            return;
        }

        base.OnKeyDown(ref e);
    }

    private void ChooseCurrent()
    {
        if (TryGetCurrent(out var time))
        {
            _choose(time);
        }
    }
}
