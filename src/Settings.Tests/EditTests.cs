// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;

namespace Settings.Tests;

/// <summary>What somebody has written is never lost: not by a slow machine, a mistake, somebody else, or a connection that breaks.</summary>
[TestClass]
public sealed class EditTests
{
    [TestMethod]
    public void SafeGroup_SavesAtOnce()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        Assert.IsTrue(bench.Editor.SavesAtOnce);
        bench.Edit("count", "7");
        bench.Settle();
        Assert.AreEqual("7", bench.Saved("count"));
        Assert.IsFalse(bench.Editor.IsChanged);
        Assert.AreEqual(SettingOrigin.Here, bench.Value("count").Origin);

        // A value that is wrong waits, and does not keep the others.
        bench.Edit("count", "70");
        bench.Edit("isOn", "false");
        bench.Settle();
        Assert.AreEqual("7", bench.Saved("count"));
        Assert.AreEqual("false", bench.Saved("isOn"));
        Assert.AreEqual("Use a number from 1 to 10.", bench.Value("count").Error);
        Assert.AreEqual("70", bench.Value("count").Value);
    }

    [TestMethod]
    public void ChangeDuringASave_IsSavedAfterwards()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Machine.Latency = TimeSpan.FromSeconds(2);
        bench.Edit("count", "4");
        Assert.IsTrue(bench.Editor.IsSaving);
        bench.Edit("count", "5");
        bench.Edit("isOn", "false");
        bench.App.Advance(TimeSpan.FromSeconds(2));
        bench.App.WaitUntil(() => bench.Saved("count") == "4");
        Assert.AreEqual("5", bench.Value("count").Value);
        bench.App.WaitUntil(() => bench.Machine.RequestCount == 2);
        bench.App.Advance(TimeSpan.FromSeconds(2));
        bench.App.WaitUntil(() => bench.Saved("count") == "5");
        bench.Settle();
        Assert.AreEqual("false", bench.Saved("isOn"));
        Assert.IsNull(bench.Editor.Notice);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void GroupWithAPassword_WaitsForSave()
    {
        using var bench = new Bench(MelodySchemas.All);
        var secret = new TestSecret();
        ((SecretSetting)bench.Editor.Find("password")!).Input = secret;
        bench.Edit("account", "\"me\"");
        secret.Text = "abc";
        Assert.AreEqual("null", bench.Saved("account"));
        bench.Save();
        Assert.AreEqual(new GroupNotice(GroupNoticeKind.CheckValues), bench.Editor.Notice);
        Assert.AreEqual("password: Use 4 characters or more.", string.Join(", ", bench.Editor.GetErrors().Select(static setting => $"{setting.Path}: {setting.Error}")));
        Assert.AreEqual(0, bench.Machine.ChangeCount);

        secret.Text = "abcd";
        bench.Save();
        bench.Settle();
        Assert.AreEqual("\"me\"", bench.Saved("account"));
        Assert.AreEqual(SettingJson.Secret, bench.Saved("password"));
        Assert.AreEqual("", secret.Text);
        Assert.IsTrue(secret.Copies.TrueForAll(static copy => copy.IsDisposed));
        Assert.IsFalse(bench.Editor.IsChanged);

        // Another account has another password.
        bench.Edit("account", "\"you\"");
        Assert.IsTrue(((SecretSetting)bench.Editor.Find("password")!).IsLost);
    }

    [TestMethod]
    public void ChangeOfAnotherSetting_IsNoConflict()
    {
        using var bench = new Bench(MelodySchemas.Risky);
        bench.Edit("count", "4");
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("isOn", SettingEditKind.Set, "false"));
        bench.App.WaitUntil(() => bench.Value("isOn").Value == "false");
        Assert.IsNull(bench.Editor.Notice);
        Assert.AreEqual("4", bench.Value("count").Value);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ChangeOfTheSameSetting_AsksWhoseCounts(bool keepsMine)
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Edit("count", "4");
        bench.Edit("zone", "\"Here\"");
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("count", SettingEditKind.Set, "9"));
        bench.App.WaitUntil(() => bench.Editor.Notice is not null);
        Assert.AreEqual(GroupNoticeKind.Conflict, bench.Editor.Notice!.Kind);
        Assert.AreEqual("4", bench.Value("count").Value);
        Assert.AreEqual("9", bench.Value("count").Saved);

        // Save alone does not decide it.
        bench.Save();
        Assert.AreEqual(GroupNoticeKind.Conflict, bench.Editor.Notice!.Kind);
        Assert.AreEqual("9", bench.Saved("count"));
        if (keepsMine)
        {
            bench.Finish(bench.Editor.KeepMineAsync);
        }
        else
        {
            bench.App.Run(bench.Editor.TakeTheirs);
            Assert.AreEqual("9", bench.Value("count").Value);
            Assert.AreEqual("\"Here\"", bench.Value("zone").Value);
            bench.Save();
        }

        bench.Settle();
        Assert.AreEqual(keepsMine ? "4" : "9", bench.Saved("count"));
        Assert.AreEqual("\"Here\"", bench.Saved("zone"));
        Assert.IsNull(bench.Editor.Notice);
    }

    [TestMethod]
    public void ConflictOnTheWay_IsTriedAgainWhenOthersAreOther()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Machine.Latency = TimeSpan.FromSeconds(1);
        bench.Edit("count", "4");

        // The request is on its way with the old view.
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("isOn", SettingEditKind.Set, "false"));
        bench.App.Advance(TimeSpan.FromSeconds(1));
        bench.App.WaitUntil(() => bench.Machine.RequestCount == 2);
        bench.App.Advance(TimeSpan.FromSeconds(1));
        bench.App.WaitUntil(() => bench.Saved("count") == "4");
        bench.Settle();
        Assert.AreEqual("false", bench.Saved("isOn"));
        Assert.IsNull(bench.Editor.Notice);
    }

    [TestMethod]
    public void Failure_KeepsTheValueAndCanBeTriedAgain()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Machine.NextFailure = new SettingsException(SettingsFailure.Failed, "The disk is full.");
        bench.Edit("count", "4");
        bench.App.WaitUntil(() => bench.Editor.Notice is not null);
        Assert.AreEqual(new GroupNotice(GroupNoticeKind.Failed, "The disk is full."), bench.Editor.Notice);
        Assert.AreEqual("4", bench.Value("count").Value);
        bench.Finish(bench.Editor.RetryAsync);
        bench.Settle();
        Assert.AreEqual("4", bench.Saved("count"));
        Assert.IsNull(bench.Editor.Notice);
    }

    [TestMethod]
    public void LostAnswer_IsAskedForAgainWithTheSameChange()
    {
        using var bench = new Bench(MelodySchemas.All);
        var secret = new TestSecret { Text = "abcd" };
        ((SecretSetting)bench.Editor.Find("password")!).Input = secret;
        bench.Edit("count", "4");
        bench.Machine.LosesNextAnswer = true;
        bench.Save();
        Assert.AreEqual(GroupNoticeKind.Lost, bench.Editor.Notice!.Kind);
        Assert.AreEqual("abcd", secret.Text);
        bench.Finish(bench.Editor.RetryAsync);
        bench.Settle();
        Assert.IsNull(bench.Editor.Notice);
        Assert.AreEqual(1, bench.Machine.ChangeCount);
        Assert.IsFalse(bench.Editor.IsChanged);
        Assert.IsTrue(secret.Copies.TrueForAll(static copy => copy.IsDisposed));
    }

    [TestMethod]
    public void LostConnection_IsBackWithTryAgain()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Edit("count", "4");
        bench.Machine.Disconnect();
        bench.App.WaitUntil(() => bench.Editor.Notice is not null);
        Assert.AreEqual(GroupNoticeKind.Unreachable, bench.Editor.Notice!.Kind);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("isOn", SettingEditKind.Set, "false"));
        bench.Finish(bench.Editor.RetryAsync);
        bench.Settle();
        Assert.IsNull(bench.Editor.Notice);
        Assert.AreEqual("false", bench.Value("isOn").Value);
        Assert.AreEqual("4", bench.Saved("count"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void DangerousValues_ComeBackWhenNobodyKeepsThem(bool isKept)
    {
        using var bench = new Bench(MelodySchemas.Risky);
        bench.Edit("count", "4");
        Task? save = null;
        bench.App.Run(() => save = bench.Editor.SaveAsync());
        bench.App.WaitUntil(() => bench.Editor.Progress == SaveProgress.NeedsConfirmation);
        Assert.AreEqual(30, bench.Editor.SecondsLeft);
        for (var i = 0; i < 12; i++)
        {
            bench.App.Advance(TimeSpan.FromSeconds(1));
        }

        bench.App.WaitUntil(() => bench.Editor.SecondsLeft == 20);
        if (isKept)
        {
            bench.Finish(bench.Editor.ConfirmAsync);
        }
        else
        {
            bench.App.Advance(TimeSpan.FromSeconds(20));
        }

        bench.App.WaitUntil(() => save!.IsCompleted);
        bench.Settle();
        Assert.AreEqual(isKept ? "4" : "3", bench.Saved("count"));
        Assert.AreEqual("4", bench.Value("count").Value);
        Assert.AreEqual(!isKept, bench.Editor.IsChanged);
        Assert.AreEqual(isKept ? null : GroupNoticeKind.Undone, bench.Editor.Notice?.Kind);
        Assert.AreEqual(isKept, bench.Session.NextUndo is not null);
    }

    [TestMethod]
    public void RefusedValue_HasTheReasonUntilItIsAnother()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Machine.Check = static (_, get) => get("count") == "4" ? [new SettingProblem("count", "Four is taken."), new SettingProblem("servers/0", "Not this one.")] : [];
        bench.Edit("count", "4");
        bench.Save();
        Assert.AreEqual(GroupNoticeKind.CheckValues, bench.Editor.Notice!.Kind);
        Assert.AreEqual("Four is taken.", bench.Value("count").Error);
        Assert.AreEqual("Not this one.", bench.Editor.Find("servers")!.Error);
        bench.Edit("count", "5");
        Assert.IsNull(bench.Value("count").Error);
        bench.Edit("count", "4");
        Assert.AreEqual("Four is taken.", bench.Value("count").Error);
    }

    [TestMethod]
    public void Undo_BringsTheOldValueBack()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Edit("count", "4");
        bench.Settle();
        bench.Edit("count", "5");
        bench.Settle();
        bench.Finish(bench.Session.UndoAsync);
        bench.Settle();
        Assert.AreEqual("4", bench.Value("count").Value);
        bench.Finish(bench.Session.UndoAsync);
        bench.Settle();
        Assert.AreEqual("3", bench.Saved("count"));
        Assert.AreEqual(SettingOrigin.Default, bench.Value("count").Origin);
        Assert.IsNull(bench.Session.NextUndo);
        bench.Finish(bench.Session.RedoAsync);
        bench.Finish(bench.Session.RedoAsync);
        bench.Settle();
        Assert.AreEqual("5", bench.Saved("count"));

        // It does not write over somebody else.
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("count", SettingEditKind.Set, "9"));
        bench.App.WaitUntil(() => bench.Value("count").Value == "9");
        bench.Finish(bench.Session.UndoAsync);
        Assert.AreEqual("9", bench.Saved("count"));
        Assert.AreEqual(GroupNoticeKind.Failed, bench.Editor.Notice!.Kind);
    }

    [TestMethod]
    public void Undo_LeavesWhatIsWrittenSince()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Edit("count", "4");
        bench.Save();
        bench.Settle();
        bench.Edit("count", "5");
        bench.Finish(bench.Session.UndoAsync);
        bench.Settle();
        Assert.AreEqual("3", bench.Saved("count"));
        Assert.AreEqual("5", bench.Value("count").Value);
        Assert.IsNull(bench.Editor.Notice, "Nobody else was there.");
    }

    [TestMethod]
    public void Reset_LetsTheDefaultCountAgain()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        Assert.IsFalse(bench.Value("count").CanReset);
        bench.Edit("count", "4");
        bench.Settle();
        Assert.IsTrue(bench.Value("count").CanReset);
        bench.App.Run(bench.Value("count").Reset);
        bench.Settle();
        Assert.AreEqual("3", bench.Value("count").Value);
        Assert.AreEqual(SettingOrigin.Default, bench.Value("count").Origin);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void List_IgnoresEmptyRows()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        var servers = (ListSetting)bench.Editor.Find("servers")!;
        ValueSetting? row = null;
        bench.App.Run(() => row = servers.Add());
        Assert.IsFalse(servers.IsChanged);
        Write(row!, "b");
        bench.Settle();
        Assert.AreEqual("""["b"]""", bench.Saved("servers"));
        Assert.AreSame(row, servers.Items.Single(), "The row in which somebody writes stays.");
        bench.App.Run(() => servers.Add());
        Write(servers.Items[1], "a");
        bench.Settle();
        bench.App.Run(() => servers.Move(servers.Items[1], -1));
        bench.Settle();
        Assert.AreEqual("""["a","b"]""", bench.Saved("servers"));
        bench.App.Run(() => servers.Add());
        Assert.IsFalse(servers.CanAdd);
        bench.App.Run(() => servers.Remove(servers.Items[0]));
        bench.Settle();
        Assert.AreEqual("""["b"]""", bench.Saved("servers"));
        Assert.HasCount(2, servers.Items);

        void Write(ValueSetting item, string text) => bench.App.Run(() =>
        {
            item.Edit(SettingJson.Write(text));
            servers.AfterEdit();
        });
    }

    [TestMethod]
    public void Entry_ComesAndGoes()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        EntrySetting? entry = null;
        bench.App.Run(() => entry = cards.Add("eth/0"));
        bench.App.Run(bench.Editor.Commit);
        Assert.AreEqual(0, bench.Machine.ChangeCount, "It has no address yet.");
        Assert.AreEqual("This one is there already.", cards.CheckKey("eth/0"));
        bench.Edit("cards/eth~10/address", "\"10.0.0.2\"");
        bench.Settle();
        Assert.AreEqual("\"10.0.0.2\"", bench.Saved("cards/eth~10/address"));
        Assert.IsFalse(entry!.IsNew);
        bench.App.Run(() => cards.Remove(entry));
        bench.Settle();
        Assert.IsNull(bench.Saved("cards/eth~10/address"));
        bench.Finish(bench.Session.UndoAsync);
        bench.Settle();
        Assert.AreEqual("\"10.0.0.2\"", bench.Saved("cards/eth~10/address"));
        Assert.AreEqual("eth/0", cards.Entries.Single().Key);
    }

    [TestMethod]
    public void EntryThatSomebodyElseRemoves_IsAskedFor()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("cards/a", SettingEditKind.Set, """{"address":"1"}"""));
        bench.App.WaitUntil(() => bench.Editor.Find("cards/a/address") is not null);
        bench.Edit("cards/a/address", "\"2\"");
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("cards/a", SettingEditKind.Remove));
        bench.App.WaitUntil(() => bench.Editor.Notice?.Kind == GroupNoticeKind.Conflict);
        bench.Finish(bench.Editor.KeepMineAsync);
        bench.Settle();
        Assert.AreEqual("\"2\"", bench.Saved("cards/a/address"));
    }

    [TestMethod]
    public void FixedValue_CannotBeChanged()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Machine.ChangeState(Bench.Group, static state => state with { Values = [.. state.Values.Select(static value => value.Path == "count" ? value with { Origin = SettingOrigin.Fixed } : value)] });
        bench.App.WaitUntil(() => bench.Value("count").Origin == SettingOrigin.Fixed);
        Assert.IsFalse(bench.Value("count").CanChange);
        Assert.IsTrue(bench.Value("zone").CanChange);
        bench.Machine.ChangeState(Bench.Group, static state => state with { IsReadOnly = true });
        bench.App.WaitUntil(() => bench.Editor.IsReadOnly);
        Assert.IsFalse(bench.Value("zone").CanChange);
    }

    [TestMethod]
    public void Session_EndsAllStreams()
    {
        var bench = new Bench(MelodySchemas.All);
        Assert.AreEqual(1, bench.Machine.WatcherCount);
        bench.App.Run(bench.Session.Dispose);
        bench.App.WaitUntil(() => bench.Machine.WatcherCount == 0);
        bench.Dispose();
    }

    /// <summary>A field for a password without a view.</summary>
    private sealed class TestSecret : ISecretInput
    {
        private readonly State<string> _text = new("");

        public string Text
        {
            get => _text.Value;
            set => _text.Value = value;
        }

        public List<Secret> Copies { get; } = [];

        public int Length => Text.Length;

        public Secret Copy()
        {
            var copy = new Secret(Text);
            Copies.Add(copy);
            return copy;
        }

        public void Clear() => Text = "";
    }
}
