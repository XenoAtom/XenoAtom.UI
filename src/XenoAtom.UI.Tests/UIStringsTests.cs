// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Reflection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class UIStringsTests
{
    [TestMethod]
    public void MenuOfATextBox_HasTheWordsOfTheApp_AndChangesWithThem()
    {
        using var app = new TestApplication(static () => new Window("Words") { Content = new TextBox { Name = "Host", Text = "melody", IsClearable = true, Width = 200 } });
        app.Application.Use(new German());
        app.Run(() => app.Window.Content!.Focus());
        app.PressKey(Key.Menu);
        app.Find(Role.MenuItem, "Kopieren");
        app.Find(Role.MenuItem, "Alles auswählen");
        app.PressKey(Key.Escape);
        app.Find(Role.Button, "Leeren");

        app.Application.Use(UIStrings.English);
        app.PressKey(Key.Menu);
        app.Find(Role.MenuItem, "Copy");
        app.PressKey(Key.Escape);
        app.Find(Role.Button, "Clear");
    }

    [TestMethod]
    public void AnOpenMenu_TakesNewWords()
    {
        using var app = new TestApplication(static () => new Window("Words") { Content = new TextBox { Name = "Host", Text = "melody", Width = 200 } });
        app.Run(() => app.Window.Content!.Focus());
        app.PressKey(Key.Menu);
        app.Find(Role.MenuItem, "Copy");
        app.Application.Use(new German());
        app.Find(Role.MenuItem, "Kopieren");
    }

    [TestMethod]
    public void KeysOfAnOpenMenuAndTooltip_TakeNewWords()
    {
        var command = new Command("Remove", static () => { }) { Gesture = new KeyGesture(Key.Delete, KeyModifiers.Control) };
        var button = new Button(command);
        using var app = new TestApplication(() => new Window("Words") { Width = 300, Height = 200, Content = new VStack(button) });
        app.Run(() => new Menu(new MenuItem(command)).Open(button));
        app.Find<TextBlock>(static text => text.Text == "Ctrl+Del");
        app.Application.Use(new German());
        app.Find<TextBlock>(static text => text.Text == "Strg+Entf");
        app.PressKey(Key.Escape);

        app.MovePointer(button.Bounds.Center);
        app.Advance(TimeSpan.FromSeconds(1));
        app.Find<TextBlock>(static text => text.Text == "Strg+Entf");
        app.Application.Use(UIStrings.English);
        app.Find<TextBlock>(static text => text.Text == "Ctrl+Del");
    }

    [TestMethod]
    public void DialogThatOpensAgain_HasTheWordsOfItsNewPlace()
    {
        var (german, english) = (new Plate(new Button("A")).Use(new German()), new Plate(new Button("B")));
        var dialog = new Dialog("Save?", null, DialogButton.Save, DialogButton.Cancel);
        using var app = new TestApplication(() => new Window("Words") { Content = new VStack(german, english) });
        foreach (var (place, word) in new[] { (german, "Abbrechen"), (english, "Cancel"), (german, "Abbrechen") })
        {
            app.Run(() => _ = dialog.ShowAsync(place));
            app.Find(Role.Button, word).Click();
            app.FinishMotion();
        }
    }

    [TestMethod]
    public void MenuOfAPasswordBox_HasOneLanguage()
    {
        var box = new PasswordBox { Name = "Password" }.Use(new German());
        using var app = new TestApplication(() => new Window("Words") { Width = 300, Height = 200, Content = new VStack(box) });
        app.Run(() => box.Focus());
        app.PressKey(Key.Menu);
        app.Find(Role.MenuItem, "Alles auswählen");
        app.Find<TextBlock>(static text => text.Text == "Strg+V");
        app.Run(() => box.Use(UIStrings.English));
        app.Find(Role.MenuItem, "Select all");
        app.Find<TextBlock>(static text => text.Text == "Ctrl+V");
    }

    [TestMethod]
    public void Culture_ComesBack_WhenAnAppEndsOrCannotBegin()
    {
        var before = CultureInfo.CurrentCulture;
        var info = new ApplicationInfo { Culture = CultureInfo.GetCultureInfo("de-DE") };
        using (var runner = new ApplicationRunner(new ScriptedPlatform(), info, static () => new Window("Words")))
        {
            Assert.AreEqual("de-DE", CultureInfo.CurrentCulture.Name);
        }

        Assert.AreSame(before, CultureInfo.CurrentCulture);
        Assert.ThrowsExactly<InvalidOperationException>(() => new ApplicationRunner(new ScriptedPlatform(), info, static () => throw new InvalidOperationException("No.")));
        Assert.AreSame(before, CultureInfo.CurrentCulture);
        Assert.ThrowsExactly<InvalidOperationException>(() => new TestApplication(static () => throw new InvalidOperationException("No."), new TestOptions { Culture = CultureInfo.GetCultureInfo("fr-FR") }));
        Assert.AreSame(before, CultureInfo.CurrentCulture);
    }

    [TestMethod]
    public void ButtonWithoutAText_IsRefused()
    {
        Assert.ThrowsExactly<ArgumentNullException>(static () => new DialogButton(null!));
        Assert.ThrowsExactly<ArgumentNullException>(static () => DialogButton.OK with { Text = null! });
    }

    [TestMethod]
    public void NearestWords_Count()
    {
        var (inside, outside) = (TextBox.For<int>().Name("Inside"), TextBox.For<int>().Name("Outside"));
        using var app = new TestApplication(() => new Window("Words") { Content = new VStack(new Plate(inside).Use(new German()), outside) });
        foreach (var box in new[] { inside, outside })
        {
            app.Run(() => box.Focus());
            app.PressKey(Key.A, KeyModifiers.Control);
            app.Type("x");
        }

        Assert.AreEqual("Das ist kein gültiger Wert.", inside.Error);
        Assert.AreEqual(UIStrings.English.InvalidValue, outside.Error);
        app.Run(() => inside.InvalidText = "1 bis 9");
        Assert.AreEqual("1 bis 9", inside.Error);
        Assert.AreSame(UIStrings.English, UIStrings.Of(new Button("Nowhere")));
    }

    [TestMethod]
    public void Dialog_TranslatesItsOwnButtons_AndNoOthers()
    {
        var other = DialogButton.Save with { Text = "Save all" };
        using var app = new TestApplication(static () => new Window("Words") { Content = new Button("Open") }.Use(new German()));
        Task<DialogButton>? answer = null;
        app.Run(() => answer = Dialog.AskAsync(app.Window, "Save?", DialogButton.Save, other, DialogButton.Cancel));
        app.Find(Role.Button, "Save all");
        app.Find(Role.Button, "Abbrechen");
        app.Find(Role.Button, "Speichern").Click();
        Assert.AreEqual(DialogButton.Save, answer!.Result);
    }

    [TestMethod]
    public void DialogButtons_AreEqual_WhenTheirValuesAre()
    {
        Assert.AreEqual(DialogButton.Save, new DialogButton("Save") { IsMain = true });
        Assert.AreEqual(DialogButton.Save.GetHashCode(), new DialogButton("Save") { IsMain = true }.GetHashCode());
        Assert.AreNotEqual(DialogButton.Save, new DialogButton("Save"));
        Assert.AreNotEqual(DialogButton.Save, DialogButton.Save with { CanChoose = static () => true });
    }

    /// <summary>A button of the framework without a word would stay English in each language.</summary>
    [TestMethod]
    public void EachButtonOfTheFramework_HasItsWord()
    {
        foreach (var property in typeof(DialogButton).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            var button = (DialogButton)property.GetValue(null)!;
            Assert.IsTrue(button.HasWord, property.Name);
            Assert.AreEqual(typeof(UIStrings).GetProperty(property.Name)!.GetValue(UIStrings.English), button.Text);
        }
    }

    [TestMethod]
    public void Component_ThatFails_SaysItInTheLanguage()
    {
        using var app = new TestApplication(static () => new Window("Words") { Content = new Failing() }.Use(new German()), new TestOptions { ShowsFailedParts = true });
        app.Find(Role.Text, "Dieser Teil ist ausgefallen");
        app.Find(Role.Button, "Noch einmal");
    }

    [TestMethod]
    [DataRow(KeyboardStyle.Windows, "Strg+Umschalt+Entf", "Strg+K, S")]
    [DataRow(KeyboardStyle.Mac, "⇧⌘⌦", "⌘K S")]
    public void Keys_HaveTheNamesOfTheKeyboard(KeyboardStyle style, string expected, string sequence)
    {
        var german = new German();
        Assert.AreEqual(expected, KeyGesture.Primary(Key.Delete, KeyModifiers.Shift).ToString(style, german));
        Assert.AreEqual(sequence, KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.S)).ToString(style, german));
    }

    [TestMethod]
    public void Menu_ShowsTheKeysOfTheKeyboard()
    {
        var command = new Command("Entfernen", static () => { }) { Gesture = new KeyGesture(Key.Delete, KeyModifiers.Control) };
        var button = new Button("Mehr");
        using var app = new TestApplication(() => new Window("Words") { Content = button }.Use(new German()));
        app.Run(() => new Menu(new MenuItem(command)).Open(button));
        app.Find<TextBlock>(static text => text.Text == "Strg+Entf");
    }

    [TestMethod]
    [DataRow("de-DE", "1.234,5")]
    [DataRow("en-US", "1,234.5")]
    public void Culture_IsTheOneOfTheApp_InTextsAndAfterAnAwait(string name, string expected)
    {
        var before = CultureInfo.CurrentCulture;
        var value = new State<double>(1234.5);
        var written = "";
        var write = new Button("Write");
        write.Clicked += async (_, _) =>
        {
            await Task.Run(static () => { });
            written = $"{value.Value:N1}";
        };
        using (var app = new TestApplication(
            () => new Window("Words") { Content = new VStack(new TextBlock(() => $"{value.Value:N1}"), write) },
            new TestOptions { Culture = CultureInfo.GetCultureInfo(name) }))
        {
            Assert.AreEqual(expected, app.Find(Role.Text).Name);
            app.Find(Role.Button, "Write").Click();
            app.WaitUntil(() => written.Length > 0);
            Assert.AreEqual(expected, written);
        }

        Assert.AreSame(before, CultureInfo.CurrentCulture);
    }

    [TestMethod]
    public void Culture_IsInvariant_InATest_WhateverTheComputerHas()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            using var app = new TestApplication(static () => new Window("Words") { Content = TextBox.For<double>().Name("Speed").Value(0.5) });
            Assert.AreEqual("0.5", app.Find(Role.TextBox, "Speed").Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }

        Assert.AreEqual(CultureInfo.CurrentCulture, new ApplicationInfo().Culture);
        Assert.ThrowsExactly<ArgumentNullException>(static () => new ApplicationInfo { Culture = null! });
        Assert.ThrowsExactly<ArgumentNullException>(static () => new TestOptions { Culture = null! });
    }

    private sealed class Failing : Component
    {
        protected override Visual Build() => throw new InvalidOperationException("Das Laufwerk fehlt.");
    }

    private sealed class German : UIStrings
    {
        public override string Copy => "Kopieren";

        public override string SelectAll => "Alles auswählen";

        public override string Clear => "Leeren";

        public override string InvalidValue => "Das ist kein gültiger Wert.";

        public override string PartHasFailed => "Dieser Teil ist ausgefallen";

        public override string TryAgain => "Noch einmal";

        public override string Cancel => "Abbrechen";

        public override string Save => "Speichern";

        public override string GetKeyName(string name) => name switch
        {
            "Ctrl" => "Strg",
            "Shift" => "Umschalt",
            "Del" => "Entf",
            _ => name,
        };
    }
}
