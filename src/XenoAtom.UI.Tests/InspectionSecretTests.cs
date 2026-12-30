// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What stands at a secret is one too, such as a list of suggestions for a password.</summary>
[TestClass]
public sealed class InspectionSecretTests
{
    /// <summary>How a layer can belong to a secret.</summary>
    public enum Relation
    {
        OwnedBySecret,
        OwnedByItsContent,
        AnchoredAtSecret,
        AnchoredAtItsContent,
        AnchoredInAnotherLayer,
    }

    [TestMethod]
    [DataRow(Relation.OwnedBySecret)]
    [DataRow(Relation.OwnedByItsContent)]
    [DataRow(Relation.AnchoredAtSecret)]
    [DataRow(Relation.AnchoredAtItsContent)]
    [DataRow(Relation.AnchoredInAnotherLayer)]
    public void ALayerAtASecret_TellsNothing(Relation relation)
    {
        var text = new TextBlock("hunter2") { Name = "hunter2" };
        using var app = Create(relation, text);
        foreach (var tree in new[] { SnapshotTree.Semantic, SnapshotTree.Visual })
        {
            Assert.DoesNotContain("hunter", app.Inspector.Capture(new SnapshotOptions { Tree = tree }).ToString());
        }

        var target = app.Inspector.GetNode(text);
        var details = app.Inspector.GetDetails(target)!;
        Assert.DoesNotContain("hunter", details.ToString());
        Assert.IsEmpty(details.Properties);
        Assert.DoesNotContain("hunter", app.Inspector.Capture(new SnapshotOptions { Target = target }).ToString());
        Assert.DoesNotContain("hunter", Assert.ThrowsExactly<InvalidOperationException>(() => app.Inspector.SetProperty(target, "Text", "a")).Message);
    }

    [TestMethod]
    [DataRow(Relation.OwnedBySecret)]
    [DataRow(Relation.OwnedByItsContent)]
    [DataRow(Relation.AnchoredAtSecret)]
    [DataRow(Relation.AnchoredAtItsContent)]
    [DataRow(Relation.AnchoredInAnotherLayer)]
    public void ALayerAtASecret_IsCoveredInAPicture(Relation relation)
    {
        // A place outside of the text has to stay as it is: a layer is as large as the window, and only its content is covered.
        var text = new TextBlock("hunter2") { Width = 80, Height = 20 };
        using var app = Create(relation, text);
        var open = app.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!;
        var before = app.Inspector.Render(default).Bitmap!;
        text.Text = "secret2";
        app.Turn();
        var other = app.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!;
        Assert.IsFalse(BitmapComparison.Compare(open, other).IsEqual);
        Assert.IsTrue(BitmapComparison.Compare(before, app.Inspector.Render(default).Bitmap!).IsEqual);
        var corner = new PictureRequest { Region = RectF64.FromSize(190, 190, 10, 10) };
        Assert.IsTrue(BitmapComparison.Compare(app.Inspector.Render(corner with { ShowSecrets = true }).Bitmap!, app.Inspector.Render(corner).Bitmap!).IsEqual);
    }

