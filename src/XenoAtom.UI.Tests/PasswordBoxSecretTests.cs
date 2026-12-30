// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A real field for a password tells nothing, by whatever way the password gets there.</summary>
[TestClass]
public sealed class PasswordBoxSecretTests
{
    // Each letter alone would tell something, and no other text here has one of them.
    private const string Password = "\u0436\u0449\u044E\u044F";

    /// <summary>How a password gets into the field.</summary>
    public enum Way
    {
        Keys,
        InputMethod,
        Clipboard,
        Menu,
        Tool,
        App,
    }

    [TestMethod]
    [DataRow(Way.Keys)]
    [DataRow(Way.InputMethod)]
    [DataRow(Way.Clipboard)]
    [DataRow(Way.Menu)]
    [DataRow(Way.Tool)]
    [DataRow(Way.App)]
    public void ThePassword_IsNowhere(Way way)
    {
        var box = new PasswordBox().Name("Password").Placeholder("Ten letters").IsClearable(true).Validate(characters => $"Not {characters}!");
        var length = new TextBlock(() => $"{box.Length} characters");

        // The app shows it openly here. The log and the details know where it comes from.
        var open = new Computed<string>(() => box.Use(static characters => characters.ToString()));
        var label = new TextBlock(() => $"It is {open.Value}, and {box.Error}");
        using var app = TextFieldTests.Start(new VStack(box, length, label));
        using var listening = app.Inspector.Changes.Listen();
        app.PressKey(Key.Tab);
        switch (way)
        {
            case Way.Keys:
                app.Type(Password);
                break;
            case Way.InputMethod:
                app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = Password, Caret = 2, Parts = [new TextCompositionPart(0, 2, IsActive: true)] });
                Check();
                Assert.AreEqual(0, box.Length);
                app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = Password });
                break;
            case Way.Clipboard:
                app.System.Clipboard.Text = Password;
                app.PressKey(Key.V, KeyModifiers.Control);
                break;
            case Way.Menu:
                app.System.Clipboard.Text = Password;
                app.PressKey(Key.F10, KeyModifiers.Shift);
                Check();
                app.Find(Role.MenuItem, "Paste").Click();
                break;
            case Way.Tool:
                app.Find(Role.PasswordBox).Fill(Password);
                break;
            default:
                app.Run(() => box.Set(Password));
                break;
        }

        Assert.AreEqual(4, box.Length);
        Assert.IsTrue(box.Use(static characters => characters.SequenceEqual(Password)));
        Assert.AreEqual("\u2022\u2022\u2022\u2022", app.Find(Role.PasswordBox).Value);
        Assert.AreEqual("4 characters", app.Find(Role.Text, "4 characters").Name);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.Left);
        app.PressKey(Key.Delete);
        app.PressKey(Key.Backspace);
        Check();

        // The field goes, and what the label has shown is still a secret.
        app.Run(() => ((VStack)app.Window.Content!).Remove(box));
        Check();

        void Check()
        {
            var changes = app.Inspector.Changes;
            var details = string.Join("\n", new Visual[] { box, box.TextPart, label }.Where(static visual => visual.Window is not null)
                .Select(visual => app.Inspector.GetDetails(app.Inspector.GetNode(visual))!)
                .SelectMany(static details => details.Properties.Select(static property => $"{property} {property.Value} {property.Origin}")
                    .Concat(details.Reads.SelectMany(static run => run.Reads).Select(static read => read.ToString()))));
            var log = changes + "\n" + string.Join("\n", changes.GetEntries().Select(static entry => $"{entry.Subject} {entry.Name} {entry.OldValue} {entry.NewValue} {entry}"));
            var tree = box.Window is null ? "" : app.Inspector.GetNode(box) + app.Find(Role.PasswordBox).GetTree();
            Assert.IsNotEmpty(log);
            foreach (var letter in Password)
            {
                Assert.DoesNotContain(letter, details);
                Assert.DoesNotContain(letter, log);
                Assert.DoesNotContain(letter, tree);
                Assert.DoesNotContain(letter, $"{box} {box.TextPart} {box.Editor} {box.Editor.Text} {box.View.Bind.Shown.Peek()}");
            }
        }
    }

    [TestMethod]
    public void AFieldForText_KeepsWhatIsTyped_AfterHotReload_AndASecretNothing()
    {
        // Another control in the place of a password gets nothing of it either.
        var isPassword = true;
        using var app = new HotReloadTests.Reloaded(() => new Window("Test") { Content = new VStack(isPassword ? new PasswordBox { Id = "field" } : new TextBox { Id = "field" }, new PasswordBox()) });
        var (first, second) = GetFields();
        ((PasswordBox)first).Set(Password);
        ((PasswordBox)second).Set(Password);
        app.Turn();
        isPassword = false;
        Assert.IsTrue(app.Reload());
        app.Turn();
        (first, second) = GetFields();
        Assert.AreEqual("", ((TextBox)first).Text);
        Assert.AreEqual(0, ((PasswordBox)second).Length);

        (TextField First, TextField Second) GetFields()
        {
            var children = app.Window.Content!.Children;
            return ((TextField)children[0], (TextField)children[1]);
        }
    }
}
