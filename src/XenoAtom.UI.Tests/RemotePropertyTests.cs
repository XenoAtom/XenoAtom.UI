// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The dot of a <see cref="RemoteProperty"/>, whose other side has a way back of its own.</summary>
[TestClass]
public class RemotePropertyTests
{
    [TestMethod]
    public void WhenTheDefaultIsRefused_TheFieldSaysWhy()
    {
        using var app = TestApplication.Show(new PropertyGrid(new RemoteProperty("Width", static () => "7", static _ => Task.FromResult<string?>("The app only lets you look.")) { Default = "100" }));
        app.Find(Role.Button, "Reset Width").Click();
        app.Turn();
        Assert.Contains("The app only lets you look.", app.GetTree());
        Assert.AreEqual("7", app.Find(Role.TextBox, "Width").Node.Value);
    }

    [TestMethod]
    public void TheWayBackIsAnotherOne()
    {
        var value = new State<string?>("7");
        var isOverridden = new State<bool>(false);
        var written = new List<string?>();
        using var app = TestApplication.Show(new PropertyGrid(new RemoteProperty("Width", () => value.Value, text =>
        {
            written.Add(text);
            (value.Value, isOverridden.Value) = (text, true);
            return Task.FromResult<string?>(null);
        })
        {
            ChangedWhen = () => isOverridden.Value,
            GoBack = () =>
            {
                (value.Value, isOverridden.Value) = ("7", false);
                return Task.FromResult<string?>(null);
            },
        }));
        Assert.DoesNotContain("Reset Width", app.GetTree());
        app.Find(Role.TextBox, "Width").Focus();
        app.PressKey(Key.End);
        app.Type("5");
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.AreEqual("75", value.Value);
        app.Find(Role.Button, "Reset Width").Click();
        app.Turn();
        Assert.AreEqual("7", app.Find(Role.TextBox, "Width").Node.Value);
        Assert.DoesNotContain("Reset Width", app.GetTree());
        CollectionAssert.AreEqual(new[] { "75" }, written);
    }

    [TestMethod]
    public void AChoiceIsShownAtOnceAndGoesBackWhenItIsRefused()
    {
        var value = new State<string?>("Start");
        var answer = new TaskCompletionSource<string?>();
        using var app = TestApplication.Show(new PropertyGrid(new RemoteProperty("Align", () => value.Value, text => answer.Task) { Choices = ["Start", "End"] }));
        var select = app.Find(Role.ComboBox, "Align");
        Choose(app);
        Assert.AreEqual("End", select.Value);

        app.Run(() => answer.SetResult("The app only lets you look."));
        app.Turn();
        Assert.AreEqual("Start", select.Value);
        Assert.Contains("The app only lets you look.", app.GetTree());

        answer = new TaskCompletionSource<string?>();
        Choose(app);
        app.Run(() =>
        {
            value.Value = "End";
            answer.SetResult(null);
        });
        app.Turn();
        Assert.AreEqual("End", select.Value);
        Assert.DoesNotContain("The app only lets you look.", app.GetTree());
    }

    [TestMethod]
    public void AResetBeforeTheAnswer_ShowsTheValueOfTheOtherSide()
    {
        var value = new State<string?>("Start");
        var answer = new TaskCompletionSource<string?>();
        var row = new RemoteProperty("Align", () => value.Value, text => answer.Task) { Choices = ["Start", "End"], GoBack = () => Task.FromResult<string?>(null) };
        using var app = TestApplication.Show(new PropertyGrid(row));
        Choose(app);
        app.Run(row.Reset);
        app.Run(() => answer.SetResult(null));
        app.Turn();
        Assert.AreEqual("Start", app.Find(Role.ComboBox, "Align").Value);
    }

    private static void Choose(TestApplication app)
    {
        app.Find<Select>().Click();
        app.PressKey(Key.End);
        app.PressKey(Key.Enter);
    }
}
