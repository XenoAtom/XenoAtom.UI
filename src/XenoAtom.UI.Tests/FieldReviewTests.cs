// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Fields that are hidden, and what a field says when it and its control say something else.</summary>
[TestClass]
public sealed class FieldReviewTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void HiddenField_HasNoLabelThatNeedsRoom(bool isInGroup)
    {
        var box = new TextBox();
        var wide = new Field("A label that is much wider", new TextBox());
        Visual hidden = isInGroup ? new Group("More", wide) : wide;
        var form = new Form(new Field("Name", box), hidden);
        using var app = TestApplication.Show(form);
        var with = box.GetPositionInWindow().X;
        hidden.IsVisible = false;
        app.Turn();
        var without = box.GetPositionInWindow().X;
        Assert.IsLessThan(with - 50, without);
        hidden.IsVisible = true;
        app.Turn();
        Assert.AreEqual(with, box.GetPositionInWindow().X);

        // One that comes hidden needs none either, until it is seen.
        var other = new Field("A label that is wider than all of the others", new TextBox()) { IsVisible = false };
        form.Add(other);
        app.Turn();
        Assert.AreEqual(with, box.GetPositionInWindow().X);
        other.IsVisible = true;
        app.Turn();
        Assert.IsGreaterThan(with, box.GetPositionInWindow().X);
        other.IsVisible = false;
        app.Turn();
        Assert.AreEqual(with, box.GetPositionInWindow().X);
        form.Remove(hidden);
        app.Turn();
        Assert.AreEqual(without, box.GetPositionInWindow().X);
    }

    [TestMethod]
    public void WhatTheFieldShows_IsWhatToolsHear()
    {
        var box = new TextBox { Text = "x", Placeholder = "db.example.com" }.Validate(static text => text == "x" ? "Too short" : null);
        var field = new Field("Host", box) { Help = "Where the data is" };
        var lamp = new Field("Status", new Lamp { State = LampState.Ok });
        using var app = TestApplication.Show(new Form(field, lamp));
        var node = app.Find(Role.TextBox, "Host").Node;
        Assert.AreEqual(("Where the data is", "Too short"), (node.Help, node.Error));
        field.Error = "The server does not answer";
        app.Turn();
        node = app.Find(Role.TextBox, "Host").Node;
        Assert.AreEqual((field.ShownError, "The server does not answer"), (node.Error, node.Error));
        Assert.IsTrue(app.Exists(Role.Status, "Status"));

        // The label can still be seen.
        box.IsVisible = false;
        app.Turn();
        Assert.AreEqual("Where the data is", app.Find(Role.Group, "Host").Node.Help);
    }

    [TestMethod]
    public void AControlThatIsOff_HasALabelThatIsOff_AlsoInAStructure()
    {
        var (isOff, isThere) = (new State<bool>(false), new State<bool>(true));
        using var app = TestApplication.Show(new Field("Host", new If(() => isThere.Value, () => new TextBox().IsEnabled(() => !isOff.Value))));
        var before = app.Capture();
        var label = app.Find<Field>().Visual.LabelPart;
        var place = RectF64.FromSize(label.GetPositionInWindow().X, label.GetPositionInWindow().Y, label.Size.Width, label.Size.Height);
        before = app.Capture(place);
        isOff.Value = true;
        app.Turn();
        app.FinishMotion();
        Assert.IsFalse(BitmapComparison.Compare(before, app.Capture(place)).IsEqual);
    }

    [TestMethod]
    [DoNotParallelize]
    public void ABarWithoutAValue_AllocatesNothing_WhenItsWidthChanges()
    {
        // The pictures of the bar are between those of the others.
        var splitter = new Splitter(new Plate(new ProgressBar { Name = "Move" }), new Plate()) { Height = 80 };
        using var app = TestApplication.Show(new VStack(new ProgressBar { Name = "Copy" }, splitter, new Form(new Field("Host", new TextBox()), new Field("Port", new TextBox()))));
        for (var i = 0; i < 60; i++)
        {
            Change(i);
        }

        for (var i = 0; i < 3; i++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            Change(i);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, $"The change {i}");
        }

        void Change(int i)
        {
            splitter.Share = i % 2 == 0 ? .5 : .6;
            app.Turn();
        }
    }
}
