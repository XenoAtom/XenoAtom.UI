// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace Settings.Tests;

/// <summary>Somebody does something else in the window than what it waits for.</summary>
[TestClass]
public sealed class InterruptedTests
{
    private const string Network = "practice.network";
    private const string Backup = "practice.backup";

    [TestMethod]
    public void NumberOutsideOfTheRange_IsNotSavedInPart()
    {
        using var bench = new ViewBench("gallery");
        var app = bench.App;
        app.Find(Role.NumberBox, "Speed").Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("2500");
        app.PressKey(Key.Tab);
        app.FinishMotion();
        app.Find(Role.Switch, "Right to left").Toggle();
        app.WaitUntil(() => bench.Computer.GetValue("gallery", "isRightToLeft") == "true");
        Assert.AreEqual("100", bench.Computer.GetValue("gallery", "speed"));
        Assert.AreEqual("2500 %", app.Find(Role.NumberBox, "Speed").Value);
        Assert.IsNotNull(app.Find(Role.NumberBox, "Speed").Error);
    }

    [TestMethod]
    public void Discard_TakesLettersOutOfANumber()
    {
        using var bench = new ViewBench(Backup);
        var app = bench.App;
        app.Find(Role.NumberBox, "Keep for").Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("x");
        app.PressKey(Key.Tab);
        app.FinishMotion();
        Assert.IsTrue(bench.Group(Backup).IsChanged);
        app.Find(Role.Button, "Discard").Press();
        app.FinishMotion();
        Assert.AreEqual("30 days", app.Find(Role.NumberBox, "Keep for").Value);
        Assert.IsNull(app.Find(Role.NumberBox, "Keep for").Error);
        Assert.IsFalse(bench.Group(Backup).IsChanged);
    }

