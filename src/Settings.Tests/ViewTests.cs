// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Shell;
using Settings.Sources;
using Settings.Words;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Tests;

namespace Settings.Tests;

/// <summary>What somebody does in the window, mostly with keys only.</summary>
[TestClass]
public sealed class ViewTests
{
    private const string Network = "practice.network";

    [TestMethod]
    [DataRow(TestThreads.One)]
    [DataRow(TestThreads.Two)]
    public void KeysOnly_FindChangeCorrectSaveKeep(TestThreads threads)
    {
        using var bench = new ViewBench(threads: threads);
        var app = bench.App;
        Find(bench, "gatew");
        Assert.AreEqual(Network, bench.View.Page!.Name);
        var gateway = app.Find(Role.TextBox, "Gateway");
        Assert.IsTrue(gateway.IsFocused);
        Assert.AreEqual("", bench.Find(Role.TextBox, "Find a setting").Value);

        // Finding has selected all of it.
        app.Type("192.168.1");
        app.PressKey(Key.S, KeyModifiers.Control);
        app.FinishMotion();
        Assert.AreEqual(GroupNoticeKind.CheckValues, bench.Group(Network).Notice!.Kind);
        Assert.AreEqual("Use an address such as 192.168.1.1.", gateway.Error);
        Assert.AreEqual(0, bench.Machine.RequestCount);

        // The summary leads to the field.
        bench.Find(Role.TextBox, "Find a setting").Focus();
        app.Find(Role.Link, "Gateway: Use an address such as 192.168.1.1.").Press();
        Assert.IsTrue(gateway.IsFocused);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("192.168.1.7");
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();

        // The question is above Save, so it is the way back from there.
        for (var step = 0; !app.Find(Role.Button, "Keep them").IsFocused; step++)
        {
            Assert.IsLessThan(40, step, "Tab does not lead to the question.");
            app.PressKey(Key.Tab);
        }

        app.PressKey(Key.Space);
        bench.Settle(Network);
        Assert.AreEqual("\"192.168.1.7\"", bench.Machine.GetValue(Network, "gateway"));
        Assert.IsFalse(app.Exists(Role.Button, "Keep them"));
        Assert.IsTrue(app.Exists(Role.Status));
    }

