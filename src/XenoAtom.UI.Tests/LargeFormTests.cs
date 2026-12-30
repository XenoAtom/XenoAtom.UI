// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A form with 200 fields of all kinds. What a person does with the keyboard alone and what a tool does with actions gives the same errors and the same values.</summary>
[TestClass]
public sealed class LargeFormTests
{
    private const int Count = 200;

    [TestMethod]
    public void KeyboardAndActions_GiveTheSameErrorsAndValues()
    {
        var byKeyboard = FillIn(WithKeyboard);
        var byActions = FillIn(WithActions);
        Assert.HasCount(2 * Count / LargeForm.Kinds, byKeyboard.Errors, "Each group has a wrong port and a short password.");
        Assert.AreEqual("Port 1: Use a number from 1 to 65535.", byKeyboard.Errors[0]);
        Assert.AreEqual("Password 1: Use four letters or more.", byKeyboard.Errors[1]);
        CollectionAssert.AreEqual(byKeyboard.Errors.ToArray(), byActions.Errors.ToArray());

        Assert.HasCount(Count, byKeyboard.Saved);
        CollectionAssert.AreEqual(
            new[]
            {
                "Name 2 = cedar 2", "Port 2 = 5432", "Threads 2 = 16", "Password 2 = 5 letters", "Backup 2 = True", "Network 2 = False", "Level 2 = 0.70", "Density 2 = Touch", "Mode 2 = 1",
                "Rate 2 = 88.2 kHz",
            },
            byKeyboard.Saved.Skip(LargeForm.Kinds).Take(LargeForm.Kinds).ToArray());
        CollectionAssert.AreEqual(byKeyboard.Saved.ToArray(), byActions.Saved.ToArray());
    }

    [TestMethod]
    public void AToolOpensAList_ThatIsScrolledAway()
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 600, Height = 500, Content = new LargeForm(Count).Content });
        var rate = app.Find(Role.ComboBox, "Rate 9");
        Assert.IsGreaterThan(500, rate.Bounds.Top);
        rate.Expand();
        Assert.IsTrue(app.Exists(Role.ListItem, "88.2 kHz"));
        Assert.IsTrue(rate.Bounds.Bottom <= 500);
        app.Find(Role.ListItem, "88.2 kHz").Select();
        Assert.AreEqual("88.2 kHz", rate.Value);
    }

    /// <summary>Fills in the whole form with two mistakes in each group, saves it, corrects them, and saves it again.</summary>
    private static (IReadOnlyList<string> Errors, IReadOnlyList<string> Saved) FillIn(Action<TestApplication, bool> fillIn)
    {
        LargeForm form = null!;
        using var app = new TestApplication(() =>
        {
            form = new LargeForm(Count);
            return new Window("Test") { Width = 600, Height = 500, Content = form.Content };
        });
        fillIn(app, false);
        var errors = form.Errors;
        Assert.IsEmpty(form.Saved);
        Assert.IsTrue(app.Exists(Role.Text, $"{errors.Count} to correct"));
        fillIn(app, true);
        Assert.IsEmpty(form.Errors);
        Assert.IsTrue(app.Exists(Role.Text, "Saved"));
        return (errors, form.Saved);
    }

    private static void WithKeyboard(TestApplication app, bool corrects)
    {
        for (var i = 0; i < Count; i++)
        {
            app.PressKey(Key.Tab);
            var group = (i / LargeForm.Kinds) + 1;
            var kind = i % LargeForm.Kinds;
            if (corrects)
            {
                app.Type(kind switch { 1 => "5432", 3 => "abcde", _ => "" });
                continue;
            }

            switch (kind)
            {
                case 0:
                    app.Type($"cedar {group}");
                    break;
                case 1:
                    app.Type("70000");
                    break;
                case 2:
                    app.Type("16");
                    break;
                case 3:
                    app.Type("abc");
                    break;
                case 4 or 5:
                    app.PressKey(Key.Space);
                    break;
                case 6:
                    app.PressKey(Key.Right);
                    app.PressKey(Key.Right);
                    break;
                case 7:
                    app.PressKey(Key.Right);
                    break;
                case 8:
                    app.PressKey(Key.Down);
                    break;
                default:
                    app.PressKey(Key.Enter);
                    app.PressKey(Key.Down);
                    app.PressKey(Key.Enter);
                    break;
            }
        }

        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Find(Role.Button, "Save").IsFocused, "Each field is one stop.");
        app.PressKey(Key.Enter);
    }

    private static void WithActions(TestApplication app, bool corrects)
    {
        for (var group = 1; group <= Count / LargeForm.Kinds; group++)
        {
            app.Find(Role.TextBox, $"Port {group}").Fill(corrects ? "5432" : "70000");
            app.Find(Role.PasswordBox, $"Password {group}").Fill(corrects ? "abcde" : "abc");
            if (corrects)
            {
                continue;
            }

            app.Find(Role.TextBox, $"Name {group}").Fill($"cedar {group}");
            app.Find(Role.NumberBox, $"Threads {group}").Fill("16");
            app.Find(Role.Group, $"Backup {group}").Find(Role.CheckBox).Toggle();
            app.Find(Role.Switch, $"Network {group}").Toggle();
            app.Find(Role.Slider, $"Level {group}").Increase();
            app.Find(Role.Slider, $"Level {group}").Increase();
            app.Find(Role.RadioGroup, $"Density {group}").Find(Role.RadioButton, "Touch").Select();
            app.Find(Role.RadioGroup, $"Mode {group}").Find(Role.RadioButton, "Loud").Select();
            app.Find(Role.ComboBox, $"Rate {group}").Expand();
            app.Find(Role.ListItem, "88.2 kHz").Select();
        }

        app.Find(Role.Button, "Save").Press();
    }
}
