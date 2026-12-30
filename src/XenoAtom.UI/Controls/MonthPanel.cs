// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A month in which somebody goes from day to day and chooses one. It always has six weeks, so that nothing moves from one month to the next.</summary>
internal sealed partial class MonthPanel : Visual
{
    private const int Week = 7;
    private const int Weeks = 6;

    // Between two columns, and above the names of the days.
    private const double ColumnGap = 6;
    private const double TitleGap = 4;
    private const double TitleStart = 8;

    // How much of the height of a row the names of the days have.
    private const double NamesPart = 24.0 / 28;

    private readonly Action<DateOnly> _choose;
    private readonly TextBlock _title;
    private readonly Button _previous;
    private readonly Button _next;
    private readonly TextBlock[] _names = new TextBlock[Week];
    private readonly CalendarDay[] _days = new CalendarDay[Week * Weeks];
    private DateText? _text;
    private CalendarMonth _month;
    private (DateOnly? Chosen, DateOnly Today, DateOnly First, DateOnly Last) _look;

    // Where the keys are, and the day of the month that somebody wants while they go through the months.
    private DateOnly _current;
    private int _day;

    /// <summary>Initializes a new instance of the <see cref="MonthPanel"/> class.</summary>
    /// <param name="choose">Called with the date that somebody has chosen.</param>
    public MonthPanel(Action<DateOnly> choose)
    {
        _choose = choose;
        AddChild(_title = new TextBlock { Kind = TextKind.Subheading, MaxLines = 1, Trimming = TextTrimming.End });
        AddChild(_previous = CreateButton(Icons.ChevronLeft, -1).Name(() => UIStrings.Of(this).PreviousMonth));
        AddChild(_next = CreateButton(Icons.ChevronRight, 1).Name(() => UIStrings.Of(this).NextMonth));
        for (var i = 0; i < _names.Length; i++)
        {
            AddChild(_names[i] = new TextBlock { Kind = TextKind.Overline, Color = ThemeColor.InkFaint, MaxLines = 1, Wrapping = TextWrapping.NoWrap });
        }

        for (var i = 0; i < _days.Length; i++)
        {
            AddChild(_days[i] = new CalendarDay(this));
        }
    }

    /// <summary>Shows the month of a date.</summary>
    /// <param name="text">How dates are written.</param>
    /// <param name="chosen">The date of the field.</param>
    /// <param name="current">The date to which the keys go. It is inside of the limits.</param>
    /// <param name="today">The day of now.</param>
    /// <param name="first">The first date that somebody can choose.</param>
    /// <param name="last">The last one.</param>
    public void Show(DateText text, DateOnly? chosen, DateOnly current, DateOnly today, DateOnly first, DateOnly last)
    {
        if (!ReferenceEquals(_text, text))
        {
            _text = text;
            for (var i = 0; i < _names.Length; i++)
            {
                _names[i].Text = text.GetWeekday((DayOfWeek)(((int)text.FirstDayOfWeek + i) % Week));
            }
        }

        _look = (chosen, today, first, last);
        (_current, _day) = (current, text.GetDay(current));
        Fill(text.GetMonth(current));
    }

    /// <summary>Marks another date as the one of the field. The month and the current day stay.</summary>
    public void ShowChosen(DateOnly? chosen)
    {
        if (chosen != _look.Chosen)
        {
            _look.Chosen = chosen;
            Fill(_month);
        }
    }

    /// <summary>Gives the keyboard to the current day.</summary>
    public void TakeKeyboard() => FindDay(_current)?.Focus();

    /// <summary>Gets whether the keys are at a day.</summary>
    public bool IsCurrent(CalendarDay day) => day.Bind.IsVisible.Peek() && day.Bind.Date.Peek() == _current;

    /// <summary>Gets the whole name of a day.</summary>
    public string GetName(DateOnly date) => _text!.WriteLong(date);

    /// <summary>Somebody has chosen a day.</summary>
    public void Take(CalendarDay day) => _choose(day.Bind.Date.Peek());

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.List;
        semantics.Name = _title.Text;
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        var isShift = e.Modifiers == KeyModifiers.Shift;
        if (_text is not { } text || !(e.Modifiers == KeyModifiers.None || (isShift && e.Key is Key.PageUp or Key.PageDown)))
        {
            return;
        }

        var inWeek = (_current.DayNumber - _month.Start + GetOffset(_month)) % Week;
        inWeek = inWeek < 0 ? inWeek + Week : inWeek;
        var (part, steps) = e.Key switch
        {
            Key.Left => (DatePart.Day, IsRightToLeft ? 1 : -1),
            Key.Right => (DatePart.Day, IsRightToLeft ? -1 : 1),
            Key.Up => (DatePart.Day, -Week),
            Key.Down => (DatePart.Day, Week),
            Key.Home => (DatePart.Day, -inWeek),
            Key.End => (DatePart.Day, Week - 1 - inWeek),
            Key.PageUp => (isShift ? DatePart.Year : DatePart.Month, -1),
            Key.PageDown => (isShift ? DatePart.Year : DatePart.Month, 1),
            _ => (DatePart.Hour, 0),
        };
        if (part == DatePart.Hour)
        {
            return;
        }

