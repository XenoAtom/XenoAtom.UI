// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The language of the words is not the way in which the user writes numbers: an English app stays English on a computer in Turkey.</summary>
[TestClass]
public sealed class WordLanguageTests
{
    private static readonly TestOptions s_inTurkey = new() { Culture = CultureInfo.GetCultureInfo("tr-TR") };

    [TestMethod]
    [DataRow(double.NaN, "MOTION", "MOT\u0130ON")]
    [DataRow(30, "MOTION", "MOT\u0130ON")]
    public void Capitals_FollowTheWords(double width, string english, string turkish)
    {
        // In a narrow place the ellipsis is in the middle, and the whole text is kept in another way.
        var (first, second, number) = (Create("Motion"), Create("Motion"), new State<double>(1.5));
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(first, new Plate(second).Use(new Turkish()), new TextBlock(() => $"{number.Value}")) }, s_inTurkey);
        app.Run(static () => { });
        Assert.AreEqual(double.IsNaN(width), !first.IsTrimmed);
        Assert.AreEqual(english, first.Shown!.Text.ToString());
        Assert.AreEqual(turkish, second.Shown!.Text.ToString());

        // Numbers are still those of the user, and the language changes while the app runs.
        Assert.AreEqual("1,5", ((TextBlock)((VStack)app.Window.Content!).Children[2]).Shown!.Text.ToString());
        app.Application.Use(new Turkish());
        app.Run(static () => { });
        Assert.AreEqual(turkish, first.Shown!.Text.ToString());
        app.Application.Use(UIStrings.English);
        app.Run(static () => { });
        Assert.AreEqual(english, first.Shown!.Text.ToString());

        TextBlock Create(string text) => new(text) { Kind = TextKind.Overline, Width = width, Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.Middle };
    }

    [TestMethod]
    public void NewText_WithAnotherLetter_IsShown()
    {
        // In Turkish these are two letters, and they have two capitals.
        var text = new TextBlock("s\u0131r") { Kind = TextKind.Overline };
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(text) });
        app.Application.Use(new Turkish());
        app.Run(static () => { });
        Assert.AreEqual("SIR", text.Shown!.Text.ToString());
        app.Run(() => text.Text = "sir");
        Assert.AreEqual("S\u0130R", text.Shown!.Text.ToString());
    }

    [TestMethod]
    [DataRow(false, "Import")]
    [DataRow(true, "\u0130ndir")]
    public void LetterInAMenu_FindsTheWord(bool isTurkish, string found)
    {
        var button = new Button("File");
        button.ContextMenu(new Menu(new MenuItem("Exit", static () => { }), new MenuItem("Import", static () => { }), new MenuItem("\u0130ndir", static () => { })));
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(button) }, s_inTurkey);
        if (isTurkish)
        {
            app.Application.Use(new Turkish());
        }

        app.Run(() => button.Focus());
        app.PressKey(Key.Menu);
        app.Type("i");
        Assert.AreEqual(found, (app.Window.FocusedVisual as MenuItem)?.Text);
    }

    [TestMethod]
    [DataRow(false, "Import")]
    [DataRow(true, "\u0130ndir")]
    public void TextInASelect_FindsTheWord(bool isTurkish, string found)
    {
        var select = new Select<string>("Exit", ["Exit", "Import", "\u0130ndir"]);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(select) }, s_inTurkey);
        if (isTurkish)
        {
            app.Application.Use(new Turkish());
        }

        app.Run(() => select.Focus());
        app.PressKey(Key.Enter);
        app.Type("i");
        app.PressKey(Key.Enter);
        Assert.AreEqual(found, select.Value);
    }

    private sealed class Turkish : UIStrings
    {
        public override CultureInfo Language { get; } = CultureInfo.GetCultureInfo("tr");
    }
}
