// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What lies over a control, and a property whose type can stand for a class or for a value type.</summary>
[TestClass]
public sealed partial class InspectionOverTests
{
    [TestMethod]
    public void APopupOverAControl_IsTold()
    {
        var (first, second) = (new Probe(50, 20), new Probe(50, 20));
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 200, Content = new VStack(first, second) });
        Assert.AreEqual((default, default), Get(first));
        var popup = new Layer { Content = new Probe(30, 20), Anchor = first };
        app.Run(() => popup.Open(first));
        app.Turn();
        var place = SnapshotBuilder.GetBounds(popup.Content);
        Assert.IsTrue(RectF64.Intersect(place, SnapshotBuilder.GetBounds(second)).Height > 0, $"It is below the first one: {place}");
        var node = app.Inspector.GetNode(popup);
        Assert.AreEqual((default, default), Get(first), "It stands beside it.");
        Assert.AreEqual((node, node), Get(second));
        Assert.AreEqual((default, default), Get(popup.Content), "Nothing lies over the popup.");
        app.Run(() => popup.Close());
        app.Turn();
        Assert.AreEqual((default, default), Get(second));

        // Nothing behind a dialog can be used, wherever it is.
        var dialog = new Layer { Content = new Probe(5, 5), IsModal = true };
        app.Run(() => dialog.Open(app.Window));
        app.Turn();
        node = app.Inspector.GetNode(dialog);
        Assert.AreEqual((node, node), Get(first));

        (NodeRef, NodeRef) Get(Visual visual)
        {
            var target = app.Inspector.GetNode(visual);
            return (app.Inspector.GetDetails(target)!.CoveredBy, app.Inspector.Render(new PictureRequest { Target = target }).CoveredBy);
        }
    }

    [TestMethod]
    public void ATypeParameterWithAQuestionMark_CanBeNullForAClass()
    {
        var (text, number) = (new Box<string> { Value = "a" }, new Box<int> { Value = 3 });
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(text, number) });
        Assert.AreEqual("String?", Get(text).Type);
        Assert.IsTrue(app.Inspector.SetProperty(app.Inspector.GetNode(text), "Value", null));
        Assert.IsNull(text.Value);
        Assert.IsTrue(app.Inspector.SetProperty(app.Inspector.GetNode(text), "Value", "b"));
        Assert.AreEqual("b", text.Value);
        Assert.AreEqual("Int32", Get(number).Type);
        Assert.ThrowsExactly<FormatException>(() => app.Inspector.SetProperty(app.Inspector.GetNode(number), "Value", null));
        Assert.AreEqual(3, number.Value);
        Assert.IsTrue(app.Inspector.SetProperty(app.Inspector.GetNode(number), "Value", "4"));
        Assert.AreEqual(4, number.Value);

        PropertyDetails Get(Visual visual) => app.Inspector.GetDetails(app.Inspector.GetNode(visual))!.Properties.Single(static property => property.Name == "Value");
    }

    private sealed partial class Box<T> : Visual
        where T : IParsable<T>
    {
        [Bindable]
        public partial T? Value { get; set; }
    }
}