    [TestMethod]
    public void ALayerBesideASecret_IsToldAsBefore()
    {
        var button = new Button("Save");
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(new Secret(new TextBlock("hunter2")), button) });
        new Layer { Content = "Writes the file", Anchor = button }.Open(app.Window);
        app.Turn();
        Assert.Contains("Writes the file", app.Inspector.Capture(default).ToString());
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    public void ATextOutsideOfItsPlace_IsNotSeen(double scale)
    {
        // The second line is below the place that the text has got.
        var text = new TextBlock("Password\nhunter2") { Width = 80.3, Height = 15.7 };
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = new VStack("Password", new Secret(text)) }, scale);
        var before = app.Inspector.Render(default).Bitmap!;
        text.Text = "Password\nsecret2";
        text.Color = ThemeColor.Signal;
        app.Turn();
        Assert.IsTrue(BitmapComparison.Compare(before, app.Inspector.Render(default).Bitmap!).IsEqual);
    }

    [TestMethod]
    public void ALayerAtAStructure_StandsAtItsContent()
    {
        var structure = new If(true, () => new Secret("dots"));
        var text = new TextBlock("hunter2");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = new VStack("Password", structure) });
        new Layer { Content = text, Anchor = structure }.Open(app.Window);
        app.Turn();
        Assert.DoesNotContain("hunter", app.Inspector.Capture(default).ToString());
        Assert.IsEmpty(app.Inspector.GetDetails(app.Inspector.GetNode(text))!.Properties);
    }

    [TestMethod]
    public void AVisualThatFails_DoesNotUncoverASecret()
    {
        var failing = new Failing();
        var text = new TextBlock("hunter2");
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = new VStack(failing, new Secret(text)) });
        Assert.IsTrue(app.Inspector.Render(default).IsReady);
        failing.Fails = true;
        text.Text = "hunter3";
        app.Turn();
        Assert.IsTrue(app.IsRunning, "The app does not end because of a tool.");
        Assert.ThrowsExactly<NotSupportedException>(() => app.Inspector.Render(default));
        failing.Fails = false;
        var covered = app.Inspector.Render(default).Bitmap!;
        Assert.IsFalse(BitmapComparison.Compare(covered, app.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!).IsEqual);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheFirstPicture_DoesNotShowWhatWasJustRemoved(bool isRemoved)
    {
        Assert.IsTrue(BitmapComparison.Compare(Render("hunter2"), Render("secret2")).IsEqual);

        Bitmap Render(string password)
        {
            var secret = new Secret(new TextBlock(password));
            var panel = new VStack("Password", secret);
            using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = panel });
            if (isRemoved)
            {
                panel.Remove(secret);
            }
            else
            {
                secret.IsVisible = false;
            }

            return app.Inspector.Render(default).Bitmap!;
        }
    }

    [TestMethod]
    public void LayersAtEachOther_AreNoCircle()
    {
        var (one, two) = (new Button("one"), new Button("two"));
        using var app = new TestApplication(() => new Window("Test"));
        var first = new Layer { Content = one, Anchor = two };
        var second = new Layer { Content = two, Anchor = one };
        app.Application.Dispatcher.Post(() =>
        {
            first.Open(app.Window);
            second.Open(app.Window);
        });
        app.Turn();
        Assert.IsNull(SnapshotBuilder.FindSecret(one));

        // Each layer is asked once, however often it is reached.
        var counting = new Counting();
        app.Window.Content = counting;
        Visual owner = counting;
        for (var i = 0; i < 12; i++)
        {
            var content = new Probe(5, 5);
            new Layer { Content = content, Anchor = owner }.Open(owner);
            owner = content;
        }

        counting.Count = 0;
        SnapshotBuilder.FindSecret(owner);
        Assert.IsLessThan(20, counting.Count);
    }

    private static TestApplication Create(Relation relation, Visual content)
    {
        var inside = new TextBlock("dots");
        var secret = new Secret(inside);
        var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = new VStack("Password", secret) });
        switch (relation)
        {
            case Relation.OwnedBySecret:
                new Layer { Content = content }.Open(secret);
                break;
            case Relation.OwnedByItsContent:
                new Layer { Content = content, Anchor = app.Window.Content }.Open(inside);
                break;
            case Relation.AnchoredAtSecret:
                new Layer { Content = content, Anchor = secret }.Open(app.Window);
                break;
            case Relation.AnchoredAtItsContent:
                new Layer { Content = content, Anchor = inside }.Open(app.Window);
                break;
            case Relation.AnchoredInAnotherLayer:
                var item = new Probe(20, 20);
                new Layer { Content = item, Anchor = secret }.Open(app.Window);
                new Layer { Content = content, Anchor = item }.Open(app.Window);
                break;
        }

        app.Turn();
        return app;
    }

    private sealed class Failing : Visual
    {
        public bool Fails { get; set; }

        protected internal override void Describe(ref Semantics semantics)
        {
            if (Fails)
            {
                throw new NotSupportedException();
            }
        }
    }

    private sealed class Counting : Visual
    {
        public int Count { get; set; }

        protected internal override void Describe(ref Semantics semantics) => Count++;
    }

    private sealed class Secret : Visual
    {
        public Secret(Visual content) => AddChild(content);

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);
    }
}
