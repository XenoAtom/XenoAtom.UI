// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A date that somebody writes, changes by steps, or chooses in a month.</summary>
[TestClass]
public sealed class DatePickerTests
{
    private static readonly DateOnly s_day = new(2027, 1, 7);

    [TestMethod]
    public void DatePicker_KeepsTheContract()
    {
        ControlContract.Verify(static probe => new DatePicker { Name = "Start", Value = s_day, IsOptional = true }.OnCommitted(probe.Acted));
        ControlContract.Verify(static () => new DatePicker { Name = "Fixed", Value = s_day, IsReadOnly = true });
        ControlContract.Verify(static () => new DatePicker { Name = "Late", Value = s_day, Maximum = s_day.AddDays(-1), IsClearable = true, Suffix = new TextBlock("UTC") });
    }

    [TestMethod]
    public void DatePicker_LooksLikeTimbre() => StateSheet.Capture(static () => new DatePicker { Name = "Start", Value = s_day }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            ControlState.Hovered,
            ControlState.Focused,
            new("With an error", static (app, _) => app.Find<DatePicker>().Visual.Maximum = s_day.AddDays(-1)),
            ControlState.Disabled,
        ],
    }).Verify();

    [TestMethod]
    public void Month_LooksLikeTimbre() => StateSheet.Capture(static () => new VStack(new DatePicker { Name = "Start", Value = new DateOnly(2026, 1, 15), Maximum = new DateOnly(2026, 1, 29) }) { Height = 280, Width = 252 }, new StateSheetOptions
    {
        Scale = 1,
        Densities = [Density.Regular],
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            new("Open", static (app, _) => app.Run(app.Find<DatePicker>().Visual.Open)),
            new("With the keyboard", static (app, _) =>
            {
                app.PressKey(Key.Tab);
                app.PressKey(Key.Down, KeyModifiers.Alt);
                app.PressKey(Key.Down);
            }),
            new("From right to left", static (app, _) =>
            {
                app.Window.FlowDirection = FlowDirection.RightToLeft;
                app.Run(app.Find<DatePicker>().Visual.Open);
            }),
        ],
    }).Verify();

    [TestMethod]
    public void Text_ChangesTheValue_WhenItIsAWholeDate()
    {
        var (day, seen) = (new State<DateOnly?>(s_day), new List<DateOnly?>());
        using var app = Show(new DatePicker(day) { Name = "Day" });
        app.PressKey(Key.Tab);
        foreach (var letter in "2/9/2028")
        {
            app.Type($"{letter}");
            seen.Add(day.Value);
        }

        // Nobody sees the years 2, 20 and 202 on the way.
        CollectionAssert.AreEqual(new DateOnly?[] { s_day, s_day, s_day, s_day, s_day, s_day, s_day, new(2028, 2, 9) }, seen);
        Assert.IsNull(Picker(app).Error);
    }

    [TestMethod]
    public void AShortForm_CountsWithEnter_AndIsWrittenWhole()
    {
        var day = new State<DateOnly?>(s_day);
        using var app = Show(new DatePicker(day) { Name = "Day" });
        app.PressKey(Key.Tab);
        app.Type("feb 9");
        Assert.AreEqual(s_day, day.Value);
        Assert.AreEqual("Use a date, such as 1/1/2026.", Picker(app).Error);
        app.PressKey(Key.Enter);
        Assert.AreEqual(new DateOnly(2026, 2, 9), day.Value);
        Assert.IsNull(Picker(app).Error);
        Assert.AreEqual("2/9/2026", Text(app));
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(s_day, day.Value);
        Assert.AreEqual("1/7/2027", Text(app));
    }

    [TestMethod]
    public void Limits_AreSaid_AndNothingOutsideCounts()
    {
        var day = new State<DateOnly?>(s_day);
        using var app = Show(new DatePicker(day) { Name = "Day", Minimum = new DateOnly(2027, 1, 5), Maximum = new DateOnly(2027, 1, 20) });
        app.PressKey(Key.Tab);
        app.Type("1/4/2027");
        Assert.AreEqual(s_day, day.Value);
        Assert.AreEqual("Use a date from 1/5/2027 to 1/20/2027.", Picker(app).Error);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("1/20/2027");
        Assert.AreEqual(new DateOnly(2027, 1, 20), day.Value);
        app.PressKey(Key.Up);
        Assert.AreEqual(new DateOnly(2027, 1, 20), day.Value);
        app.Run(() => day.Value = new DateOnly(2026, 1, 1));
        Assert.AreEqual("Use a date from 1/5/2027 to 1/20/2027.", Picker(app).Error);
        Assert.AreEqual("1/1/2026", Text(app));
        app.Run(() => Picker(app).Maximum = DateOnly.MaxValue);
        Assert.AreEqual("Use 1/5/2027 or a later date.", Picker(app).Error);
    }

    [TestMethod]
    public void NoValue_IsOnlyForAnOptionalOne()
    {
        var day = new State<DateOnly?>(null);
        using var app = Show(new DatePicker(day) { Name = "Day" });
        Assert.AreEqual("", Text(app));
        Assert.IsNull(Picker(app).Error);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        Assert.AreEqual(new DateOnly(2026, 1, 1), day.Value);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.Backspace);
        Assert.IsNotNull(Picker(app).Error);
        Assert.IsNotNull(day.Value);
        app.Run(() => Picker(app).IsOptional = true);
        app.PressKey(Key.Enter);
        Assert.IsNull(Picker(app).Error);
        Assert.IsNull(day.Value);
    }

    [TestMethod]
    public void ADateThatIsAlwaysThere_NeverHasNone()
    {
        var day = new State<DateOnly>(s_day);
        using var app = Show(new DatePicker(day) { Name = "Day", IsOptional = true });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Backspace);
        app.PressKey(Key.Enter);
        Assert.AreEqual(s_day, day.Value);
        Assert.IsNotNull(Picker(app).Error);
        app.Type("3/4/2027");
        Assert.AreEqual(new DateOnly(2027, 3, 4), day.Value);
        app.Run(() => day.Value = s_day);
        Assert.AreEqual("1/7/2027", Text(app));
    }

    [TestMethod]
    public void AFunction_IsOnlyShown()
    {
        var day = new State<DateOnly>(s_day);
        using var app = Show(new DatePicker(new Computed<DateOnly>(() => day.Value.AddDays(1))) { Name = "Day" });
        Assert.AreEqual("1/8/2027", Text(app));
        Assert.IsFalse(Picker(app).CanEdit);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        Assert.IsFalse(Picker(app).IsOpen);
        app.Run(() => day.Value = s_day.AddDays(1));
        Assert.AreEqual("1/9/2027", Text(app));
    }

    [TestMethod]
    public void Arrows_ChangeThePartWithTheCaret()
    {
        var (day, committed) = (new State<DateOnly?>(new DateOnly(2027, 1, 31)), 0);
        using var app = Show(new DatePicker(day) { Name = "Day" }.OnCommitted(_ => committed++));
        app.PressKey(Key.Tab);

        // All is selected, so it is the day.
        app.PressKey(Key.Up);
        Assert.AreEqual(new DateOnly(2027, 2, 1), day.Value);
        app.PressKey(Key.Down);
        app.PressKey(Key.Home);
        app.PressKey(Key.Up);
        Assert.AreEqual(new DateOnly(2027, 2, 28), day.Value);
        app.PressKey(Key.Up);
        Assert.AreEqual(new DateOnly(2027, 3, 28), day.Value);
        Assert.AreEqual(4, committed);
        app.PressKey(Key.End);
        app.PressKey(Key.Down);
        Assert.AreEqual(new DateOnly(2026, 3, 28), day.Value);

        // One step back for each.
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(new DateOnly(2027, 3, 28), day.Value);
    }

    [TestMethod]
    public void AKeyThatIsHeld_IsOneChange_AndKeepsTheDay()
    {
        var (day, committed) = (new State<DateOnly?>(new DateOnly(2027, 1, 31)), 0);
        using var app = Show(new DatePicker(day) { Name = "Day" }.OnCommitted(_ => committed++));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Home);
        for (var i = 0; i < 2; i++)
        {
            app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Up, IsRepeat = i > 0 });
        }

        Assert.AreEqual(new DateOnly(2027, 3, 31), day.Value);
        Assert.AreEqual(0, committed);
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Up });
        Assert.AreEqual(1, committed);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(new DateOnly(2027, 1, 31), day.Value);
        Assert.AreEqual("1/31/2027", Text(app));
    }

    [TestMethod]
    public void KeysAlone_ChooseInTheMonth()
    {
        var (day, committed) = (new State<DateOnly?>(s_day), 0);
        using var app = Show(new DatePicker(day) { Name = "Day" }.OnCommitted(_ => committed++));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        Assert.IsTrue(Picker(app).IsOpen);
        AssertAt(app, s_day);
        foreach (var (key, modifiers, expected) in new[]
        {
            (Key.Right, KeyModifiers.None, new DateOnly(2027, 1, 8)),
            (Key.Down, KeyModifiers.None, new DateOnly(2027, 1, 15)),
            (Key.Home, KeyModifiers.None, new DateOnly(2027, 1, 10)),
            (Key.End, KeyModifiers.None, new DateOnly(2027, 1, 16)),
            (Key.Up, KeyModifiers.None, new DateOnly(2027, 1, 9)),
            (Key.Up, KeyModifiers.None, new DateOnly(2027, 1, 2)),
            (Key.Up, KeyModifiers.None, new DateOnly(2026, 12, 26)),
            (Key.PageDown, KeyModifiers.None, new DateOnly(2027, 1, 26)),
            (Key.PageDown, KeyModifiers.Shift, new DateOnly(2028, 1, 26)),
            (Key.PageUp, KeyModifiers.Shift, new DateOnly(2027, 1, 26)),
            (Key.Down, KeyModifiers.None, new DateOnly(2027, 2, 2)),
            (Key.PageUp, KeyModifiers.None, new DateOnly(2027, 1, 2)),
        })
        {
            app.PressKey(key, modifiers);
            AssertAt(app, expected);
        }

        // Nothing has changed until somebody chooses.
        Assert.AreEqual(s_day, day.Value);
        app.PressKey(Key.Enter);
        Assert.AreEqual(new DateOnly(2027, 1, 2), day.Value);
        Assert.AreEqual(1, committed);
        Assert.IsFalse(Picker(app).IsOpen);
        Assert.IsTrue(Picker(app).IsFocused);
        Assert.AreEqual("1/2/2027", Text(app));
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(s_day, day.Value);
    }

    [TestMethod]
    public void Escape_ChangesNothing()
    {
        var day = new State<DateOnly?>(s_day);
        using var app = Show(new DatePicker(day) { Name = "Day" });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.Right);
        app.PressKey(Key.Escape);
        Assert.IsFalse(Picker(app).IsOpen);
        Assert.IsTrue(Picker(app).IsFocused);
        Assert.AreEqual(s_day, day.Value);
    }

    [TestMethod]
    public void OneDayIsAStopForTab()
    {
        using var app = Show(new DatePicker { Name = "Day", Value = s_day });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Find(Role.Button, "Previous month").IsFocused);
        app.PressKey(Key.Space);
        Assert.IsTrue(app.Find(Role.Button, "Previous month").IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Find(Role.Button, "Next month").IsFocused);
        app.PressKey(Key.Tab);
        AssertAt(app, new DateOnly(2026, 12, 7));
    }

    [TestMethod]
    public void ThePointer_ChoosesADay_AlsoOfAnotherMonth()
    {
        var day = new State<DateOnly?>(s_day);
        using var app = Show(new DatePicker(day) { Name = "Day" });
        OpenWithPointer(app);
        app.Find(Role.Button, "Next month").Click();
        Assert.IsTrue(Picker(app).IsOpen);
        app.Find(Role.ListItem, "Sunday, January 31, 2027").Click();
        Assert.AreEqual(new DateOnly(2027, 1, 31), day.Value);
        Assert.IsFalse(Picker(app).IsOpen);
        OpenWithPointer(app);
        OpenWithPointer(app);
        Assert.IsFalse(Picker(app).IsOpen);
    }

    [TestMethod]
    public void AHeldButton_GoesOn_UpToTheLimit()
    {
        using var app = Show(new DatePicker { Name = "Day", Value = s_day, Maximum = new DateOnly(2027, 5, 20) });
        OpenWithPointer(app);
        var next = app.Find(Role.Button, "Next month");
        next.Hover();
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = Center(next.Bounds), Button = PointerButton.Left });
        app.Advance(TimeSpan.FromSeconds(2));
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = Center(next.Bounds), Button = PointerButton.Left });
        Assert.IsFalse(next.IsEnabled);
        Assert.IsTrue(app.Find(Role.ListItem, "Friday, May 7, 2027").IsEnabled);
        Assert.IsFalse(app.Find(Role.ListItem, "Friday, May 21, 2027").IsEnabled);
    }

    [TestMethod]
    public void TheLimits_StopTheKeys()
    {
        using var app = Show(new DatePicker { Name = "Day", Value = s_day, Minimum = new DateOnly(2027, 1, 5), Maximum = new DateOnly(2027, 1, 9) });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.Down);
        AssertAt(app, new DateOnly(2027, 1, 9));
        app.PressKey(Key.PageUp);
        AssertAt(app, new DateOnly(2027, 1, 5));
        app.PressKey(Key.Left);
        AssertAt(app, new DateOnly(2027, 1, 5));
    }

    [TestMethod]
    [DataRow("en-US", null, "SMTWTFS")]
    [DataRow("en-GB", null, "MTWTFSS")]
    [DataRow("de-DE", null, "MDMDFSS")]
    [DataRow("ja-JP", null, "日月火水木金土")]
    [DataRow("th-TH", null, null)]
    [DataRow("fa-IR", null, "شیدسچپج")]
    [DataRow("ar-SA", null, null)]
    [DataRow("he-IL", null, "אבגדהוש")]
    [DataRow("he-IL", typeof(HebrewCalendar), "אבגדהוש")]
    [DataRow("ja-JP", typeof(JapaneseCalendar), "日月火水木金土")]
    [DataRow("ar-SA", typeof(HijriCalendar), null)]
    [DataRow("ar-SA", typeof(UmAlQuraCalendar), null)]
    public void TheMonth_IsTheOneOfTheCulture(string name, Type? calendar, string? weekdays)
    {
        var culture = TestCultures.Get(name, calendar);
        var format = culture.DateTimeFormat;
        var day = new State<DateOnly?>(s_day);
        using var app = new TestApplication(() => new Window(name) { Content = new DatePicker(day) { Name = "Day" } }, new TestOptions { Culture = culture });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        var days = Days(app);

        // The first day of the week, and each day below its name.
        Assert.AreEqual(format.FirstDayOfWeek, days[0].Date.DayOfWeek);
        if (weekdays is not null && CultureInfo.CurrentCulture is not null)
        {
            var names = Enumerable.Range(0, 7).Select(i => format.ShortestDayNames[((int)format.FirstDayOfWeek + i) % 7]);
            StringAssert.StartsWith(string.Concat(names.Select(static each => each[..1])), weekdays[..1]);
        }

        // Exactly the days of the month are in it, in the numbers of the calendar.
        var inMonth = days.Where(static each => each.IsInMonth).ToList();
        var time = s_day.ToDateTime(default);
        Assert.HasCount(format.Calendar.GetDaysInMonth(format.Calendar.GetYear(time), format.Calendar.GetMonth(time), format.Calendar.GetEra(time)), inMonth);
        for (var i = 0; i < inMonth.Count; i++)
        {
            Assert.AreEqual(i + 1, format.Calendar.GetDayOfMonth(inMonth[i].Date.ToDateTime(default)));
        }

        // A month on and a year back with the keys, and what is written is the date.
        app.PressKey(Key.PageDown);
        app.PressKey(Key.PageUp, KeyModifiers.Shift);
        app.PressKey(Key.Enter);
        var chosen = day.Value!.Value.ToDateTime(default);
        Assert.AreEqual(format.Calendar.GetDayOfMonth(time), format.Calendar.GetDayOfMonth(chosen));
        Assert.IsTrue(DateOnly.FromDateTime(chosen) < s_day);
        var written = Text(app);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.Backspace);
        app.Type(written!);
        app.PressKey(Key.Enter);
        Assert.AreEqual(DateOnly.FromDateTime(chosen), day.Value, written);
        Assert.IsNull(Picker(app).Error);
    }

    [TestMethod]
    public void TheEndsOfACalendar_CanBeShown()
    {
        foreach (var (name, calendar, date) in new[]
        {
            ("en-US", null, DateOnly.MinValue), ("en-US", null, DateOnly.MaxValue), ("th-TH", typeof(ThaiBuddhistCalendar), DateOnly.MinValue), ("fa-IR", typeof(PersianCalendar), new DateOnly(622, 3, 22)),
            ("ar-SA", typeof(UmAlQuraCalendar), new DateOnly(1900, 4, 30)), ("ar-SA", typeof(UmAlQuraCalendar), new DateOnly(2077, 11, 16)),
        })
        {
            var culture = TestCultures.Get(name, calendar);
            var day = new State<DateOnly?>(date);
            using var app = new TestApplication(() => new Window(name) { Content = new DatePicker(day) { Name = "Day" } }, new TestOptions { Culture = culture });
            Assert.IsNull(Picker(app).Error, $"{name} {date:O}");
            app.PressKey(Key.Tab);
            app.PressKey(Key.Down, KeyModifiers.Alt);
            AssertAt(app, date);
            foreach (var key in new[] { Key.Left, Key.Up, Key.PageUp, Key.Right, Key.Down, Key.PageDown, Key.Home, Key.End })
            {
                app.PressKey(key);
                app.PressKey(key);
                Assert.IsTrue(Days(app).Any(static each => each.IsFocused), $"{name} {date:O} {key}");
            }
        }
    }

    [TestMethod]
    public void ADateThatTheCalendarCannotSay_IsShownWithAnError()
    {
        var day = new State<DateOnly?>(new DateOnly(1800, 1, 1));
        using var app = new TestApplication(() => new Window("Test") { Content = new DatePicker(day) { Name = "Day" } }, new TestOptions { Culture = TestCultures.Get("ar-SA", typeof(UmAlQuraCalendar)) });
        Assert.AreEqual("1800-01-01", Text(app));
        StringAssert.StartsWith(Picker(app).Error, "Use a date from ");
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        AssertAt(app, new DateOnly(1900, 4, 30));
        app.PressKey(Key.Escape);
        Assert.AreEqual(new DateOnly(1800, 1, 1), day.Value);
    }

    [TestMethod]
    public void AScreenReader_KnowsAndDoesTheSame()
    {
        var day = new State<DateOnly?>(s_day);
        using var app = Show(new DatePicker(day) { Name = "Day" });
        var node = app.Find(Role.DatePicker, "Day").Node;
        Assert.AreEqual("1/7/2027", node.Value);
        Assert.IsTrue(node.Actions.HasFlag(SemanticActions.Expand | SemanticActions.SetValue));
        app.Find(Role.DatePicker, "Day").Fill("2027-02-03");
        Assert.AreEqual(new DateOnly(2027, 2, 3), day.Value);
        app.Find(Role.DatePicker, "Day").Expand();
        Assert.IsTrue(app.Find(Role.DatePicker, "Day").Node.States.HasFlag(SemanticStates.Expanded));
        Assert.IsTrue(app.Find(Role.ListItem, "Wednesday, February 3, 2027").IsSelected);
        app.Find(Role.ListItem, "Thursday, February 4, 2027").Press();
        Assert.AreEqual(new DateOnly(2027, 2, 4), day.Value);
    }

    [TestMethod]
    public void FromRightToLeft_TheArrowsFollowTheEye()
    {
        using var app = Show(new DatePicker { Name = "Day", Value = s_day });
        app.Run(() => app.Window.FlowDirection = FlowDirection.RightToLeft);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        var days = app.FindAll<CalendarDay>();
        Assert.IsGreaterThan(days[1].Bounds.Left, days[0].Bounds.Left);
        app.PressKey(Key.Left);
        AssertAt(app, s_day.AddDays(1));
    }

    [TestMethod]
    public void OpenAndDisabled_ItCloses()
    {
        using var app = Show(new DatePicker { Name = "Day", Value = s_day });
        app.Run(Picker(app).Open);
        Assert.IsTrue(Picker(app).IsOpen);
        app.Run(() => app.Window.Content = null);
        app.Turn();
        Assert.IsFalse(app.Exists<CalendarDay>());
    }

    private static TestApplication Show(DatePicker picker)
        => new TestApplication(() => new Window("Test") { Content = picker }, new TestOptions { Culture = CultureInfo.GetCultureInfo("en-US") });

    private static DatePicker Picker(TestApplication app) => app.Find<DatePicker>().Visual;

    private static string? Text(TestApplication app) => app.Find<DatePicker>().Node.Value;

    private static List<CalendarDay> Days(TestApplication app) => [.. app.FindAll<CalendarDay>().Select(static found => found.Visual).Where(static day => day.IsVisible)];

    private static void AssertAt(TestApplication app, DateOnly date) => Assert.AreEqual(date, Days(app).Single(static day => day.IsFocused).Date);

    private static void OpenWithPointer(TestApplication app)
    {
        var place = app.Find<DatePicker>().Bounds;
        var point = new PointF64(place.Right - 16, (place.Top + place.Bottom) / 2);
        app.MovePointer(point);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = point, Button = PointerButton.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = point, Button = PointerButton.Left });
    }

    private static PointF64 Center(RectF64 place) => new((place.Left + place.Right) / 2, (place.Top + place.Bottom) / 2);
}