    [TestMethod]
    public void ClosingWithSave_AsksAgainForWhatIsWrittenMeanwhile()
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        Fill(bench, "Gateway", "192.168.1.7");
        CloseWith(bench, "Save");
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();
        app.Find(Role.ToggleButton, "Backup").Press();
        app.FinishMotion();
        Fill(bench, "Server", "nas");
        app.Find(Role.ToggleButton, n => n.Name!.StartsWith("Network", StringComparison.Ordinal)).Press();
        app.FinishMotion();
        app.Find(Role.Button, "Keep them").Press();
        app.WaitUntil(() => app.Exists(Role.Dialog));
        app.FinishMotion();
        app.Find(Role.Dialog).Find(Role.Button, "Save").Press();
        app.WaitUntil(() => !app.IsRunning);
        Assert.AreEqual("\"nas\"", bench.Machine.GetValue(Backup, "server"));
        Assert.AreEqual("\"192.168.1.7\"", bench.Machine.GetValue(Network, "gateway"));
    }

    [TestMethod]
    public void ClosingDuringASave_WaitsForItsEnd()
    {
        using var bench = new ViewBench(Backup);
        var app = bench.App;
        Fill(bench, "Server", "nas");
        bench.Machine.Latency = TimeSpan.FromSeconds(2);
        app.PressKey(Key.S, KeyModifiers.Control);
        app.RequestClose();
        app.FinishMotion();
        Assert.IsTrue(app.IsRunning);
        app.Advance(TimeSpan.FromSeconds(2));
        app.WaitUntil(() => !app.IsRunning);
        Assert.AreEqual("\"nas\"", bench.Machine.GetValue(Backup, "server"));
    }

    [TestMethod]
    public void AWindowThatIsClosedWhileItWaits_AsksNothingMore()
    {
        using var bench = new ViewBench(Backup);
        var app = bench.App;
        Fill(bench, "Server", "nas");
        bench.Machine.Latency = TimeSpan.FromSeconds(2);
        app.PressKey(Key.S, KeyModifiers.Control);
        Fill(bench, "Server", "nas2");
        app.RequestClose();
        app.FinishMotion();
        app.Run(() =>
        {
            app.Application.Show(new Window("Other"));
            app.Window.Close();
        });
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.HasCount(1, app.Application.Windows);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ClosingDuringTheTrialOfAnUndo_ShowsTheQuestion(bool isKept)
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        ChangeGateway(bench, "192.168.1.7");
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();
        app.Find(Role.ToggleButton, "Backup").Press();

        // The window asks this too. It does not hear another request until it has the answer, so the test has to know when that is.
        Task<bool>? canClose = null;
        app.Run(() => canClose = bench.View.CanCloseAsync());
        app.FinishMotion();
        Assert.IsFalse(canClose!.IsCompleted);
        Assert.AreEqual(Network, bench.View.Page!.Name);
        if (isKept)
        {
            app.Find(Role.Button, "Keep them").Press();
            app.WaitUntil(() => canClose.IsCompleted);
            Assert.IsTrue(canClose.Result);
            Assert.AreEqual("\"192.168.1.1\"", bench.Machine.GetValue(Network, "gateway"));
        }
        else
        {
            // That the old values are back is something to know.
            app.Advance(TimeSpan.FromSeconds(31));
            app.WaitUntil(() => bench.Group(Network).Notice?.Kind == GroupNoticeKind.Undone);
            app.WaitUntil(() => canClose.IsCompleted);
            Assert.IsFalse(canClose.Result);
            app.RequestClose();
            app.WaitUntil(() => !app.IsRunning);
        }
    }

    [TestMethod]
    public void SaveKey_LeadsToTheQuestionOfAnUndo()
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        ChangeGateway(bench, "192.168.1.7");
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();
        app.Find(Role.TextBox, "Gateway").Focus();
        app.PressKey(Key.S, KeyModifiers.Control);
        Assert.IsTrue(app.Find(Role.Button, "Keep them").IsFocused);
    }

    [TestMethod]
    public void KeyboardAfterAnAnswer_GoesToWhereItWasThisTime()
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        Fill(bench, "Gateway", "192.168.1.7");
        app.Find(Role.TextBox, "Gateway").Focus();
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();
        app.PressKey(Key.S, KeyModifiers.Control);
        app.Advance(TimeSpan.FromSeconds(31));
        app.WaitUntil(() => bench.Group(Network).Notice?.Kind == GroupNoticeKind.Undone);
        app.FinishMotion();

        // Now somebody goes on elsewhere, and answers with the pointer.
        app.Find(Role.Button, "Save").Press();
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();
        app.Find(Role.ToggleButton, n => n.Name!.StartsWith("Network", StringComparison.Ordinal)).Focus();
        app.Find(Role.Button, "Keep them").Press();
        bench.Settle(Network);
        Assert.IsFalse(app.Find(Role.TextBox, "Gateway").IsFocused);
    }

    [TestMethod]
    public void ListInAPopup_GoesWhenThereIsRoom_AndBeginsAnew()
    {
        using var bench = new ViewBench(Backup, new SizeF64(400, 640));
        var app = bench.App;
        app.PressKey(Key.F, KeyModifiers.Control);
        app.Type("zebra");
        app.FinishMotion();
        app.PressKey(Key.Escape);
        app.FinishMotion();
        app.PressKey(Key.Escape);
        app.FinishMotion();
        Assert.IsFalse(app.Exists(Role.TextBox, "Find a setting"));
        app.Find(Role.Button, "All pages").Press();
        app.FinishMotion();
        Assert.AreEqual("", app.Find(Role.TextBox, "Find a setting").Value);
        Assert.IsTrue(app.Exists(Role.ToggleButton, "Network"));
        app.PressKey(Key.Escape);
        app.FinishMotion();
        app.PressKey(Key.F, KeyModifiers.Control);
        app.FinishMotion();
        app.Resize(new SizeF64(900, 640));
        app.FinishMotion();
        Assert.HasCount(1, app.FindAll(Role.TextBox, "Find a setting"));
    }

    private static void ChangeGateway(ViewBench bench, string address)
    {
        Fill(bench, "Gateway", address);
        bench.App.PressKey(Key.S, KeyModifiers.Control);
        bench.App.WaitUntil(() => bench.App.Exists(Role.Button, "Keep them"));
        bench.App.Find(Role.Button, "Keep them").Press();
        bench.Settle(Network);
    }

    private static void CloseWith(ViewBench bench, string answer)
    {
        bench.App.RequestClose();
        bench.App.WaitUntil(() => bench.App.Exists(Role.Dialog));
        bench.App.FinishMotion();
        bench.App.Find(Role.Dialog).Find(Role.Button, answer).Press();
    }

    private static void Fill(ViewBench bench, string name, string text)
    {
        bench.Find(Role.TextBox, name).Fill(text);
        bench.App.FinishMotion();
    }
}
