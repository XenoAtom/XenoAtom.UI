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

    private sealed class Secret : Visual
    {
        public Secret(Visual content) => AddChild(content);

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);
    }
}
