// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A date that somebody writes, or chooses in a month.</summary>
/// <remarks>
/// <code>
/// var start = new State&lt;DateOnly?&gt;(null);
/// new DatePicker(start) { Name = "Start", IsOptional = true, Minimum = new DateOnly(2027, 1, 1) };
/// </code>
/// <para>
/// The culture of the app gives the order of the parts, the names, the first day of the week, and the calendar: in Bangkok the year 2027 is 2570. A year of two digits is
/// the one that the culture means, and a date without a year is one of this year. The year in front, as in 2027-01-07, works in all cultures.
/// </para>
/// <para>
/// Up and Down change the day, the month or the year with the caret. Alt+Down opens the month. There the arrows go to another day, Page Up and Page Down to another month,
/// with Shift to another year, Home and End to the ends of the week, Enter or Space choose, and Escape closes it.
/// </para>
/// </remarks>
/// <exception cref="NotSupportedException">The culture of the app has a lunisolar calendar of East Asia: .NET knows no names for its leap months.</exception>
public sealed partial class DatePicker : PickerField<DateOnly>
{
    private DateText? _text;
    private MonthPanel? _month;

    // The day of the month that somebody wants while they go through the months: 31 January, 28 February, 31 March.
    private int _day;

    /// <summary>Initializes a new instance of the <see cref="DatePicker"/> class.</summary>
    public DatePicker() : this(isNeverEmpty: false)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DatePicker"/> class for a date that can be missing.</summary>
    /// <param name="value">The date, such as a <see cref="State{T}"/>. The user writes it, and <see langword="null"/> only when <see cref="IsOptional"/> is set.</param>
    public DatePicker(Source<DateOnly?> value) : this(isNeverEmpty: false) => this.Value(value);

    /// <summary>Initializes a new instance of the <see cref="DatePicker"/> class for a date that is always there.</summary>
    /// <param name="value">The date, such as a <see cref="State{T}"/>. The user writes it.</param>
    public DatePicker(Source<DateOnly> value) : this(isNeverEmpty: true) => this.Value(SomeAccessor<DateOnly>.From(value));

    private DatePicker(bool isNeverEmpty) : base(Icons.Calendar, isNeverEmpty)
    {
    }

    /// <summary>Gets or sets the date, or <see langword="null"/> for none. The app can set one outside of the limits: then <see cref="TextField.Error"/> says so.</summary>
    [Bindable]
    public partial DateOnly? Value { get; set; }

    /// <summary>Gets or sets the first date that somebody can choose. By default the first one of the calendar.</summary>
    [Bindable]
    public partial DateOnly Minimum { get; set; } = DateOnly.MinValue;

    /// <summary>Gets or sets the last date that somebody can choose. By default the last one of the calendar.</summary>
    [Bindable]
    public partial DateOnly Maximum { get; set; } = DateOnly.MaxValue;

    /// <summary>Gets or sets whether somebody can delete the date. By default <see langword="false"/>. The app can set none in both cases. A date from a source of <see cref="DateOnly"/> is always there, whatever this says.</summary>
    [Bindable]
    public partial bool IsOptional { get; set; }

    /// <summary>
    /// Gets or sets what <see cref="TextField.Error"/> says while the text is no date, or none inside of the limits. <see langword="null"/> is for <see cref="UIStrings.GetInvalidDate"/> and
    /// <see cref="UIStrings.GetDateRange"/>.
    /// </summary>
    [Bindable]
    public partial string? InvalidText { get; set; }

    /// <inheritdoc/>
    private protected override Binding<DateOnly?> ValueProperty => Bind.Value;

    /// <inheritdoc/>
    private protected override DateOnly Smallest => Minimum > Text.First ? Minimum : Text.First;

    /// <inheritdoc/>
    private protected override DateOnly Largest => Maximum < Text.Last ? Maximum : Text.Last;

    /// <inheritdoc/>
    private protected override bool AllowsNone => IsOptional;

    /// <inheritdoc/>
    private protected override ReadOnlySpan<DatePart> Parts => [DatePart.Day, DatePart.Month, DatePart.Year];

    /// <inheritdoc/>
    private protected override InsetsF64 ChoicesPadding => new(8);

    private DateText Text => _text is { } text && ReferenceEquals(text.Culture, CultureInfo.CurrentCulture) ? text : _text = DateText.Current;

    private DateOnly Today => DateOnly.FromDateTime(Now.DateTime);

    /// <summary>Sets what a date must be, beside being inside of the limits.</summary>
    /// <param name="check">Gets the error of a date, or <see langword="null"/>. It says what is wrong and what works. The value stays as it is written.</param>
    /// <returns>This field.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public DatePicker Validate(Func<DateOnly?, string?> check)
    {
        SetCheck(check);
        return this;
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.DatePicker;
    }

    /// <inheritdoc/>
    private protected override Visual CreateChoices() => _month = new MonthPanel(Choose);

    /// <inheritdoc/>
    private protected override void ShowChoices(DateOnly? value) => _month!.Show(Text, value, Limit(value ?? Today), Today, Smallest, Largest);

    /// <inheritdoc/>
    private protected override void ShowChosen(DateOnly? value) => _month!.ShowChosen(value);

    /// <inheritdoc/>
    private protected override void TakeKeyboard() => _month!.TakeKeyboard();

    /// <inheritdoc/>
    private protected override bool TryReadValue(string text, bool isFinished, out DateOnly value) => Text.TryRead(text, Today, isFinished, out value);

    /// <inheritdoc/>
    private protected override string WriteValue(DateOnly value) => Text.Write(value);

    /// <inheritdoc/>
    private protected override string? OwnInvalidText => InvalidText;

    /// <inheritdoc/>
    private protected override DateOnly Example => Limit(Today);

    /// <inheritdoc/>
    private protected override string MakeInvalidText(UIStrings strings, DateOnly example) => strings.GetInvalidDate(Text.Write(example));

    /// <inheritdoc/>
    /// <remarks>The first and the last day of all say nothing.</remarks>
    private protected override string MakeRangeText(UIStrings strings, DateOnly first, DateOnly last)
        => strings.GetDateRange(first > DateOnly.MinValue ? Text.Write(first) : null, last < DateOnly.MaxValue ? Text.Write(last) : null);

    /// <inheritdoc/>
    private protected override DateOnly GetStart() => Today;

    /// <inheritdoc/>
    private protected override DateOnly StepPart(DateOnly value, DatePart part, int way)
    {
        value = Text.Clamp(value);
        if (!IsTextOfSteps || part == DatePart.Day)
        {
            _day = Text.GetDay(value);
        }

        var next = Text.Step(value, part, way, _day);
        _day = part == DatePart.Day ? Text.GetDay(next) : _day;
        return next;
    }

    /// <inheritdoc/>
    private protected override DatePart FindPart(string text, int index) => Text.FindPart(text, index);

    /// <inheritdoc/>
    private protected override Range FindPlace(string text, DatePart part) => Text.FindPlace(text, part);
}
