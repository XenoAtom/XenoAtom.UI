// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Letters that somebody types before the window thread has heard that a field takes text. SDL gives no text for them.</summary>
[TestClass]
public sealed class EarlyLetterTests
{
    private const int Timeout = 12_000;

    [TestMethod]
    [Timeout(Timeout)]
    public void LettersAfterTheKeyThatMovesTheKeyboard_ReachTheField_WhileTheAppIsBusy()
    {
        using var isTyped = new ManualResetEventSlim();
        var text = "";
        var box = new TextBox();
        var window = new Window("Test") { Width = 200, Height = 100, Content = new VStack(new Button("List"), box) };
        window.OnKeyUp((_, ref _) => Volatile.Write(ref text, box.Text));
        window.OnKeyDown((_, ref e) =>
        {
            if (e is { Key: Key.F, Modifiers: KeyModifiers.Control })
            {
                e.IsHandled = true;
                isTyped.Wait(TimeSpan.FromSeconds(5));
                box.Focus();
            }
        });
        PlayedPlatform.Run(() => window, Play);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            Assert.IsFalse(SDL_TextInputActive(platform.Window));
            Type(platform, SDL_Scancode.SDL_SCANCODE_F, SDL_Keymod.SDL_KMOD_LCTRL);
            Type(platform, SDL_Scancode.SDL_SCANCODE_C);
            Type(platform, SDL_Scancode.SDL_SCANCODE_E, SDL_Keymod.SDL_KMOD_LSHIFT);
            Type(platform, SDL_Scancode.SDL_SCANCODE_D);
            yield return () => true;
            isTyped.Set();
            yield return () => SDL_TextInputActive(platform.Window);

            // From now on SDL writes the letters itself.
            Type(platform, SDL_Scancode.SDL_SCANCODE_A);
            platform.PushText("a\0"u8);
            Type(platform, SDL_Scancode.SDL_SCANCODE_LSHIFT);
            yield return () => Volatile.Read(ref text) == "cEda";
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void AKeyFromBeforeAChange_IsWrittenOnce()
    {
        // The key waits in the queue of SDL while the window thread turns the input of text on or off.
        using var window = new SdlInputTests.RecordedWindow();
        window.Push(window.CreateKey(SDL_EventType.SDL_EVENT_KEY_DOWN, SDL_Scancode.SDL_SCANCODE_C, SDL_Keycode.SDLK_C));
        window.Window.SetTextInput(new TextInputRequest { Area = RectF64.FromSize(0, 0, 10, 10) });
        Assert.AreEqual("c", window.TakeOne().MissedCharacter.ToString());

        window.Push(window.CreateKey(SDL_EventType.SDL_EVENT_KEY_DOWN, SDL_Scancode.SDL_SCANCODE_C, SDL_Keycode.SDLK_C));
        window.Window.SetTextInput(null);
        Assert.AreEqual(default, window.TakeOne().MissedCharacter);
    }

    [TestMethod]
    [DataRow(SDL_Scancode.SDL_SCANCODE_A, SDL_Keymod.SDL_KMOD_NONE, 'a')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_A, SDL_Keymod.SDL_KMOD_LSHIFT, 'A')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_A, SDL_Keymod.SDL_KMOD_CAPS, 'A')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_1, SDL_Keymod.SDL_KMOD_RSHIFT, '!')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_SPACE, SDL_Keymod.SDL_KMOD_NONE, ' ')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_KP_7, SDL_Keymod.SDL_KMOD_NUM, '7')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_KP_0, SDL_Keymod.SDL_KMOD_NUM, '0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_KP_4, SDL_Keymod.SDL_KMOD_NUM | SDL_Keymod.SDL_KMOD_LSHIFT, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_KP_PLUS, SDL_Keymod.SDL_KMOD_NONE, '+')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_A, SDL_Keymod.SDL_KMOD_LCTRL, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_A, SDL_Keymod.SDL_KMOD_LCTRL | SDL_Keymod.SDL_KMOD_RALT, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_A, SDL_Keymod.SDL_KMOD_LGUI, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_RETURN, SDL_Keymod.SDL_KMOD_NONE, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_TAB, SDL_Keymod.SDL_KMOD_NONE, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keymod.SDL_KMOD_NONE, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_BACKSPACE, SDL_Keymod.SDL_KMOD_NONE, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_DELETE, SDL_Keymod.SDL_KMOD_NONE, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_LEFT, SDL_Keymod.SDL_KMOD_NONE, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_F1, SDL_Keymod.SDL_KMOD_NONE, '\0')]
    [DataRow(SDL_Scancode.SDL_SCANCODE_LSHIFT, SDL_Keymod.SDL_KMOD_LSHIFT, '\0')]
    [Timeout(Timeout)]
    public void AKey_HasItsCharacter(SDL_Scancode code, SDL_Keymod modifiers, char character)
    {
        using var window = new SdlInputTests.RecordedWindow();
        var e = window.CreateKey(SDL_EventType.SDL_EVENT_KEY_DOWN, code, SDL_GetKeyFromScancode(code, SDL_Keymod.SDL_KMOD_NONE, true));
        (e.key.mod, e.key.reserved) = (modifiers, 12345);
        window.Push(e);
        Assert.AreEqual(character, window.TakeOne().MissedCharacter.Value);
    }

    [TestMethod]
    public void AKeyThatIsHeld_GoesOn_WhenSdlRepeatsItWithoutAText()
    {
        var keys = new EarlyKeys();
        Assert.AreEqual("a", Find(ref keys, SDL_Scancode.SDL_SCANCODE_A));

        // The window takes texts from now on. Another key that goes up changes nothing.
        Assert.AreEqual("a", Find(ref keys, SDL_Scancode.SDL_SCANCODE_A, isRepeat: true, takesText: true));
        Find(ref keys, SDL_Scancode.SDL_SCANCODE_TAB, isDown: false, takesText: true);
        Assert.AreEqual("a", Find(ref keys, SDL_Scancode.SDL_SCANCODE_A, isRepeat: true, takesText: true));

        // With a modifier SDL finds the text again.
        Find(ref keys, SDL_Scancode.SDL_SCANCODE_LSHIFT, takesText: true);
        Assert.AreEqual("", Find(ref keys, SDL_Scancode.SDL_SCANCODE_A, isRepeat: true, takesText: true));

        // The next key has its text from the beginning, and other systems ask the layout each time.
        Assert.AreEqual("", Find(ref keys, SDL_Scancode.SDL_SCANCODE_B, takesText: true));
        Assert.AreEqual("", Find(ref keys, SDL_Scancode.SDL_SCANCODE_B, isRepeat: true, takesText: true));
        Assert.AreEqual("a", Find(ref keys, SDL_Scancode.SDL_SCANCODE_A, keepsText: false));
        Assert.AreEqual("", Find(ref keys, SDL_Scancode.SDL_SCANCODE_A, isRepeat: true, takesText: true, keepsText: false));

        static string Find(ref EarlyKeys keys, SDL_Scancode code, bool isDown = true, bool isRepeat = false, bool takesText = false, bool keepsText = true)
        {
            var e = new SDL_KeyboardEvent { scancode = code, down = isDown, repeat = isRepeat };
            return keys.Find(e, takesText, keepsText, isMacOS: false) is { Value: > 0 } character ? character.ToString() : "";
        }
    }

    private static void Type(PlayedPlatform platform, SDL_Scancode code, SDL_Keymod modifiers = SDL_Keymod.SDL_KMOD_NONE)
    {
        var e = default(SDL_Event);
        (e.key.windowID, e.key.scancode, e.key.key, e.key.mod) = (SDL_GetWindowID(platform.Window), code, SDL_GetKeyFromScancode(code, SDL_Keymod.SDL_KMOD_NONE, true), modifiers);
        (e.key.type, e.key.down) = (SDL_EventType.SDL_EVENT_KEY_DOWN, true);
        PlayedPlatform.Push(e);
        (e.key.type, e.key.down) = (SDL_EventType.SDL_EVENT_KEY_UP, false);
        PlayedPlatform.Push(e);
    }
}
