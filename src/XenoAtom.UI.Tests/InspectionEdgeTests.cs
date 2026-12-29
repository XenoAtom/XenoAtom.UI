// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Cases at the edges of the inspection, each one found in a review.</summary>
[TestClass]
public sealed partial class InspectionEdgeTests
{
    [TestMethod]
    public void ASecretWithoutARole_IsNoPartOfAName()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = new Button(new Secret { Role = Role.None, Content = "hunter2" }) });
        Assert.DoesNotContain("hunter", app.Window.GetSemanticTree().ToString());
        Assert.IsNull(app.Window.GetSemanticTree().Nodes[1].Name);
    }

    [TestMethod]
    public void ALabelInASecret_TellsNothing()
    {
        var text = new TextBlock("hunter2");
        var field = new Described { Semantics = new Semantics { Role = Role.TextBox, LabeledBy = text } };
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(new Secret { Content = text }, field) });
        Assert.DoesNotContain("hunter", app.Window.GetSemanticTree().ToString());
        Assert.IsNull(app.Inspector.GetDetails(app.Inspector.GetNode(field))!.Node.Name);
    }

    [TestMethod]
    public void AnException_DoesNotTellASecret()
    {
        var text = new TextBlock("a") { Name = "hunter2" };
        using var app = new TestApplication(() => new Window("Test") { Content = new Secret { Content = text } });
        var target = app.Inspector.GetNode(text);
        Assert.DoesNotContain("hunter", Assert.ThrowsExactly<InvalidOperationException>(() => app.Inspector.SetProperty(target, "Text", "b")).Message);
        Assert.DoesNotContain("hunter", Assert.ThrowsExactly<ArgumentException>(() => app.Inspector.Perform(target, SemanticActions.Press, ActionOrigin.Test)).Message);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void APicture_CoversSecrets(bool showNumbers)
    {
        var text = new TextBlock("hunter2");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack("Password", new Secret { Content = text, Width = 100, Height = 30 }) });
        var request = new PictureRequest { ShowNumbers = showNumbers };
        var (before, open) = (app.Inspector.Render(request).Bitmap!, app.Inspector.Render(request with { ShowSecrets = true }).Bitmap!);
        text.Text = "secret2";
        app.Turn();
        Assert.IsTrue(BitmapComparison.Compare(before, app.Inspector.Render(request).Bitmap!).IsEqual);
        Assert.IsFalse(BitmapComparison.Compare(open, app.Inspector.Render(request with { ShowSecrets = true }).Bitmap!).IsEqual);
    }

    [TestMethod]
    public void AVisualThatAsksForItsNodeWhileItLeaves_IsForgotten()
    {
        var visual = new Leaving();
        using var app = new TestApplication(() => new Window("Test") { Content = visual });
        visual.Inspector = app.Inspector;
        app.Window.Content = null;
        Assert.IsNull(app.Inspector.GetVisual(visual.Last));
        app.Window.Content = visual;
        Assert.IsNull(app.Inspector.GetVisual(visual.Last), "It has come back, and this is another time.");
    }

    [TestMethod]
    public void AHandlerThatFails_StopsNobodyElse()
    {
        using var app = new TestApplication(static () => new Window("Test"));
        var (failures, turns) = (0, 0);
        app.Application.Failed += _ => failures++;
        app.Inspector.TurnEnded += static () => throw new NotSupportedException();
        app.Inspector.TurnEnded += () => turns++;
        var picture = app.Inspector.RenderAsync(default);
        app.Turn();
        Assert.IsTrue(picture.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult().IsReady);
        Assert.AreEqual(turns, failures);
        var before = turns;
        app.Turn();
        app.Turn();
        Assert.AreEqual(before, turns, "Nothing has run since.");
    }

    [TestMethod]
    public void ARequestAtTheEndOfATurn_WaitsForItsChange()
    {
        var probe = new Probe(50, 50);
        using var app = new TestApplication(() => new Window("Test") { Content = probe });
        Task<PictureResult>? second = null;
        app.Inspector.TurnEnded += () =>
        {
            if (second is null)
            {
                probe.Fill = ThemeColor.Signal;
                second = app.Inspector.RenderAsync(default);
            }
        };
        var first = app.Inspector.RenderAsync(default);
        app.Turn();
        var (one, two) = (first.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult(), second!.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult());
        Assert.AreEqual(one.Scene + 1, two.Scene);
        Assert.IsFalse(BitmapComparison.Compare(one.Bitmap!, two.Bitmap!).IsEqual);
    }

    [TestMethod]
    public void ACanceledPicture_CostsNothing()
    {
        var described = new Described { Semantics = new Semantics { Role = Role.Group } };
        using var app = new TestApplication(() => new Window("Test") { Content = described });
        using var cancellation = new CancellationTokenSource();
        var picture = app.Inspector.RenderAsync(new PictureRequest { ShowNumbers = true }, cancellation.Token);
        cancellation.Cancel();
        var count = described.Count;
        app.Turn();
        Assert.AreEqual(count, described.Count);
        Assert.Throws<OperationCanceledException>(() => picture.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult());
    }

    [TestMethod]
    public void AVisualThatSaysItIsDisabled_DoesNothing()
    {
        var described = new Described { Semantics = new Semantics { Role = Role.Button, Actions = SemanticActions.Press, States = SemanticStates.Disabled } };
        using var app = new TestApplication(() => new Window("Test") { Content = described });
        Assert.IsFalse(app.Inspector.Perform(app.Inspector.GetNode(described), SemanticActions.Press, ActionOrigin.Test));
    }

    [TestMethod]
    public void AnEnum_TakesOnlyWhatItHas()
    {
        var kind = PropertyText.Enum<ButtonKind>("ButtonKind");
        Assert.IsFalse(kind.TryParse("Primary, Quiet", out _));
        Assert.IsTrue(kind.TryParse("primary", out var primary));
        Assert.AreEqual(ButtonKind.Primary, primary);
        Assert.IsTrue(PropertyText.Enum<FileShare>("FileShare").TryParse("Read, Delete", out var share));
        Assert.AreEqual(FileShare.Read | FileShare.Delete, share);
        var twins = PropertyText.Enum<Twins>("Twins");
        foreach (var twin in Enum.GetValues<Twins>())
        {
            Assert.IsTrue(twins.TryParse(twins.Format(twin), out var same));
            Assert.AreEqual(twin, same);
        }
    }

    [TestMethod]
    public void AStatisticAfterTheEnd_IsRefused()
    {
        var app = new TestApplication(static () => new Window("Test"));
        var frames = app.Inspector.Frames;
        var listening = frames.Listen();
        var window = app.Window;
        app.Dispose();
        listening.Dispose();
        Assert.ThrowsExactly<InvalidOperationException>(() => frames.GetStatistics(window, TimeSpan.FromSeconds(1)));
        Assert.IsNull(window.Frames);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatHasGone_KeepsNoScene(bool appEnds)
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = "text" });
        var other = new Window("Other") { Content = "text" };
        app.Application.Show(other);
        app.Turn();
        Assert.IsTrue(app.Inspector.Render(new PictureRequest { Target = app.Inspector.GetNode(other) }).IsReady);
        var scene = other.LastScene!;
        if (appEnds)
        {
            app.Dispose();
        }
        else
        {
            other.Close();
        }

        Assert.IsNull(other.LastScene);
        Assert.AreEqual(0, scene.Nodes.Length, "It has given its pictures back.");
    }

    [TestMethod]
    public void ALimit_LeavesTheNameAlone()
    {
        var words = Enumerable.Range(0, 100).Select(static index => $"{index}").ToArray();
        using var app = new TestApplication(() => new Window("Test") { Content = new Button(new HStack([.. words.Select(static word => new TextBlock(word))])) });
        var snapshot = app.Inspector.Capture(new SnapshotOptions { MaxNodes = 2 });
        Assert.AreEqual(string.Join(' ', words), snapshot.Nodes[1].Name);
        Assert.AreEqual(0, snapshot.OmittedVisuals);
    }

    [TestMethod]
    public void ACutText_CountsOnce()
    {
        using var app = new TestApplication(() => new Window("T") { Content = new VStack(new Button("foobar"), new Secret { Value = "hunter" }) });
        var snapshot = app.Inspector.Capture(new SnapshotOptions { MaxTextLength = 3 });
        Assert.AreEqual("foo…", snapshot.Nodes[1].Name);
        Assert.AreEqual("•••…", snapshot.Nodes[2].Value);
        Assert.AreEqual(2, snapshot.CutTexts);
    }

    [TestMethod]
    public void TheNodeThatHasLostSomething_IsCut()
    {
        var group = new VStack(new Button("inner")) { Name = "group" };
        using var app = new TestApplication(() => new Window("Test") { Content = new Button(group) });
        var nodes = app.Inspector.Capture(new SnapshotOptions { MaxNodes = 3 }).Nodes;
        CollectionAssert.AreEqual(new[] { false, false, true }, nodes.Select(static node => node.IsCut).ToArray());
    }

    [TestMethod]
    public void ARegion_IsCutAtTheWindow()
    {
        using var app = new TestApplication(static () => new Window("Test") { Width = 200, Height = 100 }, scale: 1.25);
        var result = app.Inspector.Render(new PictureRequest { Region = RectF64.FromSize(-10, 0, 20, 10) });
        Assert.IsTrue(result.IsCut);
        Assert.IsFalse(app.Inspector.Render(new PictureRequest { Region = RectF64.FromSize(0, 0, 20, 10) }).IsCut);
        result = app.Inspector.Render(new PictureRequest { Region = new RectF64(7.9999995, 0, 7.9999999, 10) });
        Assert.AreEqual(7.2, result.Origin.X, 1e-9);
    }

    [TestMethod]
    public void TheLimitOfPixels_HasThePatternInIt()
    {
        using var app = new TestApplication(static () => new Window("Test") { Width = 200, Height = 100 });
        var scale = PictureRequest.MaxPixels / 100.0;

        // One pixel wide, but drawn from the last multiple of 8 on.
        var region = new RectF64(7 / scale, 0, 8 / scale, 100);
        Assert.ThrowsExactly<ArgumentException>(() => app.Inspector.Render(new PictureRequest { Region = region, Scale = scale }));
    }

    [TestMethod]
    public void AHiddenPanel_IsNotArranged()
    {
        var stack = new VStack([.. Enumerable.Range(0, 25).Select(static _ => new TextBlock("a"))]);
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(stack) });
        using var listening = app.Inspector.Frames.Listen();
        stack.IsVisible = false;
        app.Turn();
        // The window and the panel around it.
        Assert.AreEqual(2, app.Inspector.Frames.GetStatistics(app.Window, TimeSpan.FromMinutes(1)).LastUpdate!.Value.Arranged);
    }

    [TestMethod]
    public void ASecretText_IsNoPartOfAName()
    {
        var secret = new Described { Semantics = new Semantics { Role = Role.Text, Name = "hunter2", IsSecret = true } };
        using var app = new TestApplication(() => new Window("Test") { Content = new Button(secret) });
        var snapshot = app.Window.GetSemanticTree();
        Assert.DoesNotContain("hunter", snapshot.ToString());
        Assert.AreEqual("•••••••", snapshot.Nodes[2].Value);
        Assert.IsNull(snapshot.Nodes[1].Name);
    }

    [TestMethod]
    public void WhatWasJustRemoved_IsStillInTheLastScene()
    {
        // So many visuals have a group of their own.
        var many = new VStack([.. Enumerable.Range(0, 30).Select(static _ => new TextBlock("Other"))]);
        var panel = new VStack("Test", many);
        using var app = new TestApplication(() => new Window("Test") { Content = panel });
        var before = app.Inspector.Render(default);
        panel.Remove(many);
        for (var i = 0; i < 2; i++)
        {
            var between = app.Inspector.Render(default);
            Assert.AreEqual(before.Scene, between.Scene);
            Assert.IsTrue(BitmapComparison.Compare(before.Bitmap!, between.Bitmap!).IsEqual);
        }

        app.Turn();
        var after = app.Inspector.Render(default);
        Assert.AreEqual(before.Scene + 1, after.Scene);
        Assert.IsFalse(BitmapComparison.Compare(before.Bitmap!, after.Bitmap!).IsEqual);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASecretThatIsJustGone_StaysCovered(bool isRemoved)
    {
        // Before it goes, the picture with the cover. After it, a picture of the same scene.
        var secret = new Secret { Content = new VStack([.. Enumerable.Range(0, 30).Select(static _ => new TextBlock("hunter2"))]) };
        var panel = new VStack("Password", secret);
        using var app = new TestApplication(() => new Window("Test") { Content = panel });
        var covered = app.Inspector.Render(default).Bitmap!;
        if (isRemoved)
        {
            panel.Remove(secret);
        }
        else
        {
            secret.IsVisible = false;
        }

        Assert.IsTrue(BitmapComparison.Compare(covered, app.Inspector.Render(default).Bitmap!).IsEqual);
        app.Turn();
        Assert.IsFalse(BitmapComparison.Compare(covered, app.Inspector.Render(default).Bitmap!).IsEqual);
    }

    [TestMethod]
    public void TheFirstPicture_CoversWhatWasJustHidden()
    {
        Assert.IsTrue(BitmapComparison.Compare(Render(hides: false), Render(hides: true)).IsEqual);

        static Bitmap Render(bool hides)
        {
            var secret = new Secret { Content = "hunter2" };
            using var app = new TestApplication(() => new Window("Test") { Content = new VStack("Password", secret) });
            secret.IsVisible = !hides;
            return app.Inspector.Render(default).Bitmap!;
        }
    }

    [TestMethod]
    public void APictureInAHandler_CostsNoSecondTurn()
    {
        Task<PictureResult>? picture = null;
        TestApplication? app = null;
        var button = new Button("Go").Click(() => picture = app!.Inspector.RenderAsync(default));
        using (app = new TestApplication(() => new Window("Test") { Content = button }))
        {
            var turns = 0;
            app.Inspector.TurnEnded += () => turns++;
            app.Application.Dispatcher.Post(button.Press);
            app.Turn();
            Assert.IsTrue(picture!.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult().IsReady);
            Assert.AreEqual(1, turns);
        }
    }

    [TestMethod]
    public void ATinyScale_HasNumbersToo()
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = "text" });
        Assert.IsTrue(app.Inspector.Render(new PictureRequest { Scale = 1e-308, ShowNumbers = true }).IsReady);
    }

    [TestMethod]
    public void APictureOfAClippedVisual_EndsAtTheClip()
    {
        var probe = new Probe(40, 60) { Name = "clipped" };
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 200,
            Height = 100,
            Content = new VStack(new VStack(probe) { Width = 40, Height = 32, ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Start }),
        });
        var target = app.Inspector.GetNode(probe);
        Assert.AreEqual(new Size32(40, 32), app.Inspector.Render(new PictureRequest { Target = target, Padding = 0 }).Bitmap!.Size);
        Assert.AreEqual(new Size32(45, 37), app.Inspector.Render(new PictureRequest { Target = target, Padding = 5 }).Bitmap!.Size);
    }

    [TestMethod]
    public void ANumber_IsNoNameOfAnEnum()
    {
        var alignment = PropertyText.Enum<HorizontalAlignment>("HorizontalAlignment");
        Assert.IsFalse(alignment.TryParse("1", out _));
        Assert.IsFalse(alignment.TryParse("+1", out _));
        Assert.IsFalse(alignment.TryParse(" 0", out _));
        Assert.IsTrue(PropertyText.Enum<WithoutZero>("WithoutZero").TryParse("0", out var none), "The default has no name here.");
        Assert.AreEqual(default, none);
    }

    [TestMethod]
    public void AHiddenGroup_IsNotRecorded()
    {
        var many = new VStack([.. Enumerable.Range(0, 30).Select(static _ => new TextBlock("Other"))]);
        var probe = new Probe(10, 10);
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(probe, many) });
        using var listening = app.Inspector.Frames.Listen();
        many.IsVisible = false;
        app.Turn();
        Assert.AreEqual(1, app.Inspector.Frames.GetStatistics(app.Window, TimeSpan.FromMinutes(1)).LastUpdate!.Value.RecordedGroups);
    }

    private enum WithoutZero
    {
        One = 1,
    }

    private enum Twins
    {
        Foo,
        FOO,
    }

    private sealed class Secret : Visual
    {
        public Role Role { get; init; } = Role.PasswordBox;

        public string? Value { get; init; }

        public Visual Content
        {
            init => AddChild(value);
        }

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Value, semantics.IsSecret) = (Role, Value, true);
    }

    private sealed class Described : Visual
    {
        public Semantics Semantics { get; init; }

        public int Count { get; private set; }

        protected internal override void Describe(ref Semantics semantics) => (semantics, Count) = (Semantics, Count + 1);

        protected internal override bool OnAction(in SemanticRequest request) => true;
    }

    private sealed class Leaving : Visual
    {
        public AppInspector? Inspector { get; set; }

        public NodeRef Last { get; private set; }

        protected override void OnDetached() => Last = Inspector?.GetNode(this) ?? default;
    }
}
