// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Texts that come when the field that they were for has changed: results of an input method, and what a paste has asked for.</summary>
[TestClass]
public sealed class LateTextTests
{
    [TestMethod]
    public void ResultForAHiddenSecret_IsNotForTheNextField()
    {
        var a = new PasswordBox();
        var b = new TextBox();
        using var app = TextFieldTests.Start(new VStack(a, b));
        app.PressKey(Key.Tab);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "に", Caret = 1 });
        var session = app.OnlyView().TextSession;
        app.Run(() =>
        {
            a.IsVisible = false;
            app.Window.HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "日" }, session);
        });
        Assert.AreEqual("", b.Text);
    }

    [TestMethod]
    public void OldResult_IsForNobody_AlsoAfterAnEmptyTextInWork()
    {
        var box = new PasswordBox();
        var next = new TextBox();
        using var app = TextFieldTests.Start(new VStack(box, next));
        app.PressKey(Key.Tab);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "とう" });
        var session = app.OnlyView().TextSession;
        app.Run(() =>
        {
            next.Focus();
            app.Window.HandleText(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "" }, session);
            app.Window.HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "東" }, session);
        });
        Assert.AreEqual("", next.Text);
    }

    [TestMethod]
    public void ResultFromBeforeHotReload_IsForNobody()
    {
        using var app = new HotReloadTests.Reloaded(() => new Window("Test") { Content = new PasswordBox() }, features: PlatformFeatures.TextInput);
        var original = (PasswordBox)app.Window.Content!;
        original.Focus();
        app.Turn();
        app.Turn();
        app.Screen.Sink.TextInput(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "に", Caret = 1 });
        app.Turn();
        Assert.IsTrue(original.Editor.IsComposing);
        app.Screen.Sink.TextInput(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "日" });
        Assert.IsTrue(app.Reload());
        app.Turn();
        app.Turn();
        Assert.AreEqual(0, ((PasswordBox)app.Window.Content!).Length);
    }

    [TestMethod]
    public void Paste_IsDropped_WhenThePasswordIsCleared()
    {
        var box = new PasswordBox();
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.Type("abc");
        app.System.Clipboard.IsBusy = true;
        app.System.Clipboard.Text = "sample";
        app.PressKey(Key.V, KeyModifiers.Control);
        app.Run(box.Clear);
        app.System.Clipboard.IsBusy = false;
        Assert.AreEqual(0, box.Length);
    }

    [TestMethod]
    public void Paste_IsDropped_WhenThePasswordIsReplaced()
    {
        var box = new PasswordBox();
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.Type("x");
        app.System.Clipboard.IsBusy = true;
        app.System.Clipboard.Text = "sample";
        app.PressKey(Key.V, KeyModifiers.Control);
        app.Run(() => box.Set("😀"));
        app.System.Clipboard.IsBusy = false;
        Assert.IsTrue(box.Use(static password => password is "😀"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    [DoNotParallelize]
    public void RemovedPassword_IsNotKeptByAPaste(bool paste)
    {
        var row = new VStack();
        using var app = TextFieldTests.Start(row);
        var weak = Make(app, row, paste);
        app.Turn();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(weak.IsAlive);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Make(TestApplication app, VStack row, bool paste)
        {
            var password = new PasswordBox();
            app.Run(() => row.Add(password));
            app.PressKey(Key.Tab);
            app.Type("abc");
            if (paste)
            {
                app.System.Clipboard.IsBusy = true;
                app.PressKey(Key.V, KeyModifiers.Control);
            }

            app.Run(() => row.Remove(password));
            return new WeakReference(password.Editor.Text);
        }
    }

    [TestMethod]
    public void Pastes_KeepTheirOrder_WhenTheLastOneComesFirst()
    {
        var editor = new TextEditor(new TextDocument());
        var first = editor.Mark();
        var second = editor.Mark();
        editor.Insert(second, "B", default);
        editor.Insert(first, "A", default);
        Assert.AreEqual("AB", editor.Text.ToString());
    }

    [TestMethod]
    public void PastedSecret_IsWiped_AlsoWhenItCannotBeWritten()
    {
        // The place is wrong on purpose, so the insertion fails.
        var editor = new TextEditor(new SecretText()) { IsSecret = true };
        var mark = editor.Mark();
        mark.Range = new TextRange(3, 3);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.Insert(mark, "synthetic", default));

        // The next one who rents memory gets the same.
        using var buffer = new PooledBuffer<char>("synthetic".Length);
        Assert.DoesNotContain("synthetic", buffer.Span.ToString());
    }

    [TestMethod]
    public void LetterAfterTab_IsForTheNextField_LongAfterATextInWork()
    {
        // The input method of the first field has never sent a result.
        var (first, second, third) = (new TextBox(), new TextBox(), new TextBox());
        using var app = TextFieldTests.Start(new VStack(first, second, third));
        app.PressKey(Key.Tab);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "に", Caret = 1 });
        app.Run(() => second.Focus());
        var session = app.OnlyView().TextSession;
        app.Run(() =>
        {
            third.Focus();
            app.Window.HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "x" }, session);
        });
        Assert.AreEqual(("", "", "x"), (first.Text, second.Text, third.Text));
    }

    [TestMethod]
    [DataRow(Key.V)]
    [DataRow(Key.X)]
    [DataRow(Key.C)]
    public void ClipboardThatGivesUp_IsNoErrorOfTheApp(Key key)
    {
        // The window system does this when the application ends.
        var box = new TextBox().Text("abc");
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.System.Clipboard.IsBusy = true;
        app.PressKey(key, KeyModifiers.Control);
        app.System.Clipboard.Cancel();
        Assert.AreEqual(key == Key.X ? "" : "abc", box.Text);
    }

    [TestMethod]
    public void TextInWork_EndsWhenAWindowOpensThatMustBeClosedFirst()
    {
        var box = new TextBox().Text("ab");
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "に", Caret = 1 });
        Assert.IsNotNull(app.TextInput);
        var modal = new Window("Modal") { Owner = app.Window, IsModal = true };
        app.Run(() => app.Application.Show(modal));
        Assert.IsFalse(box.Editor.IsComposing);
        Assert.IsNull(app.TextInput);
        app.Run(modal.Close);
        Assert.IsNotNull(app.TextInput);
        Assert.AreEqual("ab", box.Text);
    }
}
