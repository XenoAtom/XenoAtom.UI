// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A source that keeps its text in another form, and so makes a new string each time that it is read.</summary>
[TestClass]
public sealed class TextBoxSourceTests
{
    [TestMethod]
    public void SourceThatMakesNewStrings_GetsWhatIsWritten()
    {
        var characters = new State<char[]>([.. "cedar"]);
        var box = new TextBox();
        box.Bind.Text.BindTo(new Binding<string>(characters, CharactersAccessor.Default));
        using var app = TestApplication.Show(box);
        app.Activate();
        box.Focus();
        app.PressKey(Key.End);
        app.Type("s");
        app.Type("!");
        Assert.AreEqual("cedars!", new string(characters.Value));
        Assert.AreEqual("cedars!", app.Find(Role.TextBox).Value);
        app.PressKey(Key.Backspace);
        Assert.AreEqual("cedars", new string(characters.Value));
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("cedars!", new string(characters.Value));

        // The source can still have the last word.
        app.Run(() => characters.Value = [.. "oak"]);
        Assert.AreEqual("oak", app.Find(Role.TextBox).Value);
        app.PressKey(Key.End);
        app.Type("#");
        Assert.AreEqual("oak", app.Find(Role.TextBox).Value);
    }

    [TestMethod]
    public void SourceThatMakesNewStrings_LosesNothingOfFastKeys()
    {
        var characters = new State<char[]>([.. "cedar"]);
        var box = new TextBox();
        box.Bind.Text.BindTo(new Binding<string>(characters, CharactersAccessor.Default));
        using var app = TestApplication.Show(box);
        app.Activate();
        box.Focus();
        app.PressKey(Key.Home);

        // Each letter is on its way to the screen before the source has it, and the layout still waits for the letter before.
        app.Run(() =>
        {
            foreach (var letter in "red ")
            {
                box.Window!.HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = letter.ToString() });
            }
        });
        Assert.AreEqual("red cedar", new string(characters.Value));
        Assert.AreEqual("red cedar", app.Find(Role.TextBox).Value);
    }

    private sealed class CharactersAccessor() : BindingAccessor<string>("Characters", isReadOnly: false, isCorrected: true)
    {
        public static readonly CharactersAccessor Default = new();

        public override string GetValue(object owner) => new(((State<char[]>)owner).Value);

        public override void SetValue(object owner, string value) => ((State<char[]>)owner).Value = [.. value.Replace("#", "", StringComparison.Ordinal)];
    }
}
