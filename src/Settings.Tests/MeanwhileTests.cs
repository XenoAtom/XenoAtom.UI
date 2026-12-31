// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace Settings.Tests;

/// <summary>What somebody does here, and what others do, while a change is on its way or a question is open.</summary>
[TestClass]
public sealed class MeanwhileTests
{
    private const string Network = "practice.network";
    private const string Backup = "practice.backup";

    [TestMethod]
    public void ForgottenPassword_IsNotSentAgainAfterAConflict()
    {
        using var bench = new Bench(MelodySchemas.All);
        ChangeElsewhere(bench, "account", "\"alice\"");
        var input = GivePassword(bench, "password", "12345678");
        bench.Machine.Latency = TimeSpan.FromSeconds(1);
        var save = bench.Start(bench.Editor.SaveAsync);
        bench.App.Run(bench.Editor.ForgetPasswords);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("account", SettingEditKind.Set, "\"bob\""));
        bench.PassTime(save);
        Assert.AreEqual(SettingJson.Null, bench.Saved("password"));
        Assert.AreEqual(1, bench.Machine.RequestCount);
        Assert.AreEqual(new GroupNotice(GroupNoticeKind.Failed, bench.Session.Words.PasswordIsForgotten), bench.Editor.Notice);
        Assert.IsTrue(input.Copies.TrueForAll(static copy => copy.Characters.IndexOfAnyExcept('\0') < 0));
    }

    [TestMethod]
    public void PasswordThatSomebodyTookOut_IsNotSentAgainAfterAConflict()
    {
        using var bench = new Bench(MelodySchemas.All);
        ChangeElsewhere(bench, "account", "\"alice\"");
        var input = GivePassword(bench, "password", "12345678");
        bench.Machine.Latency = TimeSpan.FromSeconds(1);
        var save = bench.Start(bench.Editor.SaveAsync);
        bench.App.Run(input.Clear);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("account", SettingEditKind.Set, "\"bob\""));
        bench.PassTime(save);
        Assert.AreEqual(SettingJson.Null, bench.Saved("password"));
        Assert.AreEqual(GroupNoticeKind.Failed, bench.Editor.Notice!.Kind);
    }

    [TestMethod]
    public void UndoOfTheAccount_DoesNotGiveItANewPassword()
    {
        using var bench = new Bench(MelodySchemas.All);
        ChangeElsewhere(bench, "account", "\"bob\"");
        bench.Edit("account", "\"alice\"");
        bench.Save();
        GivePassword(bench, "password", "12345678");
        bench.Finish(bench.Session.UndoAsync);
        bench.Save();
        Assert.AreEqual("\"bob\"", bench.Saved("account"));
        Assert.AreEqual(SettingJson.Null, bench.Saved("password"));
        Assert.AreEqual(GroupNoticeKind.Conflict, bench.Editor.Notice!.Kind);
    }

    [TestMethod]
    public void RemovingAPasswordDuringItsReplacement_IsTheNextChange()
    {
        using var bench = new Bench(MelodySchemas.All);
        var secret = (SecretSetting)bench.Editor.Find("password")!;
        var input = GivePassword(bench, "password", "12345678");
        bench.Save();
        bench.App.Run(() => input.Text = "56781234");
        bench.Machine.Latency = TimeSpan.FromSeconds(1);
        var save = bench.Start(bench.Editor.SaveAsync);
        bench.App.Run(secret.Forget);
        bench.PassTime(save);
        Assert.IsTrue(secret.IsForgotten);
        bench.Machine.Latency = TimeSpan.Zero;
        bench.Save();
        Assert.AreEqual(SettingJson.Null, bench.Saved("password"));
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void PasswordWrittenAfterRemovingTheOldOne_ReplacesIt()
    {
        using var bench = new Bench(MelodySchemas.All);
        var secret = (SecretSetting)bench.Editor.Find("password")!;
        var input = GivePassword(bench, "password", "12345678");
        bench.Save();
        bench.App.Run(secret.Forget);
        bench.App.Run(() => input.Text = "56781234");
        bench.Save();
        Assert.AreEqual(SettingJson.Secret, bench.Saved("password"));
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PasswordOfSomebodyElse_GoesAwayOnlyWhenAPersonSaysSo(bool isUndo)
    {
        using var bench = new Bench(MelodySchemas.Accounts);
        var accounts = (DictionarySetting)bench.Editor.Find("accounts")!;
        bench.App.Run(() => accounts.Add("mail"));
        bench.Edit("accounts/mail/user", "\"a\"");
        bench.Save();
        if (!isUndo)
        {
            bench.App.Run(() => accounts.Remove(accounts.Entries[0]));
        }

        using var password = new Secret("12345678");
        var request = new SaveRequest("other", Bench.Group, bench.Editor.State!.View, [], [new SettingPassword("accounts/mail/token", password)]);
        bench.Finish(async () =>
        {
            await foreach (var step in bench.Machine.SaveAsync(request))
            {
                Assert.AreEqual(SaveStage.Saved, step.Stage);
            }
        });
        bench.Settle();
        bench.Finish(isUndo ? bench.Session.UndoAsync : bench.Editor.SaveAsync);
        Assert.AreEqual(SettingJson.Secret, bench.Saved("accounts/mail/token"));
        Assert.AreEqual(isUndo ? GroupNoticeKind.Failed : GroupNoticeKind.Conflict, bench.Editor.Notice!.Kind);
    }

    [TestMethod]
    public void EntryWithItsOwnPassword_CanBeTakenBack()
    {
        using var bench = new Bench(MelodySchemas.Accounts);
        var accounts = (DictionarySetting)bench.Editor.Find("accounts")!;
        bench.App.Run(() => accounts.Add("mail"));
        bench.Edit("accounts/mail/user", "\"a\"");
        GivePassword(bench, "accounts/mail/token", "12345678");
        bench.Save();
        Assert.IsNull(bench.Editor.Notice);
        Assert.AreEqual(SettingJson.Secret, bench.Saved("accounts/mail/token"));
        bench.Finish(bench.Session.UndoAsync);
        Assert.IsNull(bench.Editor.Notice);
        Assert.IsEmpty(accounts.Entries);
    }

    [TestMethod]
    public void UndoThatFailed_IsTriedAgain_AndNothingElse()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Edit("count", "4");
        bench.Save();
        bench.Edit("zone", "\"Other\"");
        bench.Machine.NextFailure = new SettingsException(SettingsFailure.Failed, "busy");
        bench.Finish(bench.Session.UndoAsync);
        Assert.AreEqual(GroupNoticeKind.Failed, bench.Editor.Notice!.Kind);
        bench.Finish(bench.Editor.RetryAsync);
        Assert.AreEqual("3", bench.Saved("count"));
        Assert.AreNotEqual("\"Other\"", bench.Saved("zone"));
        Assert.IsNull(bench.Editor.Notice);
        Assert.IsNull(bench.Session.NextUndo);
        Assert.IsNotNull(bench.Session.NextRedo);
    }

    [TestMethod]
    public void UndoThatCannotBeDone_SavesNothingElseWhenItIsTriedAgain()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Edit("count", "4");
        bench.Save();
        ChangeElsewhere(bench, "count", "9");
        bench.Edit("zone", "\"Other\"");
        bench.Finish(bench.Session.UndoAsync);
        Assert.AreEqual(new GroupNotice(GroupNoticeKind.Failed, bench.Session.Words.CannotUndo), bench.Editor.Notice! with { Again = null });
        bench.Finish(bench.Editor.RetryAsync);
        Assert.IsNull(bench.Editor.Notice);
        Assert.AreNotEqual("\"Other\"", bench.Saved("zone"));
    }

    [TestMethod]
    public void UndoThatTimedOut_AsksAgain()
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        app.Find(Role.TextBox, "Gateway").Fill("192.168.1.5");
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.Find(Role.Button, "Keep them").Press();
        bench.Settle(Network);
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.Advance(TimeSpan.FromSeconds(31));
        app.WaitUntil(() => app.Exists(Role.Button, "Try again"));
        app.Find(Role.Button, "Try again").Press();
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.Find(Role.Button, "Keep them").Press();
        bench.Settle(Network);
        Assert.AreEqual("\"192.168.1.1\"", bench.Machine.GetValue(Network, "gateway"));
    }

    [TestMethod]
    public void SameValueOfSomebodyElse_IsNotTakenBack()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Edit("count", "4");
        bench.Machine.Latency = TimeSpan.FromSeconds(1);
        var save = bench.Start(bench.Editor.SaveAsync);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("count", SettingEditKind.Set, "4"));
        bench.PassTime(save);
        Assert.IsFalse(bench.Editor.IsChanged);
        Assert.IsNull(bench.Editor.Notice);
        Assert.IsNull(bench.Session.NextUndo);
    }

    [TestMethod]
    public void NewValuesThatNobodyTold_AreReadWhenItIsTriedAgain()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Edit("count", "4");
        bench.Machine.StopsTelling = true;
        bench.PassTime(bench.Start(bench.Editor.SaveAsync));
        Assert.AreEqual(GroupNoticeKind.Lost, bench.Editor.Notice!.Kind);
        bench.Machine.StopsTelling = false;
        bench.PassTime(bench.Start(bench.Editor.RetryAsync));
        Assert.IsNull(bench.Editor.Notice);
        Assert.IsFalse(bench.Editor.IsChanged);
        Assert.AreEqual(1, bench.Machine.ChangeCount);
        bench.App.WaitUntil(() => bench.Machine.WatcherCount == 1);
    }

    [TestMethod]
    public void SourceThatIsAway_IsSaidAfterTheErrors()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Edit("count", "44");
        bench.Save();
        bench.Machine.Disconnect();
        bench.App.WaitUntil(() => bench.Machine.WatcherCount == 0);
        bench.App.Turn();
        Assert.AreEqual(GroupNoticeKind.CheckValues, bench.Editor.Notice!.Kind);
        bench.Edit("count", "3");
        Assert.AreEqual(GroupNoticeKind.Unreachable, bench.Editor.Notice?.Kind);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EntryThatComesBackWhileItsEndFails_IsTheOldOne(bool goesAgain)
    {
        using var bench = new Bench(MelodySchemas.All);
        ChangeElsewhere(bench, "cards/a", """{"address":"1"}""");
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.App.Run(() => cards.Remove(cards.Entries[0]));
        bench.Machine.Latency = TimeSpan.FromSeconds(1);
        bench.Machine.NextFailure = new SettingsException(SettingsFailure.Failed, "busy");
        var save = bench.Start(bench.Editor.SaveAsync);
        bench.App.Run(() =>
        {
            var entry = cards.Add("a");
            Assert.IsTrue(entry.IsNew);
            if (goesAgain)
            {
                cards.Remove(entry);
            }
        });
        bench.PassTime(save);
        bench.Machine.Latency = TimeSpan.Zero;
        if (goesAgain)
        {
            Assert.IsTrue(bench.Editor.IsChanged);
            bench.App.Run(bench.Editor.Discard);
            Assert.HasCount(1, cards.Entries);
            return;
        }

        Assert.IsFalse(bench.Editor.IsChanged);
        bench.Edit("cards/a/address", "\"2\"");
        bench.Save();
        Assert.AreEqual("\"2\"", bench.Saved("cards/a/address"));
        bench.Finish(bench.Session.UndoAsync);
        Assert.AreEqual("\"1\"", bench.Saved("cards/a/address"));
    }

    [TestMethod]
    public void SameEntryOfSomebodyElse_IsNotReplaced()
    {
        using var bench = new Bench(MelodySchemas.All.Replace("\"properties\": { \"address\":", "\"properties\": { \"isOn\": { \"type\": \"boolean\", \"default\": true }, \"address\":", StringComparison.Ordinal));
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.App.Run(() => cards.Add("a"));
        bench.Edit("cards/a/address", "\"1\"");
        bench.Machine.Latency = TimeSpan.FromSeconds(1);
        var save = bench.Start(bench.Editor.SaveAsync);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("cards/a", SettingEditKind.Set, """{"address":"1","isOn":false}"""));
        bench.PassTime(save);
        Assert.AreEqual("false", bench.Saved("cards/a/isOn"));
        Assert.AreEqual(GroupNoticeKind.Conflict, bench.Editor.Notice!.Kind);

        // Theirs is an entry like each other one, so it stays.
        bench.App.Run(bench.Editor.TakeTheirs);
        Assert.HasCount(1, cards.Entries);
        Assert.IsFalse(bench.Editor.IsChanged);
        Assert.IsNull(bench.Editor.Notice);
    }

    [TestMethod]
    public void NewEntryThatWasRefused_DoesNotKeepOthersFromBeingSaved()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.Machine.Check = static (_, get) => get("cards/a/address") == "\"1\"" ? [new SettingProblem("cards/a/address", "It is taken.")] : [];
        bench.App.Run(() => cards.Add("a"));
        bench.Edit("cards/a/address", "\"1\"");
        bench.Settle();
        bench.Edit("isOn", "false");
        bench.Settle();
        Assert.AreEqual("false", bench.Saved("isOn"));
        Assert.AreEqual("It is taken.", bench.Editor.Find("cards/a/address")!.Error);
    }

    [TestMethod]
    public void DecisionAboutAConflict_WaitsForTheEndOfTheSave()
    {
        using var bench = new ViewBench(Backup);
        var app = bench.App;
        bench.Machine.Latency = TimeSpan.FromSeconds(4);
        app.Find(Role.TextBox, "Account").Fill("alice");
        app.PressKey(Key.S, KeyModifiers.Control);
        bench.Machine.ChangeElsewhere(Backup, new SettingEdit("account", SettingEditKind.Set, "\"bob\""));
        app.WaitUntil(() => app.Exists(Role.Button, "Take theirs"));
        Assert.IsTrue(bench.Group(Backup).IsSaving);
        Assert.IsFalse(app.Find(Role.Button, "Take theirs").IsEnabled);
        Assert.IsFalse(app.Find(Role.Button, "Save mine").IsEnabled);
        app.Advance(TimeSpan.FromSeconds(4));
        app.WaitUntil(() => app.Exists(Role.Button, "Take theirs") && app.Find(Role.Button, "Take theirs").IsEnabled);
        app.Find(Role.Button, "Take theirs").Press();
        app.Turn();
        Assert.AreEqual("bob", app.Find(Role.TextBox, "Account").Value);
        Assert.AreEqual("\"bob\"", bench.Machine.GetValue(Backup, "account"));
        Assert.AreEqual(1, bench.Machine.RequestCount);
    }

    [TestMethod]
    public void RowThatIsAsBefore_IsAChangeDuringTheSave()
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        app.Find(Role.TextBox, "Name servers 1").Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("1.1.1.1");
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("192.168.1.1");
        app.Find(Role.Button, "Keep them").Press();
        bench.Settle(Network);
        Assert.AreEqual("192.168.1.1", app.Find(Role.TextBox, "Name servers 1").Value);
        Assert.IsTrue(bench.Group(Network).IsChanged);
    }

    [TestMethod]
    public void LettersInANumber_StayWhenSomebodyElseChangesIt()
    {
        using var bench = new ViewBench(Backup);
        var app = bench.App;
        app.Find(Role.NumberBox, "Keep for").Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("x");
        app.PressKey(Key.Tab);
        bench.Machine.ChangeElsewhere(Backup, new SettingEdit("keepDays", SettingEditKind.Set, "4"));
        bench.Settle(Backup);
        app.Turn();
        Assert.AreEqual("x days", app.Find(Role.NumberBox, "Keep for").Value);
        Assert.AreEqual(GroupNoticeKind.Conflict, bench.Group(Backup).Notice!.Kind);
        app.Find(Role.Button, "Take theirs").Press();
        app.Turn();
        Assert.StartsWith("4", app.Find(Role.NumberBox, "Keep for").Value!);
        Assert.IsFalse(bench.Group(Backup).IsChanged);
    }

    [TestMethod]
    public void ClosingWithSave_SavesWhatWasThereAtTheAnswer()
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        app.Find(Role.TextBox, "Gateway").Fill("192.168.1.5");
        app.Find(Role.ToggleButton, "Backup").Press();
        app.Find(Role.TextBox, "Server").Fill("nas");
        app.RequestClose();
        app.WaitUntil(() => app.Exists(Role.Dialog));
        app.Find(Role.Dialog).Find(Role.Button, "Save").Press();
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));

        // While the question about the network is open, somebody goes on with the backup.
        OpenPage("Backup");
        app.Find(Role.TextBox, "Server").Fill("draft");
        app.Find(Role.PasswordBox, "Password").Focus();
        app.Type("abcdefgh");
        OpenPage("Network");
        app.Find(Role.Button, "Keep them").Press();
        app.WaitUntil(() => !app.IsRunning || app.Exists(Role.Dialog));
        Assert.IsTrue(app.IsRunning);
        Assert.AreEqual("\"nas\"", bench.Machine.GetValue(Backup, "server"));
        Assert.AreEqual(SettingJson.Null, bench.Machine.GetValue(Backup, "password"));

        void OpenPage(string name) => app.Find(Role.ToggleButton, node => node.Name!.StartsWith(name, StringComparison.Ordinal)).Press();
    }

    [TestMethod]
    public void EntryThatTheImageBrings_CanBeRemoved()
    {
        using var bench = new Bench(MelodySchemas.All);
        ChangeElsewhere(bench, "cards/a", """{"address":"1"}""");
        bench.Machine.ChangeState(Bench.Group, static state => state with { Values = [.. state.Values.Select(static value => value.Origin == SettingOrigin.Here ? value with { Origin = SettingOrigin.Image } : value)] });
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.App.WaitUntil(() => cards.Entries is [{ Members: [.., { Origin: SettingOrigin.Image }] }]);
        bench.App.Run(() => cards.Remove(cards.Entries[0]));
        bench.Save();
        Assert.AreEqual(1, bench.Machine.RequestCount);
        Assert.IsNull(bench.Saved("cards/a/address"));
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void EntryThatComesBack_EndsTheConflictAboutItsEnd()
    {
        using var bench = new Bench(MelodySchemas.All);
        ChangeElsewhere(bench, "cards/a", """{"address":"1"}""");
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.App.Run(() => cards.Remove(cards.Entries[0]));
        ChangeElsewhere(bench, "cards/a", """{"address":"2"}""");
        Assert.AreEqual(GroupNoticeKind.Conflict, bench.Editor.Notice!.Kind);
        bench.App.Run(() => cards.Add("a"));
        Assert.IsNull(bench.Editor.Notice);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void PasswordOfANewEntry_IsNotForTheOneOfSomebodyElse()
    {
        using var bench = new Bench(MelodySchemas.Accounts.Replace("\"type\": \"string\" }", "\"type\": \"string\", \"default\": \"me\" }", StringComparison.Ordinal));
        var accounts = (DictionarySetting)bench.Editor.Find("accounts")!;
        bench.App.Run(() => accounts.Add("mail"));
        GivePassword(bench, "accounts/mail/token", "12345678");
        ChangeElsewhere(bench, "accounts/mail", """{"user":"bob"}""");
        bench.Save();
        Assert.AreEqual(GroupNoticeKind.Conflict, bench.Editor.Notice!.Kind);
        Assert.AreEqual(SettingJson.Null, bench.Saved("accounts/mail/token") ?? SettingJson.Null);
    }

    [TestMethod]
    public void ConflictOfAPassword_EndsWhenSomebodyTakesItOut()
    {
        using var bench = new Bench(MelodySchemas.All);
        ChangeElsewhere(bench, "account", "\"alice\"");
        var input = GivePassword(bench, "password", "12345678");
        ChangeElsewhere(bench, "account", "\"bob\"");
        Assert.AreEqual(GroupNoticeKind.Conflict, bench.Editor.Notice!.Kind);
        bench.App.Run(input.Clear);
        Assert.IsNull(bench.Editor.Notice);
    }

    [TestMethod]
    public void RowAfterAReset_IsSaved()
    {
        using var bench = new ViewBench(Network);
        var app = bench.App;
        var list = (ListSetting)bench.Group(Network).Find("nameServers")!;
        app.Run(list.Reset);
        app.Run(() => list.Add());
        app.Find(Role.TextBox, $"Name servers {list.Items.Count}").Focus();
        app.Type("9.9.9.9");
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.Find(Role.Button, "Keep them").Press();
        bench.Settle(Network);
        Assert.Contains("9.9.9.9", bench.Machine.GetValue(Network, "nameServers")!);
        Assert.Contains("9.9.9.9", list.Value);
    }

    [TestMethod]
    public void NameThatWasTakenOut_IsAnError_AndClosingSaysSo()
    {
        const string machine = "practice.machine";
        using var bench = new ViewBench(machine);
        var app = bench.App;
        app.Find(Role.TextBox, "Name").Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.Delete);
        app.PressKey(Key.Tab);
        Assert.AreEqual(bench.Group(machine).Words.ValueIsMissing, bench.Group(machine).Find("name")!.Error);
        app.RequestClose();
        app.WaitUntil(() => app.Exists(Role.Dialog));
        app.Find(Role.Dialog).Find(Role.Button, "Save").Press();
        app.WaitUntil(() => !app.Exists(Role.Dialog));
        app.Turn();
        Assert.IsTrue(app.IsRunning);
        Assert.AreEqual(GroupNoticeKind.CheckValues, bench.Group(machine).Notice!.Kind);
        Assert.IsTrue(app.Find(Role.TextBox, "Name").IsFocused);
    }

    [TestMethod]
    public void LettersInANumber_GoWithAReset()
    {
        using var bench = new ViewBench("gallery");
        var app = bench.App;
        app.Find(Role.NumberBox, "Speed").Fill("130");
        app.Find(Role.NumberBox, "Speed").Fill("100");
        app.PressKey(Key.Tab);
        bench.Settle("gallery");
        var speed = (ValueSetting)bench.Group("gallery").Find("speed")!;
        Assert.AreEqual(SettingOrigin.Here, speed.Origin);
        app.Find(Role.NumberBox, "Speed").Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("x");
        app.Run(speed.Reset);
        bench.Settle("gallery");
        Assert.AreEqual("100 %", app.Find(Role.NumberBox, "Speed").Value);
        Assert.AreEqual(SettingOrigin.Default, speed.Origin);
    }

    [TestMethod]
    public void WhatWasRefused_IsStillSaidAfterTheRestIsSaved()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Machine.Check = static (_, get) => get("count") == "4" ? [new SettingProblem("count", "Four is taken.")] : [];
        bench.App.Run(() =>
        {
            bench.Value("count").Edit("4");
            bench.Value("isOn").Edit("false");
            bench.Editor.Commit();
        });
        bench.App.WaitUntil(() => bench.Saved("isOn") == "false" && !bench.Editor.IsSaving);
        Assert.AreEqual(GroupNoticeKind.CheckValues, bench.Editor.Notice?.Kind);
    }

    [TestMethod]
    public void SavingAgainWithErrors_IsSaidAgain()
    {
        using var bench = new Bench(MelodySchemas.All);
        var told = 0;
        bench.Session.NoticeGiven += (_, _) => told++;
        bench.Edit("count", "44");
        bench.Save();
        bench.Edit("count", "5");
        Assert.IsNull(bench.Editor.Notice);
        bench.Edit("count", "44");
        bench.Save();
        Assert.AreEqual(2, told);
    }

    private static TestSecret GivePassword(Bench bench, string path, string text)
    {
        var input = new TestSecret { Text = text };
        bench.App.Run(() => ((SecretSetting)bench.Editor.Find(path)!).Input = input);
        return input;
    }

    private static void ChangeElsewhere(Bench bench, string path, string value)
    {
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit(path, SettingEditKind.Set, value));
        bench.Settle();
    }
}
