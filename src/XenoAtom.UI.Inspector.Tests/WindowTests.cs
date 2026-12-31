// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Inspector.Views;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>The tree, the details of a node, and an app that hangs or ends.</summary>
[TestClass]
public class WindowTests
{
    [TestMethod]
    public void ATextThatNobodyHasWrittenYetIsNotCalledNotSet()
    {
        using var app = new WatchedApp("Shop", static () =>
        {
            var pieces = new State<int>(12);
            return new Window("Shop") { Content = new VStack(new TextBlock("Seen"), new TextBlock(() => $"{pieces.Value} pieces").Id("label").IsVisible(false)) };
        });
        using var bench = new InspectorBench(app);
        bench.Select("TextBlock #label");
        Assert.IsTrue(bench.App.Exists(Role.Text, "Follows a function"));
    }

    /// <summary>Only for a number this word says that there is none. And a function that gives nothing has been asked.</summary>
    [TestMethod]
    public void ATextIsShownAsItIs()
    {
        using var app = new WatchedApp("Shop", static () =>
        {
            var name = new State<string?>(null);
            return new Window("Shop") { Content = new VStack(new TextBlock("NaN").Id("text"), new Button("Named").Id("named").Name(() => name.Value)) };
        });
        using var bench = new InspectorBench(app);
        bench.Select("TextBlock #text");
        Assert.AreEqual("NaN", bench.App.Find(Role.TextBox, "Text").Value);
        bench.Select("Button #named");
        Assert.IsFalse(bench.App.Exists(Role.Text, "Follows a function"));
    }

    [TestMethod]
    public void TheOnlyAppIsOpenedAndItsTreeFollows()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        Assert.IsTrue(bench.HasRow("Button #save"));
        Assert.IsFalse(bench.HasRow("TextBlock Save"));

        app.Do(static app => app.Run(() => ((VStack)app.Window.Content!).Add(new Button("New").Id("new"))));
        bench.WaitUntil(() => bench.HasRow("Button #new"));

