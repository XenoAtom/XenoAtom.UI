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

/// <summary>A time that somebody writes, changes by steps, or chooses in a list.</summary>
[TestClass]
public sealed class TimePickerTests
{
    private static readonly TimeOnly s_time = new(9, 30);

    [TestMethod]
    public void TimePicker_KeepsTheContract()
    {
        ControlContract.Verify(static probe => new TimePicker { Name = "Start", Value = s_time, IsOptional = true }.OnCommitted(probe.Acted));
        ControlContract.Verify(static () => new TimePicker { Name = "Fixed", Value = s_time, IsReadOnly = true });
    }

    [TestMethod]
    public void TimePicker_LooksLikeTimbre() => StateSheet.Capture(static () => new VStack(new TimePicker { Name = "Start", Value = new TimeOnly(9, 30), Maximum = new TimeOnly(18, 0) }) { Height = 320, Width = 170 }, new StateSheetOptions
    {
        Scale = 1,
        Densities = [Density.Regular],
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Open", static (app, _) => app.Run(app.Find<TimePicker>().Visual.Open)),
            new("With the keyboard", static (app, _) =>
            {
                app.PressKey(Key.Tab);
                app.PressKey(Key.Down, KeyModifiers.Alt);
                app.PressKey(Key.Down);
            }),
            new("From right to left", static (app, _) =>
            {
                app.Window.FlowDirection = FlowDirection.RightToLeft;
                app.Run(app.Find<TimePicker>().Visual.Open);
            }),
        ],
    }).Verify();

    [TestMethod]
    [DataRow("en-US", "3:05 PM", "15:05")]
    [DataRow("de-DE", "1505", "15:05")]
    [DataRow("de-DE", "9", "09:00")]
    [DataRow("ja-JP", "15:05", "15:05")]
    [DataRow("ar-SA", "3:05 م", "15:05")]
    [DataRow("he-IL", "15:05", "15:05")]
    [DataRow("fa-IR", "15:05", "15:05")]
    [DataRow("th-TH", "15:05", "15:05")]
    public void Text_IsTheOneOfTheCulture(string culture, string typed, string expected)
    {
        var time = new State<TimeOnly?>(s_time);
        using var app = Show(new TimePicker(time) { Name = "Start" }, culture);
        app.PressKey(Key.Tab);
        app.Type(typed);
        app.PressKey(Key.Enter);
        Assert.IsNull(Picker(app).Error);
        Assert.AreEqual(expected, time.Value!.Value.ToString("HH:mm", CultureInfo.InvariantCulture));
        Assert.AreEqual(time.Value.Value.ToString("t", CultureInfo.GetCultureInfo(culture)), Text(app));
    }

    [TestMethod]
    public void AShortForm_DoesNotCountOnTheWay()
    {
        var (time, seen) = (new State<TimeOnly>(s_time), new List<TimeOnly>());
        using var app = Show(new TimePicker(time) { Name = "Start" }, "de-DE");
        app.PressKey(Key.Tab);
        foreach (var letter in "15:05")
        {
            app.Type($"{letter}");
            seen.Add(time.Value);
        }

        CollectionAssert.AreEqual(new[] { s_time, s_time, s_time, s_time, new(15, 5) }, seen);
    }

    [TestMethod]
    public void Arrows_ChangeThePartWithTheCaret()
    {
        var time = new State<TimeOnly>(new TimeOnly(9, 59));
        using var app = Show(new TimePicker(time) { Name = "Start" });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Up);
        Assert.AreEqual(new TimeOnly(10, 59), time.Value);
        app.PressKey(Key.Right);
        app.PressKey(Key.Right);
        app.PressKey(Key.Up);
        Assert.AreEqual(new TimeOnly(11, 0), time.Value);
        app.PressKey(Key.End);
        app.PressKey(Key.Up);
        Assert.AreEqual(new TimeOnly(23, 0), time.Value);
        app.PressKey(Key.Up);
        Assert.AreEqual(new TimeOnly(11, 0), time.Value);
        app.PressKey(Key.Down);
        app.PressKey(Key.Home);
        app.PressKey(Key.Up);
        Assert.AreEqual(new TimeOnly(23, 0), time.Value, "It stays in its day.");
    }

    [TestMethod]
    public void WhatTheTextDoesNotSay_StaysThere()
    {
        var precise = new TimeOnly(9, 30, 0, 250);
        var time = new State<TimeOnly>(precise);
        using var app = Show(new TimePicker(time) { Name = "Start" });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Enter);
        Assert.AreEqual(precise, time.Value);
        app.PressKey(Key.Up);
        Assert.AreEqual(precise.AddHours(1), time.Value);
        app.Run(() => time.Value = new TimeOnly(9, 30, 5));
        Assert.AreEqual(new TimeOnly(9, 30, 5).ToString("T", CultureInfo.GetCultureInfo("en-US")), Text(app));
    }

    [TestMethod]
    public void Limits_AreSaid()
    {
        var time = new State<TimeOnly>(s_time);
        using var app = Show(new TimePicker(time) { Name = "Start", Minimum = new TimeOnly(8, 0), Maximum = new TimeOnly(18, 0) }, "de-DE");
        app.PressKey(Key.Tab);
        app.Type("07:00");
        Assert.AreEqual("Use a time from 08:00 to 18:00.", Picker(app).Error);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("noon");
        Assert.AreEqual("Use a time, such as 09:30.", Picker(app).Error);
        Assert.AreEqual(s_time, time.Value);
    }

    [TestMethod]
    public void KeysAlone_ChooseInTheList()
    {
        var (time, committed) = (new State<TimeOnly>(new TimeOnly(9, 10)), 0);
        using var app = Show(new TimePicker(time) { Name = "Start", Minimum = new TimeOnly(8, 0), Maximum = new TimeOnly(18, 0), Step = TimeSpan.FromMinutes(15) }.OnCommitted(_ => committed++), "de-DE");
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Alt);

        // It begins at the last time before the one of the field.
        Assert.AreEqual(4, List(app).CurrentIndex);
        Assert.AreEqual(41, List(app).ItemCount);
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreEqual(new TimeOnly(9, 30), time.Value);
        Assert.AreEqual(1, committed);
        Assert.IsFalse(Picker(app).IsOpen);
        Assert.IsTrue(Picker(app).IsFocused);

        // Digits find a time, and Space takes it.
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.Type("15");
        app.Advance(TimeSpan.FromSeconds(3));
        app.PressKey(Key.Space);
        Assert.AreEqual(new TimeOnly(15, 0), time.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(new TimeOnly(9, 30), time.Value);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.End);
        app.PressKey(Key.Escape);
        Assert.AreEqual(new TimeOnly(9, 30), time.Value);
        Assert.IsFalse(Picker(app).IsOpen);
    }

    [TestMethod]
    public void ThePointer_ChoosesATime()
    {
        var time = new State<TimeOnly?>(null);
        using var app = Show(new TimePicker(time) { Name = "Start" });
        var place = app.Find<TimePicker>().Bounds;
        var point = new PointF64(place.Right - 16, (place.Top + place.Bottom) / 2);
        app.MovePointer(point);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = point, Button = PointerButton.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = point, Button = PointerButton.Left });
        Assert.IsTrue(Picker(app).IsOpen);
        Assert.IsGreaterThanOrEqualTo(place.Width, app.Find<TimeList>().Bounds.Width);
        app.FindAll<ListRow>()[2].Click();
        Assert.AreEqual(new TimeOnly(1, 0), time.Value);
        Assert.IsFalse(Picker(app).IsOpen);
    }

    [TestMethod]
    public void AStepOfNothing_IsAMinute()
    {
        using var app = Show(new TimePicker { Name = "Start", Value = s_time, Step = TimeSpan.Zero, Minimum = new TimeOnly(9, 0), Maximum = new TimeOnly(9, 30) });
        app.Run(Picker(app).Open);
        Assert.AreEqual(31, List(app).ItemCount);
    }

    private static TestApplication Show(TimePicker picker, string culture = "en-US")
        => new(() => new Window("Test") { Content = picker }, new TestOptions { Culture = CultureInfo.GetCultureInfo(culture) });

    private static TimePicker Picker(TestApplication app) => app.Find<TimePicker>().Visual;

    private static TimeList List(TestApplication app) => app.Find<TimeList>().Visual;

    private static string? Text(TestApplication app) => app.Find<TimePicker>().Node.Value;
}
