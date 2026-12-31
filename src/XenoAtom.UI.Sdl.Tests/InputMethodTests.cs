// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Sessions of input methods, played as events of SDL into a real field.</summary>
/// <remarks>
/// One is a recording, and says so. The others are written by the source of SDL 3.4, which says what each system sends and in which order:
/// <c>SDL_cocoakeyboard.m</c>, <c>SDL_windowskeyboard.c</c>, <c>SDL_windowsevents.c</c>, <c>SDL_ibus.c</c>, <c>SDL_fcitx.c</c> and <c>SDL_waylandevents.c</c>.
/// The texts between are those that the input methods are known to show. Replace one by a recording when a person has made it.
/// </remarks>
[TestClass]
public sealed class InputMethodTests
{
    private const int Timeout = 8_000;

    // macOS: SDL sends no key that the input method has taken, only that it goes up. A result ends the text in work first.
    [TestMethod]
    [Timeout(Timeout)]
    public void Mac_JapaneseWithCandidates()
    {
        using var session = new Session();
        session.Edit("ｔ", 1).KeyUp(SDL_Keycode.SDLK_T);
        session.Edit("と", 1).KeyUp(SDL_Keycode.SDLK_O);
        session.Edit("とう", 2).Edit("とうｋ", 3).Edit("とうきょ", 4).Edit("とうきょう", 5);
        session.Expect("");

        // Space shows the candidates. The part that is chosen is the selection.
        session.Edit("東京", 0, 2).KeyUp(SDL_Keycode.SDLK_SPACE);
        session.Edit("とうきょう", 0, 5).Edit("東京", 0, 2).Expect("");
        session.EndEdit().Text("東京").KeyUp(SDL_Keycode.SDLK_RETURN);
        session.Expect("東京", committed: 0);

        // The next Enter is for the field.
        session.Key(SDL_Keycode.SDLK_RETURN).Expect("東京", committed: 1);
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Mac_DeadKey()
    {
        using var session = new Session();
        session.KeyWithText(SDL_Keycode.SDLK_C, "c");
        session.Edit("´", 1).KeyUp(SDL_Keycode.SDLK_E);
        session.Expect("c");
        session.EndEdit().Text("é").KeyUp(SDL_Keycode.SDLK_E);
        session.Expect("cé");
    }

    // The letter is there already. SDL deletes it with a key of its own.
    [TestMethod]
    [Timeout(Timeout)]
    public void Mac_LetterIsCorrectedByHoldingTheKey()
    {
        using var session = new Session();
        session.KeyWithText(SDL_Keycode.SDLK_C, "c").KeyWithText(SDL_Keycode.SDLK_E, "e");
        session.Key(SDL_Keycode.SDLK_BACKSPACE).Text("è").KeyUp(SDL_Keycode.SDLK_1);
        session.Expect("cè");
    }

    // The window of the emoji and the dictation write without a key and without a text in work.
    [TestMethod]
    [Timeout(Timeout)]
    public void Mac_EmojiWindowAndDictation()
    {
        using var session = new Session();
        session.Text("👨‍👩‍👧").Text("Hello world").Expect("👨‍👩‍👧Hello world");
    }

    // Escape first goes back to the letters, and then ends the text in work. Neither is for the field.
    [TestMethod]
    [Timeout(Timeout)]
    public void Mac_EscapeLeavesTheTextInWork()
    {
        using var session = new Session();
        session.Edit("蚊", 0, 1).Edit("か", 1).KeyUp(SDL_Keycode.SDLK_ESCAPE);
        session.EndEdit().KeyUp(SDL_Keycode.SDLK_ESCAPE);
        session.Expect("");
        Assert.IsTrue(session.HasKeyboard);
        session.Key(SDL_Keycode.SDLK_ESCAPE);
        Assert.IsFalse(session.HasKeyboard);
    }

    // Windows: the keys of the input method do not come, and a part that is chosen is only told when the caret is at its start.
    [TestMethod]
    [Timeout(Timeout)]
    public void Windows_JapaneseWithTwoParts()
    {
        using var session = new Session();
        session.Edit("ｋ", 1).KeyUp(SDL_Keycode.SDLK_K).Edit("きょう", 3).Edit("きょうは", 4);
        session.Edit("今日は", 0, 3).Edit("今日は", 0, 2).Edit("京は", 0, 1).Expect("");
        session.EndEdit().Text("京は").KeyUp(SDL_Keycode.SDLK_RETURN);
        session.Expect("京は", committed: 0);
    }

    // One message has the result of a syllable and the start of the next one.
    [TestMethod]
    [Timeout(Timeout)]
    public void Windows_KoreanSyllables()
    {
        using var session = new Session();
        session.Edit("ㅎ", 0).Edit("하", 0).Edit("한", 0);
        session.EndEdit().Text("한").Edit("ㄱ", 0).Expect("한");
        session.Edit("그", 0).Edit("글", 0).Expect("한");

        // The key that ends a syllable without belonging to it comes after the result.
        session.EndEdit().Text("글").KeyWithText(SDL_Keycode.SDLK_SPACE, " ");
        session.Expect("한글 ");
    }

    // The keys go down as always, and only the second one has a text.
    [TestMethod]
    [Timeout(Timeout)]
    public void Windows_DeadKey()
    {
        using var session = new Session();
        session.Key(SDL_Keycode.SDLK_LEFTBRACKET).KeyWithText(SDL_Keycode.SDLK_E, "ê").Expect("ê");
    }

    // The window for emoji sends each character of Unicode alone.
    [TestMethod]
    [Timeout(Timeout)]
    public void Windows_EmojiWindow()
    {
        using var session = new Session();
        session.Text("👨").Text("\u200D").Text("👩").Text("\u200D").Text("👧").Expect("👨‍👩‍👧");
        session.Key(SDL_Keycode.SDLK_BACKSPACE).Expect("");
    }

    // A recording: IBus 1.5.34 with Anthy 1.5.18 on Ubuntu 26.04 with X11, typed with xdotool on 2026-12-30. SDL speaks XIM there, so no key of
    // the input method comes, not even that it goes up. The first letters are "nihongo", then the space bar and Enter, and Enter again.
    [TestMethod]
    [Timeout(Timeout)]
    public void IBusWithX11_Japanese()
    {
        using var session = new Session();
        session.Edit("n", 1).Edit("に", 1).Edit("にh", 2).Edit("にほ", 2).Edit("にほn", 3).Edit("にほんg", 4).Edit("にほんご", 4).Expect("");
        session.Edit("日本語", 0, 3).Expect("");
        session.EndEdit().Text("日本語").Expect("日本語", committed: 0);
        session.Key(SDL_Keycode.SDLK_RETURN).Expect("日本語", committed: 1);
        session.Edit("k", 1).Edit("か", 1);
        session.App.ChangeState(WindowState.None);
        session.Expect("日本語", committed: 1);
    }

    // IBus on Wayland: SDL speaks with it directly. The text in work has the place of its parts, or only a caret, or nothing.
    [TestMethod]
    [Timeout(Timeout)]
    public void IBusWithWayland_JapaneseAndChinese()
    {
        using var session = new Session();
        session.Edit("に", 0, 1).Edit("にほん", 0, 3).Edit("日本", 0, 2).Expect("");
        session.EndEdit().Text("日本").EndEdit().Expect("日本");
        session.Edit("n", 1, -1).Edit("ni", 2, -1).Edit("ni hao", -1, -1).Expect("日本");

        // Here the result comes before the end.
        session.Text("你好").EndEdit().Expect("日本你好", committed: 0);
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Fcitx_Chinese()
    {
        using var session = new Session();
        session.Edit("zhong", 5, -1).Edit("zhong wen", 9, -1).Expect("");
        session.Text("中文").EndEdit().Expect("中文");

        // The first word is chosen, and the rest stays in work.
        session.Edit("你hao", 1, 3).Expect("中文");
        session.EndEdit().Expect("中文");
    }

    // The emoji before the caret has two characters of .NET, and one of SDL.
    [TestMethod]
    [Timeout(Timeout)]
    public void TextInWork_StandsBehindAnEmoji()
    {
        using var session = new Session();
        session.Text("😀").Text("b");
        session.App.PressKey(Key.Left);
        var before = session.App.TextInput!.Value.Caret;
        session.Edit("😀か", 2);
        Assert.IsGreaterThan(before + 20, session.App.TextInput!.Value.Caret);
        session.EndEdit();
        Assert.AreEqual(before, session.App.TextInput!.Value.Caret);
        session.Text("蚊").Expect("😀蚊b");
    }

    /// <summary>A field with the keyboard, behind a window of SDL. The names of the steps are those of SDL.</summary>
    private sealed class Session : IDisposable
    {
        private readonly SdlInputTests.RecordedWindow _window = new();
        private readonly TextBox _box = new();
        private int _committed;
        private int _submitted;

        public Session()
        {
            _box.OnCommitted(_ => _committed++).OnSubmitted(_ => _submitted++);
            App = new TestApplication(() => new Window("Test") { Content = _box });
            App.Activate();
            App.Run(() => _box.Focus());
        }

        public TestApplication App { get; }

        public bool HasKeyboard => _box.IsFocused;

        public Session Edit(string text, int start, int length = 0)
        {
            _window.PushText(SDL_EventType.SDL_EVENT_TEXT_EDITING, text, start, length);
            return Play();
        }

        public Session EndEdit() => Edit("", 0);

        public Session Text(string text)
        {
            _window.PushText(SDL_EventType.SDL_EVENT_TEXT_INPUT, text);
            return Play();
        }

        public Session KeyDown(SDL_Keycode key) => Push(SDL_EventType.SDL_EVENT_KEY_DOWN, key);

        public Session KeyUp(SDL_Keycode key) => Push(SDL_EventType.SDL_EVENT_KEY_UP, key);

        public Session Key(SDL_Keycode key) => KeyDown(key).KeyUp(key);

        public Session KeyWithText(SDL_Keycode key, string text) => KeyDown(key).Text(text).KeyUp(key);

        public void Expect(string text, int committed = 0)
        {
            Assert.AreEqual(text, _box.Text);
            // Nobody leaves the field, so each time it was the key.
            Assert.AreEqual((committed, committed), (_committed, _submitted));
        }

        public void Dispose()
        {
            App.Dispose();
            _window.Dispose();
        }

        private Session Push(SDL_EventType type, SDL_Keycode key)
        {
            _window.Push(_window.CreateKey(type, SDL_Scancode.SDL_SCANCODE_UNKNOWN, key));
            return Play();
        }

        private Session Play()
        {
            foreach (var input in _window.Take())
            {
                App.Send(input with { Time = default });
            }

            foreach (var text in _window.Sink.Texts)
            {
                App.Send(text with { Time = default });
            }

            _window.Sink.Texts.Clear();
            return this;
        }
    }
}
