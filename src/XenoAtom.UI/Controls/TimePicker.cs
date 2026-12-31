// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A time of the day that somebody writes, or chooses in a list.</summary>
/// <remarks>
/// <code>
/// var start = new State&lt;TimeOnly&gt;(new TimeOnly(9, 0));
/// new TimePicker(start) { Name = "Start", Step = TimeSpan.FromMinutes(15) };
/// </code>
/// <para>
/// The culture of the app says whether the day has 12 or 24 hours. Short forms are times too when somebody has finished: 9, 905, 9:5 and 9pm. The seconds are there when
/// the time has some.
/// </para>
/// <para>Up and Down change the hour, the minute, the second or the half of the day with the caret. Alt+Down opens the list, where digits find a time, and Enter or Space choose it.</para>
/// </remarks>
public sealed partial class TimePicker : PickerField<TimeOnly>
{
    private TimeText? _text;
    private TimeList? _list;

    /// <summary>Initializes a new instance of the <see cref="TimePicker"/> class.</summary>
    public TimePicker() : this(isNeverEmpty: false)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TimePicker"/> class for a time that can be missing.</summary>
    /// <param name="value">The time, such as a <see cref="State{T}"/>. The user writes it, and <see langword="null"/> only when <see cref="IsOptional"/> is set.</param>
    public TimePicker(Source<TimeOnly?> value) : this(isNeverEmpty: false) => this.Value(value);

    /// <summary>Initializes a new instance of the <see cref="TimePicker"/> class for a time that is always there.</summary>
    /// <param name="value">The time, such as a <see cref="State{T}"/>. The user writes it.</param>
    public TimePicker(Source<TimeOnly> value) : this(isNeverEmpty: true) => this.Value(SomeAccessor<TimeOnly>.From(value));

    private TimePicker(bool isNeverEmpty) : base(Icons.Clock, isNeverEmpty)
    {
    }

    /// <summary>Gets or sets the time, or <see langword="null"/> for none. The app can set one outside of the limits: then <see cref="TextField.Error"/> says so.</summary>
    [Bindable]
    public partial TimeOnly? Value { get; set; }

    /// <summary>Gets or sets the first time that somebody can choose. The list begins with it. By default the start of the day.</summary>
    [Bindable]
    public partial TimeOnly Minimum { get; set; } = TimeOnly.MinValue;

    /// <summary>Gets or sets the last time that somebody can choose. By default the end of the day.</summary>
    [Bindable]
    public partial TimeOnly Maximum { get; set; } = TimeOnly.MaxValue;

    /// <summary>Gets or sets the time from one row of the list to the next, at least a minute. By default half an hour. Other times can be written too.</summary>
    [Bindable]
    public partial TimeSpan Step { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>Gets or sets whether somebody can delete the time. By default <see langword="false"/>. The app can set none in both cases. A time from a source of <see cref="TimeOnly"/> is always there, whatever this says.</summary>
    [Bindable]
    public partial bool IsOptional { get; set; }

    /// <summary>
    /// Gets or sets what <see cref="TextField.Error"/> says while the text is no time, or none inside of the limits. <see langword="null"/> is for <see cref="UIStrings.GetInvalidTime"/> and
    /// <see cref="UIStrings.GetTimeRange"/>.
    /// </summary>
    [Bindable]
    public partial string? InvalidText { get; set; }

    /// <inheritdoc/>
    private protected override Binding<TimeOnly?> ValueProperty => Bind.Value;

    /// <inheritdoc/>
    private protected override TimeOnly Smallest => Minimum;

    /// <inheritdoc/>
    private protected override TimeOnly Largest => Maximum;

    /// <inheritdoc/>
    private protected override bool AllowsNone => IsOptional;

    /// <inheritdoc/>
    private protected override ReadOnlySpan<DatePart> Parts => [DatePart.Hour, DatePart.Minute, DatePart.Second, DatePart.Half];

    /// <inheritdoc/>
    /// <remarks>The rows go up to the edge of the plate, and not over it.</remarks>
    private protected override InsetsF64 ChoicesPadding => new(0, 1);

    private TimeText Text => _text is { } text && ReferenceEquals(text.Culture, CultureInfo.CurrentCulture) ? text : _text = new TimeText(CultureInfo.CurrentCulture);

    /// <summary>Sets what a time must be, beside being inside of the limits.</summary>
    /// <param name="check">Gets the error of a time, or <see langword="null"/>. It says what is wrong and what works. The value stays as it is written.</param>
    /// <returns>This field.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public TimePicker Validate(Func<TimeOnly?, string?> check)
    {
        SetCheck(check);
        return this;
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.TimePicker;
    }

    /// <inheritdoc/>
    private protected override Visual CreateChoices() => _list = new TimeList(Choose);

    /// <inheritdoc/>
    private protected override void ShowChoices(TimeOnly? value)
    {
        // A popup begins a little before its owner, so that the times stand below the text of the field. It ends as much after it.
        _list!.MinWidth = Bind.Size.Peek().Width + (2 * Popup.Distance);
        _list.Show(Text, value, value ?? GetStart(), Minimum, Maximum, Step);
    }

    /// <inheritdoc/>
    private protected override void ShowChosen(TimeOnly? value) => _list!.ShowChosen(value);

    /// <inheritdoc/>
    private protected override void TakeKeyboard() => _list!.TakeKeyboard();

    /// <inheritdoc/>
    private protected override bool TryReadValue(string text, bool isFinished, out TimeOnly value) => Text.TryRead(text, isFinished, out value);

    /// <inheritdoc/>
    private protected override string WriteValue(TimeOnly value) => Text.Write(value);

    /// <inheritdoc/>
    private protected override string? OwnInvalidText => InvalidText;

    /// <inheritdoc/>
    private protected override TimeOnly Example => Limit(new TimeOnly(9, 30));

    /// <inheritdoc/>
    private protected override string MakeInvalidText(UIStrings strings, TimeOnly example) => strings.GetInvalidTime(Text.Write(example));

    /// <inheritdoc/>
    private protected override string MakeRangeText(UIStrings strings, TimeOnly first, TimeOnly last)
        => strings.GetTimeRange(first > TimeOnly.MinValue ? Text.Write(first) : null, last < TimeOnly.MaxValue ? Text.Write(last) : null);

    /// <inheritdoc/>
    private protected override TimeOnly GetStart()
    {
        var now = Now;
        return new TimeOnly(now.Hour, now.Minute);
    }

    /// <inheritdoc/>
    private protected override TimeOnly StepPart(TimeOnly value, DatePart part, int way) => TimeText.Step(value, part, way);

    /// <inheritdoc/>
    private protected override DatePart FindPart(string text, int index) => Text.FindPart(text, index);

    /// <inheritdoc/>
    private protected override Range FindPlace(string text, DatePart part) => Text.FindPlace(text, part);
}
