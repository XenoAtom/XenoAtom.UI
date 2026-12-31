// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;

namespace Settings.Tests;

/// <summary>What happens while a save is on its way: somebody goes on writing, somebody else is faster, or the connection breaks.</summary>
[TestClass]
public sealed class SlowTests
{
    private static readonly TimeSpan s_latency = TimeSpan.FromSeconds(1);

    [TestMethod]
    public void ValueThatGoesBack_CountsAfterTheOneOnItsWay()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Machine.Latency = s_latency;
        bench.Edit("isOn", "false");
        bench.Edit("isOn", "true");
        Assert.IsTrue(bench.Editor.IsChanged);

        // The change of something else in between does not lose it.
        bench.Machine.ChangeState(Bench.Group, static state => state);
        bench.App.Turn();
        FinishRequests(bench, 3);
        Assert.AreEqual("true", bench.Saved("isOn"));
        Assert.AreEqual("true", bench.Value("isOn").Value);
        Assert.IsFalse(bench.Editor.IsChanged);
        Assert.IsNull(bench.Editor.Notice);
    }

    [TestMethod]
    public void RowThatGoesAgain_IsGoneInTheEnd()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Machine.Latency = s_latency;
        var servers = (ListSetting)bench.Editor.Find("servers")!;
        bench.App.Run(() =>
        {
            servers.Add().Edit("\"a\"");
            servers.AfterEdit();
        });
        bench.App.Run(() => servers.Remove(servers.Items[0]));
        FinishRequests(bench, 2);
        Assert.AreEqual("[]", bench.Saved("servers"));
        Assert.IsEmpty(servers.Items);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void EntryThatGoesAgain_IsGoneInTheEnd()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Machine.Latency = s_latency;
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.App.Run(() => cards.Add("a"));
        bench.Edit("cards/a/address", "\"1\"");
        bench.App.Run(() => cards.Remove(cards.Entries[0]));
        FinishRequests(bench, 2);
        Assert.IsNull(bench.Saved("cards/a/address"));
        Assert.IsEmpty(cards.Entries);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void EntryThatComesBack_IsThereInTheEnd()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("cards/a", SettingEditKind.Set, """{"address":"1"}"""));
        bench.App.WaitUntil(() => bench.Editor.Find("cards/a") is not null);
        bench.Machine.Latency = s_latency;
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.App.Run(() => cards.Remove(cards.Entries[0]));
        bench.App.Run(() => cards.Add("a"));
        bench.Edit("cards/a/address", "\"2\"");
        FinishRequests(bench, 2);
        Assert.AreEqual("\"2\"", bench.Saved("cards/a/address"));
        Assert.HasCount(1, cards.Entries);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void CardThatGoesDuringItsTrial_GoesWithTheNextSave()
    {
        using var bench = new Bench(MelodySchemas.Risky);
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.App.Run(() => cards.Add("a"));
        bench.Edit("cards/a/address", "\"1\"");
        SaveAndKeep(bench, () => bench.App.Run(() => cards.Remove(cards.Entries[0])));
        Assert.IsEmpty(cards.Entries);
        Assert.IsTrue(bench.Editor.IsChanged);
        SaveAndKeep(bench);
        Assert.IsNull(bench.Saved("cards/a/address"));
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void EntryThatWasNeverSaved_LeavesNothing()
    {
        using var bench = new Bench(MelodySchemas.All);
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.App.Run(() => cards.Add("a"));
        bench.Edit("cards/a/address", "\"1\"");
        bench.Machine.NextFailure = new SettingsException(SettingsFailure.Failed, "The disk is full.");
        bench.Machine.Latency = s_latency;
        var save = bench.Start(() => bench.Editor.SaveAsync());
        bench.App.Run(() => cards.Remove(cards.Entries[0]));
        bench.PassTime(save);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    [DataRow("\"A zone with a name that is much too long\"")]
    [DataRow("\"There\"")]
    public void ConflictOnTheWay_SendsWhatWasSaved_AndNothingNewer(string newer)
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Machine.Latency = s_latency;
        bench.Edit("zone", "\"Here\"");
        var save = bench.Start(() => bench.Editor.SaveAsync());
        bench.Edit("zone", newer);
        bench.Edit("count", "5");
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("isOn", SettingEditKind.Set, "false"));
        bench.PassTime(save);
        Assert.AreEqual("\"Here\"", bench.Saved("zone"));
        Assert.AreEqual("3", bench.Saved("count"), "Nobody has saved it.");
        Assert.AreEqual(newer, bench.Value("zone").Value);
        Assert.AreEqual("5", bench.Value("count").Value);
        Assert.IsTrue(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void OldSave_HidesNoLaterConflict()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Machine.NextFailure = new SettingsException(SettingsFailure.Failed, "The disk is full.");
        bench.Edit("count", "4");
        bench.Save();
        bench.Edit("count", "5");
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("count", SettingEditKind.Set, "4"));
        bench.App.WaitUntil(() => bench.Editor.Notice?.Kind == GroupNoticeKind.Conflict);

        // The same after an undo that has changed no value: here the default is written.
        bench.App.Run(bench.Editor.Discard);
        bench.Edit("count", "3");
        bench.Save();
        bench.Settle();
        bench.App.Run(bench.Value("count").Reset);
        bench.Save();
        bench.Settle();
        bench.Finish(bench.Session.UndoAsync);
        bench.Settle();
        bench.Edit("count", "5");
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("count", SettingEditKind.Set, "9"));
        bench.App.WaitUntil(() => bench.Editor.Notice?.Kind == GroupNoticeKind.Conflict);
    }

    [TestMethod]
    public void Undo_NeverWritesOverSomebodyElse()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Edit("count", "4");
        bench.Settle();

        // They are faster than the undo.
        bench.Machine.Latency = s_latency;
        var undo = bench.Start(bench.Session.UndoAsync);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("count", SettingEditKind.Set, "9"));
        bench.PassTime(undo);
        Assert.AreEqual("9", bench.Saved("count"));
        Assert.AreEqual(GroupNoticeKind.Failed, bench.Editor.Notice!.Kind);
        Assert.IsNull(bench.Session.NextUndo);
    }

    [TestMethod]
    public void UndoOfAReset_AndRedo_NeverWriteOverSomebodyElse()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Edit("count", "4");
        bench.Settle();
        bench.Finish(bench.Session.UndoAsync);
        bench.Settle();
        ChangeElsewhere("count", "9");
        bench.Finish(bench.Session.RedoAsync);
        Assert.AreEqual("9", bench.Saved("count"));
        Assert.IsNull(bench.Session.NextRedo);

        bench.App.Run(bench.Value("count").Reset);
        bench.Settle();
        ChangeElsewhere("count", "8");
        bench.Finish(bench.Session.UndoAsync);
        Assert.AreEqual("8", bench.Saved("count"));

        void ChangeElsewhere(string path, string value)
        {
            bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit(path, SettingEditKind.Set, value));
            bench.App.WaitUntil(() => bench.Value(path).Value == value);
        }
    }

    [TestMethod]
    public void UndoOfAnEntry_LeavesItWhenSomebodyElseHasChangedIt()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.App.Run(() => cards.Add("a"));
        bench.Edit("cards/a/address", "\"1\"");
        bench.Settle();
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("cards/a/address", SettingEditKind.Set, "\"2\""));
        bench.App.WaitUntil(() => bench.Value("cards/a/address").Value == "\"2\"");
        bench.Finish(bench.Session.UndoAsync);
        Assert.AreEqual("\"2\"", bench.Saved("cards/a/address"));

        bench.App.Run(() => cards.Remove(cards.Entries[0]));
        bench.Settle();
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("cards/a", SettingEditKind.Set, """{"address":"3"}"""));
        bench.App.WaitUntil(() => bench.Editor.Find("cards/a") is not null);
        bench.Finish(bench.Session.UndoAsync);
        Assert.AreEqual("\"3\"", bench.Saved("cards/a/address"));
    }

    [TestMethod]
    public void ChangeDuringAnUndo_IsSavedAfterwards()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Edit("count", "4");
        bench.Settle();
        bench.Machine.Latency = s_latency;
        _ = bench.Start(bench.Session.UndoAsync);
        bench.Edit("isOn", "false");
        FinishRequests(bench, 3);
        Assert.AreEqual("3", bench.Saved("count"));
        Assert.AreEqual("false", bench.Saved("isOn"));
        Assert.IsFalse(bench.Editor.IsChanged);
        Assert.IsNull(bench.Session.NextRedo, "A new change ends what can be made again.");
        Assert.AreEqual("isOn", bench.Session.NextUndo!.Edits.Single().Path);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void LostUndo_CanBeTriedAgain(bool hasHappened)
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Edit("count", "4");
        bench.Settle();
        if (hasHappened)
        {
            bench.Machine.LosesNextAnswer = true;
        }
        else
        {
            bench.Machine.NextFailure = new SettingsException(SettingsFailure.Lost, "The machine does not answer.");
        }

        bench.Finish(bench.Session.UndoAsync);
        Assert.AreEqual(GroupNoticeKind.Lost, bench.Editor.Notice!.Kind);
        bench.Finish(bench.Editor.RetryAsync);
        bench.Settle();
        Assert.AreEqual("3", bench.Saved("count"));
        Assert.IsNull(bench.Editor.Notice);
        Assert.IsNull(bench.Session.NextUndo);
        Assert.IsNotNull(bench.Session.NextRedo);
        Assert.AreEqual(2, bench.Machine.ChangeCount);
    }

    [TestMethod]
    public void SaveWithoutAWatcher_ReadsTheSourceAgain()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Machine.Disconnect();
        bench.App.WaitUntil(() => bench.Editor.Notice?.Kind == GroupNoticeKind.Unreachable);
        bench.Edit("count", "4");
        bench.App.WaitUntil(() => bench.Saved("count") == "4" && !bench.Editor.IsSaving);
        bench.Settle();
        Assert.IsFalse(bench.Editor.IsChanged);
        Assert.IsNull(bench.Editor.Notice);
        Assert.AreEqual(1, bench.Machine.WatcherCount);
    }

    [TestMethod]
    public void WatcherThatEndsDuringASave_IsKnownAtOnce()
    {
        using var bench = new Bench(MelodySchemas.All);
        var saved = 0;
        bench.App.Run(() => bench.Session.Saved += _ => saved++);
        bench.Machine.Latency = s_latency;
        bench.Edit("count", "4");
        bench.Machine.StopsTelling = true;
        var save = bench.Start(() => bench.Editor.SaveAsync());
        bench.App.WaitUntil(() => bench.Machine.RequestCount == 1);
        bench.App.Advance(s_latency);
        bench.App.WaitUntil(() => bench.Saved("count") == "4");
        bench.App.Turn();
        bench.Machine.Disconnect();

        // The clock stands still, so it does not wait for its time to run out.
        bench.App.WaitUntil(() => save.IsCompleted);
        Assert.AreEqual(GroupNoticeKind.Lost, bench.Editor.Notice!.Kind);
        Assert.AreEqual(0, saved, "The page still shows it as not saved.");
        bench.Machine.StopsTelling = false;
        bench.Machine.Latency = TimeSpan.Zero;
        bench.Finish(bench.Editor.RetryAsync);
        bench.Settle();
        Assert.IsFalse(bench.Editor.IsChanged);
        Assert.IsNull(bench.Editor.Notice);
        Assert.AreEqual(1, saved);
        Assert.AreEqual(1, bench.Machine.ChangeCount);
    }

    [TestMethod]
    public void Refusal_BelongsToTheValueThatWasSent()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Machine.Check = static (_, get) => get("count") == "4" ? [new SettingProblem("count", "Four is taken.")] : [];
        bench.Machine.Latency = s_latency;
        bench.Edit("count", "4");
        var save = bench.Start(() => bench.Editor.SaveAsync());
        bench.Edit("count", "5");
        bench.PassTime(save);
        Assert.IsNull(bench.Value("count").Error);
        Assert.AreEqual(new GroupNotice(GroupNoticeKind.Failed, "Four is taken."), bench.Editor.Notice);
        bench.Machine.Latency = TimeSpan.Zero;
        bench.Save();
        bench.Settle();
        Assert.AreEqual("5", bench.Saved("count"));
    }

    [TestMethod]
    public void Refusal_EndsWhenWhatItWasAboutIsAnother()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Machine.Check = static (_, get) => get("count") == "4" && get("isOn") == "true" ? [new SettingProblem("count", "Four needs it off.")] : [];
        bench.Edit("count", "4");
        bench.Save();
        Assert.AreEqual("Four needs it off.", bench.Value("count").Error);

        // Only the machine knows whether it is right now.
        bench.Edit("isOn", "false");
        bench.Save();
        bench.Settle();
        Assert.AreEqual("4", bench.Saved("count"));
        Assert.IsNull(bench.Editor.Notice);
    }

    [TestMethod]
    public void RefusedValue_DoesNotKeepOthersThatCountAtOnce()
    {
        using var bench = new Bench(MelodySchemas.WithoutPassword);
        bench.Machine.Check = static (_, get) => get("count") == "4" ? [new SettingProblem("count", "Four is taken.")] : [];
        bench.Edit("count", "4");
        bench.App.WaitUntil(() => bench.Value("count").Error is not null && !bench.Editor.IsSaving);
        bench.Edit("isOn", "false");
        bench.App.WaitUntil(() => bench.Saved("isOn") == "false");
        bench.Settle();
        Assert.AreEqual("4", bench.Value("count").Value);
        Assert.AreEqual("Four is taken.", bench.Value("count").Error);
        Assert.AreEqual("3", bench.Saved("count"));
    }

    [TestMethod]
    public void SummaryOfErrors_EndsWithTheLastOne()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Edit("count", "70");
        bench.Save();
        Assert.AreEqual(GroupNoticeKind.CheckValues, bench.Editor.Notice!.Kind);
        bench.Edit("count", "3");
        Assert.IsNull(bench.Editor.Notice);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void ListThatIsReset_HasTheRowsOfTheDefault()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("servers", SettingEditKind.Set, """["a"]"""));
        var servers = (ListSetting)bench.Editor.Find("servers")!;
        bench.App.WaitUntil(() => servers.Items.Count == 1);
        bench.App.Run(servers.Reset);
        bench.Save();
        bench.Settle();
        Assert.IsEmpty(servers.Items);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void EmptyNewRow_KeepsNothingElse()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.App.Run(() => ((ListSetting)bench.Editor.Find("servers")!).Add());
        bench.Edit("count", "4");
        bench.Save();
        bench.Settle();
        Assert.AreEqual("4", bench.Saved("count"));
        Assert.IsNull(bench.Editor.Notice);
    }

    [TestMethod]
    public void NumberThatIsTakenOutOfARow_IsNoRow()
    {
        using var bench = new Bench(MelodySchemas.All.Replace("""{ "type": "string", "minLength": 1 }""", """{ "type": "integer" }""", StringComparison.Ordinal));
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("servers", SettingEditKind.Set, "[80,81]"));
        var servers = (ListSetting)bench.Editor.Find("servers")!;
        bench.App.WaitUntil(() => servers.Items.Count == 2);
        bench.App.Run(() =>
        {
            servers.Items[0].Edit("\"\"");
            servers.AfterEdit();
        });
        bench.Save();
        bench.Settle();
        Assert.AreEqual("[81]", bench.Saved("servers"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void RemovedCard_ThatSomebodyElseChanges_IsAskedFor(bool keepsMine)
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("cards/a", SettingEditKind.Set, """{"address":"1"}"""));
        var cards = (DictionarySetting)bench.Editor.Find("cards")!;
        bench.App.WaitUntil(() => cards.Entries.Count == 1);
        bench.App.Run(() => cards.Remove(cards.Entries[0]));
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("cards/a/address", SettingEditKind.Set, "\"2\""));
        bench.App.WaitUntil(() => bench.Editor.Notice?.Kind == GroupNoticeKind.Conflict);
        if (keepsMine)
        {
            bench.Finish(bench.Editor.KeepMineAsync);
            bench.Settle();
            Assert.IsNull(bench.Saved("cards/a/address"));
        }
        else
        {
            bench.App.Run(bench.Editor.TakeTheirs);
            Assert.AreEqual("\"2\"", bench.Value("cards/a/address").Value);
        }

        Assert.IsNull(bench.Editor.Notice);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void SessionThatEndsWhileItLoads_ReadsNothing()
    {
        using var bench = new Bench(MelodySchemas.All);
        bench.App.Run(() =>
        {
            var source = new EndingSource(bench.Machine);
            var session = new SettingsSession(source, bench.Session.Words, TimeProvider.System);
            source.Asked = session.Dispose;
            _ = session.LoadAsync();
            Assert.IsEmpty(session.Groups);
        });
    }

    /// <summary>Saves, does something during the trial, and keeps the values.</summary>
    private static void SaveAndKeep(Bench bench, Action? during = null)
    {
        var save = bench.Start(() => bench.Editor.SaveAsync());
        bench.App.WaitUntil(() => bench.Editor.Progress == SaveProgress.NeedsConfirmation);
        during?.Invoke();
        bench.Finish(bench.Editor.ConfirmAsync);
        bench.App.WaitUntil(() => save.IsCompleted);
        bench.Settle();
    }

    /// <summary>Lets time pass until so many requests have come and nothing is left to do.</summary>
    private static void FinishRequests(Bench bench, int count)
    {
        bench.PassTime(() => bench.Machine.RequestCount >= count && !bench.Editor.IsSaving && bench.Editor.State!.View == bench.Machine.GetView(Bench.Group));
    }

    /// <summary>A source in which the session ends at the moment when the groups are there.</summary>
    private sealed class EndingSource(ISettingsSource source) : ISettingsSource
    {
        public Action? Asked { get; set; }

        public Task<IReadOnlyList<SettingsGroup>> ListAsync(CancellationToken cancellationToken = default)
        {
            Asked?.Invoke();
            return source.ListAsync(CancellationToken.None);
        }

        public Task<string> DescribeAsync(string group, CancellationToken cancellationToken = default) => source.DescribeAsync(group, cancellationToken);

        public IAsyncEnumerable<SettingsState> WatchAsync(string group, CancellationToken cancellationToken = default) => source.WatchAsync(group, cancellationToken);

        public void Refresh() => source.Refresh();

        public IAsyncEnumerable<SaveStep> SaveAsync(SaveRequest request, CancellationToken cancellationToken = default) => source.SaveAsync(request, cancellationToken);

        public Task ConfirmAsync(string id, CancellationToken cancellationToken = default) => source.ConfirmAsync(id, cancellationToken);
    }
}
