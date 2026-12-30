// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>The way through a list, and to an item by its first letters.</summary>
[TestClass]
public sealed class TypeToFindTests
{
    [TestMethod]
    [DataRow("k", 0, 2, DisplayName = "The next one")]
    [DataRow("kk", 0, 3, DisplayName = "The same letter again goes on")]
    [DataRow("kkkk", 0, 3, DisplayName = "After the last one comes the first one")]
    [DataRow("ki", 0, 3, DisplayName = "Two letters")]
    [DataRow("ka", 2, 2, DisplayName = "The one that was found stays when it fits")]
    [DataRow("new y", 0, 5, DisplayName = "A space in a name")]
    [DataRow("é", 0, 6, DisplayName = "Without its accent")]
    [DataRow("z", 1, -1, DisplayName = "None")]
    [DataRow("b", 0, -1, DisplayName = "Disabled")]
    [DataRow(" ", 0, -1, DisplayName = "Only a space")]
    [DataRow("a", 0, 0, DisplayName = "The only one is the current one")]
    public void Letters_FindAnItem(string text, int from, int expected)
    {
        var list = new Items("Alpha", "Beta!", "Kappa", "Kilo", "New Jersey", "New York", "Ernst");
        var typed = new TypeToFind();
        var (current, found) = (from, -1);
        foreach (var letter in text)
        {
            found = typed.OnText(Commit(letter.ToString(), TimeSpan.Zero), list, current);
            current = found >= 0 ? found : current;
        }

        Assert.AreEqual(expected, found);
    }

    [TestMethod]
    public void Letters_AfterAPause_BeginAgain()
    {
        var list = new Items("Alpha", "Nebraska", "Nevada", "Bravo");
        var typed = new TypeToFind();
        Assert.AreEqual(1, typed.OnText(Commit("n", TimeSpan.Zero), list, 0));
        Assert.IsTrue(typed.IsTyping(TimeSpan.FromMilliseconds(900)));
        Assert.IsFalse(typed.IsTyping(TimeSpan.FromMilliseconds(1000)));
        Assert.AreEqual(3, typed.OnText(Commit("b", TimeSpan.FromMilliseconds(1000)), list, 1));
    }

    [TestMethod]
    [DataRow("м", 1)]
    [DataRow("λ", 2)]
    [DataRow("東", 3)]
    [DataRow("カ", 4)]
    [DataRow("ｋ", 5)]
    public void Letters_OfOtherScripts(string text, int expected)
        => Assert.AreEqual(expected, new TypeToFind().OnText(Commit(text, TimeSpan.Zero), new Items("Alpha", "Москва", "Λάρισα", "東京", "かわさき", "Kilo"), 0));

    [TestMethod]
    [DataRow(Key.Down, 1, 3)]
    [DataRow(Key.Down, 5, 5, DisplayName = "At the end it stays")]
    [DataRow(Key.Down, -1, 1)]
    [DataRow(Key.Up, 3, 1)]
    [DataRow(Key.Up, 1, 1, DisplayName = "At the start it stays")]
    [DataRow(Key.Up, -1, 5)]
    [DataRow(Key.Home, 4, 1)]
    [DataRow(Key.End, 1, 5)]
    [DataRow(Key.PageDown, 1, 4)]
    [DataRow(Key.PageDown, 4, 5, DisplayName = "The last ones are disabled")]
    [DataRow(Key.PageUp, 5, 1, DisplayName = "It goes on past a disabled one")]
    [DataRow(Key.PageUp, 3, 1)]
    [DataRow(Key.A, 3, -1)]
    public void Keys_GoPastDisabledItems(Key key, int from, int expected)
        => Assert.AreEqual(expected, ItemWay.Find(new Items("a!", "b", "c!", "d", "e", "f", "g!"), from, key, page: 3));

    [TestMethod]
    public void Keys_WithoutAnItem_FindNothing()
    {
        foreach (var key in new[] { Key.Down, Key.Up, Key.Home, Key.End, Key.PageUp, Key.PageDown })
        {
            Assert.AreEqual(-1, ItemWay.Find(new Items(), -1, key, page: 3), $"{key}");
            Assert.AreEqual(-1, ItemWay.Find(new Items("a!", "b!"), -1, key, page: 3), $"{key}");
        }
    }

    [TestMethod]
    [DataRow("", 1)]
    [DataRow("tr", 2)]
    public void KeyWithoutText_FollowsTheLanguage(string language, int expected)
    {
        // After a finger the window gets no text yet, so the name of the first key counts.
        var e = new KeyEvent(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.I });
        Assert.AreEqual(expected, new TypeToFind().OnKey(ref e, new Window("Letters"), new Items("Exit", "Import", "\u0130ndir") { Language = CultureInfo.GetCultureInfo(language) }, 0));
    }

    private static TextInputEvent Commit(string text, TimeSpan time) => new() { Kind = TextInputEventKind.Commit, Text = text, Caret = text.Length, Time = time };

    /// <param name="texts">The texts. One with an exclamation mark is disabled.</param>
    private sealed class Items(params string[] texts) : IItemList
    {
        public int ItemCount => texts.Length;

        public CultureInfo Language { get; init; } = CultureInfo.InvariantCulture;

        public bool CanUse(int index) => !texts[index].EndsWith('!');

        public string GetText(int index) => texts[index];
    }
}