    [TestMethod]
    public void Trial_EndsWithTheOldValues_AndKeepsWhatWasWritten()
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        Fill(bench, "Gateway", "192.168.1.9");
        bench.Find(Role.Button, "Save").Press();
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.Advance(TimeSpan.FromSeconds(29));
        Assert.IsTrue(app.Exists(Role.Button, "Keep them"));
        app.WaitUntil(() =>
        {
            app.Advance(TimeSpan.FromSeconds(1));
            return !bench.Group(Network).IsSaving;
        });
        Assert.AreEqual(GroupNoticeKind.Undone, bench.Group(Network).Notice!.Kind);
        Assert.AreEqual("\"192.168.1.1\"", bench.Machine.GetValue(Network, "gateway"));
        Assert.AreEqual("192.168.1.9", bench.Find(Role.TextBox, "Gateway").Value);
        app.FinishMotion();
        app.Verify("Undone");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Messages_LookRight(bool isNarrow)
    {
        using var bench = new ViewBench(Network, isNarrow ? new SizeF64(400, 640) : null, new SettingsLook { Theme = "Aubade", Words = new HebrewWords() });
        var app = bench.App;
        bench.App.FindAll(Role.TextBox, "כתובת")[0].Fill("192.168.1");
        Fill(bench, "שער", "x");
        app.PressKey(Key.S, KeyModifiers.Control);
        app.FinishMotion();
        app.Verify($"Errors.{(isNarrow ? "Narrow" : "Wide")}");
        bench.App.FindAll(Role.TextBox, "כתובת")[0].Fill("192.168.1.51/24");
        Fill(bench, "שער", "192.168.1.2");
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => bench.Group(Network).Progress == SaveProgress.NeedsConfirmation);
        app.FinishMotion();
        app.Verify($"Question.{(isNarrow ? "Narrow" : "Wide")}");
    }

    [TestMethod]
    public void Conflict_OffersBothValues()
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        Fill(bench, "Gateway", "192.168.1.9");
        bench.Machine.ChangeElsewhere(Network, new SettingEdit("gateway", SettingEditKind.Set, "\"192.168.1.20\""));
        app.WaitUntil(() => bench.Group(Network).Notice is not null);
        app.FinishMotion();
        Assert.AreEqual("192.168.1.9", bench.Find(Role.TextBox, "Gateway").Value);
        Assert.AreEqual("It was changed elsewhere to: 192.168.1.20", bench.Find(Role.TextBox, "Gateway").Help);
        app.Verify("Conflict");
        bench.Find(Role.Button, "Take theirs").Press();
        Assert.AreEqual("192.168.1.20", bench.Find(Role.TextBox, "Gateway").Value);
        Assert.IsFalse(bench.Group(Network).IsChanged);

        Fill(bench, "Gateway", "192.168.1.9");
        bench.Machine.ChangeElsewhere(Network, new SettingEdit("gateway", SettingEditKind.Set, "\"192.168.1.21\""));
        app.WaitUntil(() => app.Exists(Role.Button, "Save mine"));
        bench.Find(Role.Button, "Save mine").Press();
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        bench.Find(Role.Button, "Keep them").Press();
        bench.Settle(Network);
        Assert.AreEqual("\"192.168.1.9\"", bench.Machine.GetValue(Network, "gateway"));
    }

    [TestMethod]
    public void FailedSave_SaysWhyAndTriesAgain()
    {
        using var bench = new ViewBench("practice.display");
        var app = bench.App;
        app.Find(Role.RadioButton, "Large For a small screen").Select();
        bench.Machine.NextFailure = new SettingsException(SettingsFailure.Failed, "The disk is full.");
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => bench.Group("practice.display").Notice is not null);
        app.FinishMotion();
        Assert.IsTrue(app.Exists(Role.Text, "Nothing is saved: The disk is full."));
        Assert.IsTrue(app.Find(Role.RadioButton, "Large For a small screen").IsSelected);

        // The answer to the next one is lost, but the change has come through: it is asked for, and not made twice.
        bench.Machine.LosesNextAnswer = true;
        bench.Find(Role.Button, "Try again").Press();
        app.WaitUntil(() => bench.Group("practice.display").Notice?.Kind == GroupNoticeKind.Lost);
        app.FinishMotion();
        app.Verify("Lost");
        bench.Find(Role.Button, "Try again").Press();
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        bench.Find(Role.Button, "Keep them").Press();
        bench.Settle("practice.display");
        Assert.AreEqual("\"Large\"", bench.Machine.GetValue("practice.display", "scale"));
        Assert.AreEqual(1, bench.Machine.ChangeCount);
    }

    [TestMethod]
    public void UndoAndRedo_ShowThePageOfTheChange()
    {
        using var bench = new ViewBench("practice.machine");
        var app = bench.App;
        app.Find(Role.Switch, "Start after a power cut").Toggle();
        bench.Settle("practice.machine");
        Assert.AreEqual("false", bench.Machine.GetValue("practice.machine", "startsAlone"));
        bench.Find(Role.ToggleButton, "Backup").Press();
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.WaitUntil(() => bench.Machine.GetValue("practice.machine", "startsAlone") != "false");
        bench.Settle("practice.machine");
        Assert.AreEqual("practice.machine", bench.View.Page!.Name);
        Assert.IsTrue(app.Find(Role.Switch, "Start after a power cut").IsChecked);
        app.PressKey(Key.Z, KeyModifiers.Control | KeyModifiers.Shift);
        app.WaitUntil(() => bench.Machine.GetValue("practice.machine", "startsAlone") == "false");
        bench.Settle("practice.machine");
        Assert.IsFalse(app.Find(Role.Switch, "Start after a power cut").IsChecked);
    }

    [TestMethod]
    public void SaveKey_AlsoEndsAFieldThatCountsAtOnce()
    {
        using var bench = new ViewBench();
        var app = bench.App;
        Find(bench, "time zone");
        app.Type("Europe/Paris");
        Assert.AreEqual(0, bench.Machine.RequestCount);
        app.PressKey(Key.S, KeyModifiers.Control);
        bench.Settle("practice.machine");
        Assert.AreEqual("\"Europe/Paris\"", bench.Machine.GetValue("practice.machine", "timeZone"));
        Assert.IsFalse(bench.Group("practice.machine").IsChanged);
    }

    [TestMethod]
    public void Question_GetsTheKeyboardOfSave_ButNotOfAField()
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        Fill(bench, "Gateway", "192.168.1.7");
        bench.Find(Role.Button, "Save").Focus();
        app.PressKey(Key.Space);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();
        Assert.IsTrue(bench.Find(Role.Button, "Keep them").IsFocused);
        app.PressKey(Key.Space);
        bench.Settle(Network);
        Assert.AreEqual("\"192.168.1.7\"", bench.Machine.GetValue(Network, "gateway"));

        // Somebody can still be writing in a field. The key for Save leads to the question from there.
        Fill(bench, "Gateway", "192.168.1.8");
        bench.Find(Role.TextBox, "Gateway").Focus();
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();
        Assert.IsTrue(bench.Find(Role.TextBox, "Gateway").IsFocused);
        app.PressKey(Key.S, KeyModifiers.Control);
        Assert.IsTrue(bench.Find(Role.Button, "Keep them").IsFocused);

        // It comes back to where it was.
        app.PressKey(Key.Space);
        bench.Settle(Network);
        Assert.IsTrue(bench.Find(Role.TextBox, "Gateway").IsFocused);
    }

    [TestMethod]
    public void UndoInAField_IsTheUndoOfTheText()
    {
        using var bench = new ViewBench("practice.machine");
        var app = bench.App;
        app.Find(Role.Switch, "Start after a power cut").Toggle();
        bench.Settle("practice.machine");
        app.Find(Role.TextBox, "Name").Focus();
        app.PressKey(Key.End);
        app.Type("x");
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.Turn();
        Assert.AreEqual("cedar", app.Find(Role.TextBox, "Name").Value);
        Assert.AreEqual("false", bench.Machine.GetValue("practice.machine", "startsAlone"));
    }

    [TestMethod]
    [DataRow("Save")]
    [DataRow("Discard")]
    [DataRow("Cancel")]
    public void ClosingWithChanges_Asks(string answer)
    {
        using var bench = new ViewBench("practice.backup");
        var app = bench.App;
        Fill(bench, "Server", "nas.example.com");
        app.RequestClose();
        app.WaitUntil(() => app.Exists(Role.Dialog));
        app.FinishMotion();
        app.Find(Role.Dialog).Find(Role.Button, answer).Press();
        if (answer == "Cancel")
        {
            app.FinishMotion();
            Assert.IsTrue(app.IsRunning);
            Assert.AreEqual("nas.example.com", bench.Find(Role.TextBox, "Server").Value);
            return;
        }

        app.WaitUntil(() => !app.IsRunning);
        Assert.AreEqual(answer == "Save" ? "\"nas.example.com\"" : null, NullWhenDefault(bench.Machine.GetValue("practice.backup", "server")));
        app.WaitUntil(() => bench.Machine.WatcherCount == 0);
    }

    [TestMethod]
    public void ClosingWithAWrongValue_LeadsToIt()
    {
        using var bench = new ViewBench("practice.backup");
        var app = bench.App;
        Fill(bench, "Server", "a b");
        bench.Find(Role.ToggleButton, "Machine").Press();
        app.RequestClose();
        app.WaitUntil(() => app.Exists(Role.Dialog));
        app.FinishMotion();
        app.Find(Role.Dialog).Find(Role.Button, "Save").Press();
        app.FinishMotion();
        Assert.IsTrue(app.IsRunning);
        Assert.AreEqual("practice.backup", bench.View.Page!.Name);
        Assert.IsTrue(bench.Find(Role.TextBox, "Server").IsFocused);
    }

    [TestMethod]
    public void NewRowAndNewEntry_GetTheKeyboard()
    {
        using var bench = new ViewBench(Network, new SizeF64(900, 1000));
        var app = bench.App;
        var servers = app.Find(Role.Group, "Name servers");
        servers.Find(Role.Button, "Add").Press();
        app.FinishMotion();
        Assert.IsTrue(app.Find(Role.TextBox, "Name servers 2").IsFocused);
        app.Type("9.9.9.9");
        servers.FindAll(Role.Button, "Move up")[1].Press();
        app.FinishMotion();
        Assert.AreEqual("9.9.9.9", app.Find(Role.TextBox, "Name servers 1").Value);

        app.Find(Role.Group, "Network cards").FindAll(Role.Button, "Add")[^1].Press();
        app.WaitUntil(() => app.Exists(Role.Dialog));
        app.FinishMotion();
        app.Find(Role.Dialog).Find(Role.Button, "Add").Press();
        app.FinishMotion();
        Assert.IsTrue(app.Exists(Role.Dialog), "It says what is missing, and stays.");
        app.Type("52:54:00:12:34:57");
        app.PressKey(Key.Enter);
        app.FinishMotion();
        Assert.IsFalse(app.Exists(Role.Dialog));
        Assert.HasCount(3, app.FindAll(Role.TextBox, "Address"));
        Assert.IsTrue(app.FindAll(Role.TextBox, "Address")[2].IsFocused);

        // The search leads to a value, and not to the button that removes a card.
        Find(bench, "network cards");
        Assert.IsTrue(app.FindAll(Role.TextBox, "Address")[1].IsFocused);
    }

    [TestMethod]
    public void NarrowWindow_HasTheListInAPopup()
    {
        using var bench = new ViewBench("look", new SizeF64(400, 640));
        var app = bench.App;
        app.PressKey(Key.F, KeyModifiers.Control);
        app.FinishMotion();
        app.Type("bright");
        app.PressKey(Key.Enter);
        app.FinishMotion();
        Assert.AreEqual("practice.display", bench.View.Page!.Name);
        Assert.IsTrue(app.Find(Role.Slider, "Brightness").IsFocused);
        Assert.IsFalse(app.Exists(Role.TextBox, "Find a setting"));

        // The page and what is written in it stay when the window gets large.
        app.Find(Role.Button, "All pages").Press();
        app.FinishMotion();
        app.Find(Role.ToggleButton, "Backup").Press();
        app.FinishMotion();
        Fill(bench, "Server", "nas");
        app.Resize(new SizeF64(900, 640));
        app.FinishMotion();
        Assert.AreEqual("nas", app.Find(Role.TextBox, "Server").Value);
        Assert.IsTrue(app.Find(Role.ToggleButton, "Backup, Not saved yet").IsChecked);
    }

    [TestMethod]
    public void LowWindowWithLargeTexts_LeavesRoomForTheFields()
    {
        using var bench = new ViewBench("practice.backup", new SizeF64(500, 320), new SettingsLook { Theme = "Nocturne", TextScale = 2 });
        var app = bench.App;
        Fill(bench, "Server", "a b");
        Fill(bench, "Account", new string('x', 40));
        app.PressKey(Key.S, KeyModifiers.Control);
        app.FinishMotion();

        // First the message is there, and its link leads to the field, which has room too.
        var link = app.Find(Role.Link, node => node.Name!.StartsWith("Server", StringComparison.Ordinal));
        ExpectSeen(app.Find(Role.Text, "Nothing is saved: 2 values are wrong"));
        link.Press();
        app.FinishMotion();
        ExpectSeen(app.Find(Role.TextBox, "Server"));

        void ExpectSeen(TestNode node)
        {
            var (bounds, area) = (node.Bounds, app.FindAll(Role.ScrollArea)[^1].Bounds);
            Assert.IsTrue(bounds.Top >= area.Top - 1 && bounds.Bottom <= area.Bottom + 1, $"{node} at {bounds} is not in {area}.");
        }
    }

    [TestMethod]
    public void NothingFound_IsSaid()
    {
        using var bench = new ViewBench();
        bench.App.PressKey(Key.F, KeyModifiers.Control);
        bench.App.Type("zebra");
        bench.App.PressKey(Key.Enter);
        Assert.IsTrue(bench.App.Exists(Role.Text, "No setting has “zebra” in its name or its help"));
        Assert.AreEqual("look", bench.View.Page!.Name);
    }

    [TestMethod]
    public void LanguageAndLook_CountAtOnce()
    {
        using var bench = new ViewBench("practice.backup");
        var app = bench.App;
        Fill(bench, "Server", "nas");
        Assert.AreEqual(FlowDirection.LeftToRight, app.Window.FlowDirection);
        bench.Computer.ChangeElsewhere("look", new SettingEdit("language", SettingEditKind.Set, "\"עברית\""), new SettingEdit("theme", SettingEditKind.Set, "\"Aubade\""));
        app.WaitUntil(() => bench.View.Session.Words is HebrewWords);
        app.FinishMotion();
        Assert.AreEqual("הגדרות", app.Window.Title);
        Assert.AreEqual(FlowDirection.RightToLeft, app.Window.FlowDirection);
        Assert.AreEqual(ThemeMode.Light, app.Application.Theme.Mode);
        Assert.AreEqual("nas", app.Find(Role.TextBox, "שרת").Value);
    }

    [TestMethod]
    public void SourceThatIsAway_CanBeAskedAgain()
    {
        using var bench = new ViewBench("practice.machine");
        var app = bench.App;
        bench.Machine.Disconnect();

        // Each page of the machine is told on its own, and the picture shows the marks of all.
        app.WaitUntil(() => bench.View.Session.Groups.Where(static group => group.Name.StartsWith("practice.", StringComparison.Ordinal)).All(static group => group.Notice is not null));
        app.FinishMotion();
        app.Verify("Away");
        bench.Find(Role.Button, "Try again").Press();
        app.WaitUntil(() => bench.Group("practice.machine").Notice is null && bench.Machine.WatcherCount > 0);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    public void RandomActions_BreakNothing(int seed) => TestApplication.Explore(() =>
    {
        string[] pages = ["look", "gallery", "practice.machine", "practice.network", "practice.display", "practice.backup"];
        var source = new StillSettings(Application.Current.TimeProvider, [.. pages.Select(Schemas.Read)]);
        return SettingsWindow.Create(source, new SettingsLook { Theme = "Nocturne" }, pages[seed % pages.Length]);
    }, seed, 300);

    private static string? NullWhenDefault(string? json) => json == SettingJson.Null ? null : json;

    private static void Find(ViewBench bench, string text)
    {
        bench.App.PressKey(Key.F, KeyModifiers.Control);
        bench.App.Type(text);
        bench.App.PressKey(Key.Enter);
        bench.App.FinishMotion();
    }

    private static void Fill(ViewBench bench, string name, string text)
    {
        bench.Find(Role.TextBox, name).Fill(text);
        bench.App.FinishMotion();
    }
}