        bench.Row("Button #save").Expand();
        bench.WaitUntil(() => bench.HasRow("TextBlock Save"));
    }

    [TestMethod]
    public void APropertyIsChangedAndSetBack()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.Select("TextBlock #total");
        var box = bench.App.Find(Role.TextBox, "Text");
        Assert.AreEqual("12 pieces", box.Value);
        box.Fill("13 pieces");
        bench.App.PressKey(Key.Enter);
        bench.WaitUntil(() => app.Do(static app => app.Find("total").Name) == "13 pieces");
        bench.WaitUntil(() => bench.Session.Details!.Properties.Single(static property => property.Name == "Text").Value == "13 pieces");
    }

    [TestMethod]
    public void AValueThatTheAppRefusesSaysWhy()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.Select("Button #save");
        var box = bench.App.Find(Role.TextBox, "MinWidth");
        box.Fill("wide");
        bench.App.PressKey(Key.Enter);
        bench.WaitUntil(() => box.Error is not null);
        Assert.Contains("wide", box.Error!);
    }

    [TestMethod]
    public void AReadOnlyAppIsOnlyLookedAt()
    {
        using var app = new WatchedApp("Shop", Shop.Create, isReadOnly: true);
        using var bench = new InspectorBench(app);
        bench.Select("TextBlock #total");
        Assert.IsTrue(bench.App.Exists(Role.Text, "The app is read-only, so its values can only be looked at."));
        Assert.IsFalse(bench.App.Exists(Role.TextBox, "Text"));
    }

    [TestMethod]
    public void ASecretIsNeverShown()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        app.Do(static app => app.Find("code").Fill("swordfish"));
        bench.Select("PasswordBox #code");
        foreach (var tab in Enum.GetValues<DetailTab>())
        {
            bench.App.PressKey(Key.D1 + (int)tab, KeyModifiers.Control);
            bench.WaitForDetails();
            Assert.DoesNotContain("swordfish", bench.App.GetTree());
        }
    }

    [TestMethod]
    public void AnAppThatHangsSaysSoAndComesBack()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.Select("Button #save");
        using (app.Hang())
        {
            // Something has to ask the app. Nothing asks one at rest.
            bench.Row("TextBlock #total").Click();
            bench.WaitUntil(() => bench.Session.Link == LinkState.Hanging);
            Assert.Contains("does not answer", bench.Session.Problem!);
            Assert.IsTrue(bench.HasRow("Button #save"));
        }

        bench.WaitUntil(() => bench.Session.Link == LinkState.Connected);
        bench.WaitForDetails();
        Assert.IsNull(bench.Session.Problem);
    }

    [TestMethod]
    public void AnAppThatEndsLeavesItsStateAndIsFoundAgain()
    {
        using var second = new WatchedApp("Shop", Shop.Create);
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.Select("Button #save");
        app.Dispose();
        bench.WaitUntil(() => bench.Session.Link == LinkState.Ended);
        Assert.IsTrue(bench.HasRow("Button #save"));
        Assert.IsTrue(bench.App.Exists(Role.Button, "Connect again"));
        bench.SetApps();
        bench.App.Find(Role.Button, "Connect again").Click();
        bench.WaitUntil(() => bench.Session.Problem!.Contains("does not run"));

        // It starts again, and the same node is selected in it.
        bench.SetApps(second);
        bench.WaitUntil(() => bench.Session.Link == LinkState.Connected);
        bench.WaitUntil(() => bench.Session.Details?.Node.Id == "save");
        Assert.IsNull(bench.Session.Problem);
    }

    /// <summary>All that the window can show is open, and still the app draws nothing and is asked nothing.</summary>
    [TestMethod]
    [DataRow(nameof(DetailTab.Properties))]
    [DataRow(nameof(DetailTab.Why))]
    [DataRow(nameof(DetailTab.Picture))]
    public void AnAppAtRestStaysAtRest(string name)
    {
        var tab = Enum.Parse<DetailTab>(name);
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.Select("Button #save");
        bench.App.PressKey(Key.D1 + (int)tab, KeyModifiers.Control);
        bench.WaitUntil(() => tab != DetailTab.Picture || bench.Session.Picture is not null);
        bench.RunFor(TimeSpan.FromSeconds(.5));

        var turns = 0;
        app.Do(app => app.Inspector.TurnEnded += () => turns++);
        var frames = app.Do(static app => app.FrameCount);
        bench.RunFor(TimeSpan.FromSeconds(1));
        Assert.AreEqual(frames, app.Do(static app => app.FrameCount));

        // The turns are those of the test itself, which asks twice.
        Assert.IsLessThanOrEqualTo(3, turns);
    }

    [TestMethod]
    public void OneOfSeveralAppsIsChosen()
    {
        using var shop = new WatchedApp("Shop", Shop.Create);
        using var other = new WatchedApp("Other", static () => new Window("Other") { Content = new Button("Only here") });
        using var bench = new InspectorBench(shop, other);
        Assert.IsNull(bench.Session.App);
        bench.App.FindAll(Role.ListItem).First(static row => row.Name!.StartsWith("Other", StringComparison.Ordinal)).DoubleClick();
        bench.WaitUntil(() => bench.HasRow("TextBlock Only here"));
    }

    [TestMethod]
    public void TheNodeOnWhichThePointerRestsIsPicked()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.App.PressKey(Key.P, KeyModifiers.Control);
        Assert.IsTrue(bench.Session.IsPicking);
        app.Do(static app => app.Find("save").Hover());
        bench.WaitUntil(() => bench.Session.Details?.Node.Id == "save");
        Assert.IsTrue(bench.Row("Button #save").IsSelected);
    }

    [TestMethod]
    public void AClickIntoThePictureChoosesANode()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.App.PressKey(Key.D4, KeyModifiers.Control);
        bench.WaitUntil(() => bench.Session.Picture is not null);
        var (picture, place) = (bench.App.Find(Role.Image, "Picture of the window").Bounds, app.Do(static app => app.Find("total").Bounds));
        var size = app.Do(static app => app.Window.Size);
        var scale = Math.Min(1, Math.Min(picture.Width / size.Width, picture.Height / size.Height));
        var at = new PointF64(picture.Left + ((picture.Width - (size.Width * scale)) / 2) + ((place.Left + 4) * scale), picture.Top + ((place.Top + 4) * scale));
        bench.App.MovePointer(at);
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = at, Button = PointerButton.Left });
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = at, Button = PointerButton.Left });
        bench.WaitUntil(() => bench.Session.Details?.Node.Id == "total");
    }

    [TestMethod]
    public void ANodeIsFoundByItsText()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.App.PressKey(Key.F, KeyModifiers.Control);
        bench.App.Type("pieces");
        bench.App.PressKey(Key.Enter);
        bench.WaitUntil(() => bench.Session.Details?.Node.Id == "total");
    }

    [TestMethod]
    public void ThePictureOfAnApp_IsNotInARecording()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        bench.App.Run(() => bench.Session.Tab = DetailTab.Picture);
        bench.WaitUntil(() => bench.Session.Picture is not null);
        bench.App.Run(() => _ = bench.Session.OpenAsync(Frames.CreateRecording()));
        bench.WaitUntil(() => bench.Session is { IsRecorded: true, Tree.Roots.Count: > 0 });
        bench.App.Run(() => Assert.IsNull(bench.Session.Picture));
    }

    [TestMethod]
    public void InAWideWindow_ThePictureIsAlwaysThere_AndChoosesANode()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(new SizeF64(1500, 900), Theme.Nocturne, app);
        bench.WaitUntil(() => bench.Session.Picture is not null);
        Assert.AreEqual(DetailTab.Properties, bench.Session.Tab);
        var before = bench.Session.Picture;
        app.Do(static test => test.Find("save").Click());
        bench.WaitUntil(() => bench.Session.Picture != before);

        var place = app.Do(static test => test.Find("save").Bounds);
        var picture = bench.App.Find(Role.Image, "Picture of the window").Bounds;
        var position = new PointF64(picture.Left + ((picture.Width - 420) / 2) + place.Left + 5, picture.Top + place.Top + 5);
        bench.App.MovePointer(position);
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left });
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
        bench.WaitUntil(() => bench.Session.Details?.Node.Id == "save");

        // Without room it is a tab again, and nobody asks for it while another one is open.
        bench.App.Resize(new SizeF64(1000, 700));
        Assert.IsFalse(bench.Session.ShowsPicture);
    }

    [TestMethod]
    public void APlaceInTheCode_IsCopied()
    {
        var run = NodeText.Split("Text ← function in SystemWindow.cs:183 = 3").Single(static run => run.Link is not null);
        Assert.AreEqual("SystemWindow.cs:183", run.Text);
        using var test = TestApplication.Show(NodeText.Create(null!, static () => "function in SystemWindow.cs:183"));
        test.Find(Role.Link).Click();
        Assert.AreEqual("SystemWindow.cs:183", test.System.Clipboard.Text);
    }
}
