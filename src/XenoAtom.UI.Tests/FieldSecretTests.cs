// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A help text or an error of a field that quotes a password.</summary>
[TestClass]
public sealed class FieldSecretTests
{
    private const string First = "hunter2hunter";
    private const string Second = "correcthorse";

    [TestMethod]
    public void PasswordAmongOtherControls_IsNotQuoted()
    {
        var box = new PasswordBox { Name = "Password" };
        var field = new Field("Account", new HStack(new TextBox { Name = "User" }, new Plate(box))) { Help = $"Not {First}", Error = $"{First} is known" };
        using var app = TestApplication.Show(new Form(field));
        Assert.Contains(First, app.GetTree());
        app.Run(() => box.Set(First));
        app.Turn();
        Assert.DoesNotContain(First, app.GetTree());
        Assert.IsTrue(SnapshotBuilder.Describe(field.NotePart).IsSecret);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnErrorThatHasQuotedAPassword_StaysHidden_WhenThePasswordChanges(bool isAsked)
    {
        var box = new PasswordBox();
        var field = new Field("Password", box) { Help = $"Not {First}" };
        using var app = TestApplication.Show(new Form(field));
        app.Run(() => box.Set(First));
        app.Turn();
        field.Error = $"{First} is known";
        app.Turn();
        if (isAsked)
        {
            Assert.DoesNotContain(First, app.GetTree());
        }

        app.Run(() => box.Set(Second));
        app.Turn();
        Assert.DoesNotContain(First, app.GetTree());
        Assert.IsTrue(SnapshotBuilder.Describe(field.NotePart).IsSecret);

        // The help text comes back, and was one too.
        field.Error = null;
        app.Turn();
        Assert.DoesNotContain(First, app.GetTree());
        field.Error = "Too short";
        app.Turn();
        Assert.AreEqual("Too short", app.Find(Role.PasswordBox, "Password").Node.Error);
        Assert.IsFalse(SnapshotBuilder.Describe(field.NotePart).IsSecret);
    }

    [TestMethod]
    public void WhoHasReadTheNote_HearsOfThePassword()
    {
        var box = new PasswordBox();
        var field = new Field("Password", box) { Help = $"Not {First}" };
        using var app = TestApplication.Show(new Form(field));
        var isSecret = new Reactive.Computed<bool>(() => SnapshotBuilder.Describe(field.NotePart).IsSecret);
        app.Run(() => Assert.IsFalse(isSecret.Value));
        app.Run(() => box.Set(First));
        app.Run(() => Assert.IsTrue(isSecret.Value));
    }

    [TestMethod]
    public void AControlInAHiddenStructure_LeavesTheLabelInTheTree()
    {
        var isThere = new Reactive.State<bool>(true);
        var content = new If(() => isThere.Value, static () => new TextBox());
        using var app = TestApplication.Show(new Form(new Field("Host", content) { Help = "Where the data is" }));
        content.IsVisible = false;
        app.Turn();
        Assert.AreEqual("Where the data is", app.Find(Role.Group, "Host").Node.Help);
    }

    [TestMethod]
    public void ATextFromAFunction_IsTheNameOfItsControl()
    {
        var name = new Reactive.State<string>("Mute");
        using var app = TestApplication.Show(new Form(new Field("Sound", new CheckBox { Content = new TextBlock(() => $"{name.Value}") })));
        Assert.IsTrue(app.Exists(Role.CheckBox, "Mute"), app.GetTree());
        name.Value = "";
        app.Turn();
        Assert.IsTrue(app.Exists(Role.CheckBox, "Sound"), app.GetTree());
    }
}