        e.IsHandled = true;
        Go(text.Step(_current, part, steps, _day), keepsDay: part != DatePart.Day);
        TakeKeyboard();
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        // A day is a square of the height of a control. A calendar with letters for numbers needs more, and all days have the same width.
        var row = context.RoundUp(new SizeF64(0, context.Sizes.Control)).Height;
        var column = row;
        foreach (var name in _names)
        {
            column = Math.Max(column, context.Measure(name, LayoutConstraints.Unbounded).Natural.Width);
        }

        foreach (var day in _days)
        {
            column = Math.Max(column, day.IsVisible ? context.Measure(day, LayoutConstraints.Unbounded).Natural.Width : 0);
        }

        _ = context.Measure(_title, LayoutConstraints.Unbounded);
        _ = context.Measure(_previous, LayoutConstraints.Unbounded);
        _ = context.Measure(_next, LayoutConstraints.Unbounded);
        return new SizeHints(new SizeF64(Week * (column + context.Round(ColumnGap)), row + context.Round(TitleGap) + GetNamesHeight(context, row) + (Weeks * row)));
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var bounds = context.Bounds;
        var row = context.Round(context.Sizes.Control);
        var (previous, next) = (context.Measure(_previous, LayoutConstraints.Unbounded).Natural.Width, context.Measure(_next, LayoutConstraints.Unbounded).Natural.Width);
        context.Arrange(_next, new RectF64(bounds.Right - next, 0, bounds.Right, row), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        context.Arrange(_previous, new RectF64(bounds.Right - next - previous, 0, bounds.Right - next, row), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        context.Arrange(_title, new RectF64(context.Round(TitleStart), 0, Math.Max(context.Round(TitleStart), bounds.Right - next - previous), row), HorizontalAlignment.Start, VerticalAlignment.Center);
        var top = row + context.Round(TitleGap);
        var names = context.Round(context.Sizes.Control * NamesPart);
        for (var i = 0; i < Week; i++)
        {
            var (left, right) = GetColumn(context, i);
            context.Arrange(_names[i], new RectF64(left, top, right, top + names), HorizontalAlignment.Center, VerticalAlignment.Center);
        }

        top += names;
        for (var i = 0; i < _days.Length; i++)
        {
            var (left, right) = GetColumn(context, i % Week);
            var y = top + (i / Week * row);
            context.Arrange(_days[i], new RectF64(left, y, right, y + row), HorizontalAlignment.Center, VerticalAlignment.Stretch);
        }
    }

    private static double GetNamesHeight(MeasureContext context, double row) => context.Round(row * NamesPart);

    private static (double Left, double Right) GetColumn(ArrangeContext context, int index)
    {
        var width = context.Bounds.Width / Week;
        return (context.Round(index * width), context.Round((index + 1) * width));
    }

    private Button CreateButton(IconData icon, int way)
    {
        var button = new Button(new Icon(icon)) { Kind = ButtonKind.Quiet, IsRepeating = true, IsTool = true };
        button.Click(() =>
        {
            if (_text is { } text)
            {
                Go(text.Step(_current, DatePart.Month, way, _day), keepsDay: true);
            }
        });
        return button;
    }

    private void Go(DateOnly date, bool keepsDay)
    {
        _current = date < _look.First ? _look.First : date > _look.Last ? _look.Last : date;
        if (!keepsDay)
        {
            _day = _text!.GetDay(_current);
        }

        var month = _text!.GetMonth(_current);
        if (month != _month)
        {
            Fill(month);
        }
    }

    private CalendarDay? FindDay(DateOnly date) => (uint)(date.DayNumber - _month.Start + GetOffset(_month)) is var index && index < (uint)_days.Length ? _days[index] : null;

    /// <summary>Gets how many days of the month before stand in the first week.</summary>
    private int GetOffset(CalendarMonth month) => (((month.Start + 1 - (int)_text!.FirstDayOfWeek) % Week) + Week) % Week;

    private void Fill(CalendarMonth month)
    {
        _month = month;
        var (text, start) = (_text!, month.Start - GetOffset(month));
        _title.Text = text.WriteMonth(month.First);
        SetEnabled(_previous, month.First > _look.First);
        SetEnabled(_next, month.Last < _look.Last);
        for (var i = 0; i < _days.Length; i++)
        {
            var number = start + i;
            if (number < text.First.DayNumber || number > text.Last.DayNumber)
            {
                // The calendar knows no day here.
                _days[i].IsVisible = false;
                continue;
            }

            var date = DateOnly.FromDayNumber(number);
            _days[i].Set(date, text.WriteDay(date), date >= month.First && date <= month.Last, date == _look.Today, date == _look.Chosen, date >= _look.First && date <= _look.Last);
        }
    }

    private void SetEnabled(Button button, bool isEnabled)
    {
        if (!isEnabled && button.IsFocused)
        {
            // The keys go on from the day.
            TakeKeyboard();
        }

        button.IsEnabled = isEnabled;
    }
}
