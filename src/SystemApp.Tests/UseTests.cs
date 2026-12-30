// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace SystemApp.Tests;

/// <summary>What somebody does with the app.</summary>
[TestClass]
public class UseTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void End_AsksFirst(bool isSure)
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").Click();
        bench.App.PressKey(Key.E, KeyModifiers.Control);
        Assert.IsEmpty(bench.Source.Done);
        var run = bench.Entry("melody.audio").Peek().Run;
        bench.App.Find(Role.Button, isSure ? "End it" : "Keep it").Click();
        bench.App.FinishMotion();
        if (!isSure)
        {
            Assert.IsEmpty(bench.Source.Done);
            return;
        }

        Assert.AreEqual(("melody.audio", run, EntryActions.Stop, ActionResult.Done), bench.Source.Done.Single());
        bench.Pass(1);
        Assert.AreEqual(EntryState.Stopped, bench.Entry("melody.audio").Peek().State);
        Assert.IsTrue(bench.App.Find(Role.Button, "Start").IsEnabled);
    }

    /// <summary>The safe answer is the one that Enter gives.</summary>
    [TestMethod]
    public void EnterInTheQuestion_KeepsIt()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").Click();
        bench.App.PressKey(Key.E, KeyModifiers.Control);
        bench.App.PressKey(Key.Enter);
        bench.App.FinishMotion();
        Assert.IsEmpty(bench.App.FindAll(Role.Dialog));
        Assert.IsEmpty(bench.Source.Done);
    }

    [TestMethod]
    public void AnotherRunUnderTheQuestion_IsLeftAlone()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").Click();
        bench.App.PressKey(Key.E, KeyModifiers.Control);
        bench.Source.Restart("melody.audio");

        // The app has seen the new one already, and still ends only the one that the question was about.
        bench.Pass(2);
        bench.App.Find(Role.Button, "End it").Click();
        bench.App.FinishMotion();
        Assert.AreEqual(ActionResult.Replaced, bench.Source.Done.Single().Result);
        bench.Pass(1);
        Assert.AreEqual(EntryState.Running, bench.Entry("melody.audio").Peek().State);
        Assert.Contains("left alone", bench.App.GetTree());
    }

    [TestMethod]
    public void OneThatIsNeeded_CannotBeEnded()
    {
        using var bench = new SystemBench();
        bench.Row("melody.display").Click();
        Assert.IsFalse(bench.CanEnd);
        bench.App.PressKey(Key.E, KeyModifiers.Control);
        Assert.IsEmpty(bench.App.FindAll(Role.Dialog));
    }

    [TestMethod]
    public void OnAnotherPage_NothingCanBeEnded()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").Click();
        bench.App.PressKey(Key.D1, KeyModifiers.Control);
        bench.App.PressKey(Key.E, KeyModifiers.Control);
        Assert.IsEmpty(bench.App.FindAll(Role.Dialog));
        bench.App.PressKey(Key.D2, KeyModifiers.Control);
        Assert.IsTrue(bench.CanEnd, "It is still selected.");
    }

    [TestMethod]
    public void WhileNobodySeesIt_NothingIsMeasured()
    {
        using var bench = new SystemBench();
        bench.Pass(3);
        bench.App.ChangeState(WindowState.Hidden);
        bench.Pass(1);
        var count = bench.Source.ReadCount;
        var turns = bench.App.CountWork(() => bench.App.Advance(TimeSpan.FromHours(1)));
        Assert.AreEqual(count, bench.Source.ReadCount);
        Assert.AreEqual(0, turns.Frames);
        bench.App.ChangeState(WindowState.Active);
        bench.Pass(2);
        Assert.IsInRange(count + 2, count + 4, bench.Source.ReadCount);
    }

    [TestMethod]
    public void AServiceHasOneWindow_WhichKeepsTheAppAwake()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").DoubleClick();
        Assert.HasCount(2, bench.App.Application.Windows);
        bench.App.FindWindow("System").Activate();
        bench.Row("melody.audio").DoubleClick();
        Assert.HasCount(2, bench.App.Application.Windows);
        var window = bench.App.FindWindow("melody.audio");
        Assert.IsTrue(window.IsActive);

        bench.App.FindWindow("System").ChangeState(WindowState.Hidden);
        var count = bench.Source.ReadCount;
        bench.Pass(3);
        Assert.IsGreaterThan(count + 1, bench.Source.ReadCount);
        window.RequestClose();
        bench.Pass(1);
        count = bench.Source.ReadCount;
        bench.Pass(5);
        Assert.AreEqual(count, bench.Source.ReadCount);
    }

    [TestMethod]
    public void TheMainWindow_ClosesTheOthers()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").DoubleClick();
        bench.App.FindWindow("System").RequestClose();
        Assert.IsFalse(bench.App.IsRunning);
    }

    [TestMethod]
    public void WithoutAnAnswer_NothingCanBeDone_UntilItComesBack()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").Click();
        bench.Source.IsAway = true;
        bench.Pass(2);
        Assert.IsNotNull(bench.Session.LostSince);
        Assert.IsFalse(bench.CanEnd);
        Assert.HasCount(48, bench.Session.Entries);
        bench.Source.IsAway = false;
        bench.Pass(2);
        Assert.IsNull(bench.Session.LostSince);
        Assert.IsTrue(bench.CanEnd);
    }

    /// <summary>The connection goes while the question is open. It works again when the answer comes, but nobody has seen the values of now.</summary>
    [TestMethod]
    public void AnAnswerWithoutAConnection_DoesNothing()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").Click();
        bench.App.PressKey(Key.E, KeyModifiers.Control);
        bench.Source.IsAway = true;
        bench.Pass(2);
        Assert.IsNotNull(bench.Session.LostSince);
        bench.Source.IsAway = false;
        bench.App.Find(Role.Button, "End it").Click();
        bench.App.FinishMotion();
        Assert.IsEmpty(bench.Source.Done);
        Assert.Contains("does not answer", bench.App.GetTree());
    }

    [TestMethod]
    public void AnActionThatGetsNoAnswer_SaysThatTheConnectionIsLost()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").Click();
        bench.App.PressKey(Key.E, KeyModifiers.Control);
        bench.Source.IsAway = true;
        bench.App.Find(Role.Button, "End it").Click();
        Assert.IsNotNull(bench.Session.LostSince);
        Assert.IsFalse(bench.CanEnd);
        bench.Source.IsAway = false;
        bench.Pass(2);
        Assert.IsNull(bench.Session.LostSince);
    }

    [TestMethod]
    public void AWindowOfAService_SaysSinceWhenThereIsNoAnswer()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").DoubleClick();
        bench.Source.IsAway = true;
        bench.Pass(2);
        Assert.Contains("No answer since", bench.App.FindWindow("melody.audio").GetTree());
    }

    [TestMethod]
    public void AServiceThatComesBack_IsTheSameInEachView()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").Click();
        bench.App.PressKey(Key.O, KeyModifiers.Control);
        bench.App.FindWindow("System").Activate();
        bench.Source.Remove("melody.audio");
        bench.Pass(2);
        Assert.Contains("It ended at", bench.App.GetTree());
        bench.Source.Return("melody.audio");
        bench.Pass(2);
        Assert.DoesNotContain("It ended at", bench.App.GetTree());
        Assert.DoesNotContain("It ended at", bench.App.FindWindow("melody.audio").GetTree());
        Assert.AreEqual(bench.Entry("melody.audio").Key, bench.System.Grid.Selection.Keys.Single());
        Assert.IsTrue(bench.App.FindWindow("melody.audio").Find(Role.Button, "End…").IsEnabled);
        Assert.HasCount(48, bench.Session.Entries);
    }

    [TestMethod]
    public void AServiceThatStarts_LeavesThoseThatHaveStopped()
    {
        using var bench = new SystemBench();
        bench.App.Find(Role.RadioButton, "Stopped").Click();
        Assert.IsNotNull(bench.Row("melody.bluetooth"));
        bench.App.LeavePointer();
        bench.Source.Restart("melody.bluetooth");
        bench.Pass(2);
        Assert.IsEmpty(bench.App.FindAll(Role.Row, static row => row.Name?.StartsWith("melody.bluetooth", StringComparison.Ordinal) == true));
    }

    [TestMethod]
    public void ThePalette_ShowsAServiceThatTheFilterHides()
    {
        using var bench = new SystemBench();
        bench.App.Find(Role.RadioButton, "Running").Click();
        bench.App.PressKey(Key.K, KeyModifiers.Control);
        bench.App.Type("show melody.blue");
        bench.App.PressKey(Key.Enter);
        bench.App.FinishMotion();
        Assert.IsTrue(bench.Row("melody.bluetooth").IsSelected);
    }

    [TestMethod]
    public void OneThatHasEnded_KeepsItsLastValues()
    {
        using var bench = new SystemBench();
        bench.Row("melody.audio").Click();
        bench.Source.Remove("melody.audio");
        bench.Pass(2);
        Assert.HasCount(47, bench.Session.Entries);
        Assert.Contains("It ended at", bench.App.GetTree());
        Assert.IsFalse(bench.CanEnd);
        bench.Row("melody.time").Click();
        Assert.DoesNotContain("It ended at", bench.App.GetTree());
    }

    [TestMethod]
    public void Rows_RestBelowThePointer()
    {
        using var bench = new SystemBench();
        bench.App.Find(Role.ColumnHeader, "Load").Click();
        bench.App.LeavePointer();
        bench.Pass(3);
        var order = GetOrder();
        bench.Pass(6);
        Assert.AreNotEqual(order, GetOrder(), "The largest load comes first again and again.");
        bench.App.FindAll(Role.Row)[3].Hover();
        order = GetOrder();
        bench.Pass(6);
        Assert.AreEqual(order, GetOrder());

        string GetOrder() => string.Join(" ", bench.App.FindAll(Role.Row).Select(static row => row.Name?.Split(',')[0]));
    }

    [TestMethod]
    public void ThePalette_FindsAService()
    {
        using var bench = new SystemBench();
        bench.App.PressKey(Key.D3, KeyModifiers.Control);
        bench.App.PressKey(Key.K, KeyModifiers.Control);
        bench.App.Type("show melody.sens");
        bench.App.PressKey(Key.Enter);
        bench.App.FinishMotion();
        Assert.IsTrue(bench.Row("melody.sensors").IsSelected);
        Assert.Contains("Light and position", bench.App.GetTree());
        bench.App.PressKey(Key.Down);
        Assert.IsTrue(bench.Row("melody.files").IsSelected, "The grid has the keyboard.");
    }

    [TestMethod]
    public void WithOneWindow_TheDetailsTakeThePlaceOfThePage()
    {
        using var bench = new SystemBench(new SizeF64(700, 560), without: PlatformFeatures.SeveralWindows);
        bench.Row("melody.printing").DoubleClick();
        bench.App.FinishMotion();
        Assert.HasCount(1, bench.App.Application.Windows);
        Assert.IsEmpty(bench.App.FindAll(Role.Row));
        Assert.IsNotNull(bench.App.Find(Role.Log, "Log of melody.printing"));
        bench.App.Find(Role.Button, "Back").Click();
        Assert.IsTrue(bench.Row("melody.printing").IsSelected);
    }

    [TestMethod]
    public void ErrorsInTheLog_AreCountedUntilSomebodyLooks()
    {
        using var bench = new SystemBench();
        Assert.AreEqual("1", bench.App.Find(Role.ListItem, "Log").Value);
        bench.App.PressKey(Key.D4, KeyModifiers.Control);
        bench.App.PressKey(Key.D2, KeyModifiers.Control);
        Assert.IsNull(bench.App.Find(Role.ListItem, "Log").Value);
        bench.Source.IsAway = true;
        bench.Pass(2);
        Assert.AreEqual("1", bench.App.Find(Role.ListItem, "Log").Value);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    [DataRow(7)]
    [DataRow(8)]
    [DataRow(9)]
    [DataRow(10)]
    [DataRow(11)]
    [DataRow(12)]
    public void AnythingSomebodyDoes_LeavesTheAppAsItShouldBe(int seed)
        => TestApplication.Explore(static () => Shell.SystemWindow.Create(new Sources.PracticeSource(Application.Current.TimeProvider)), seed, 150, new TestOptions { Features = new TestOptions().Features & ~(seed % 2 == 0 ? PlatformFeatures.None : PlatformFeatures.SeveralWindows) });
}
