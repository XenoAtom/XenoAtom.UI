// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>AltGr writes characters such as @, and is no Alt for a menu.</summary>
[TestClass]
public sealed class AltGrTests
{
    [TestMethod]
    [DataRow(true, SDL_Keymod.SDL_KMOD_RALT, true, KeyModifiers.AltGr, DisplayName = "SDL leaves the Control of AltGr out")]
    [DataRow(true, SDL_Keymod.SDL_KMOD_RALT, false, KeyModifiers.Alt, DisplayName = "The keyboard has no AltGr")]
    [DataRow(true, SDL_Keymod.SDL_KMOD_LALT, true, KeyModifiers.Alt, DisplayName = "The left Alt")]
    [DataRow(true, SDL_Keymod.SDL_KMOD_RALT | SDL_Keymod.SDL_KMOD_LCTRL, true, KeyModifiers.AltGr, DisplayName = "SDL tells the Control")]
    [DataRow(false, SDL_Keymod.SDL_KMOD_RALT, true, KeyModifiers.Alt, DisplayName = "Another system")]
    public void AltGrOfWindows_IsNotAlt(bool isWindows, SDL_Keymod modifiers, bool hasAltGr, KeyModifiers expected)
        => Assert.AreEqual(expected, SdlKeys.GetModifiers(SdlKeys.FindAltGr(modifiers, isWindows, hasAltGr), isWindows));

    [TestMethod]
    [DataRow(SDL_Keymod.SDL_KMOD_MODE, '@', true, DisplayName = "A character with AltGr")]
    [DataRow(SDL_Keymod.SDL_KMOD_MODE | SDL_Keymod.SDL_KMOD_SHIFT, '@', true, DisplayName = "Only with Shift")]
    [DataRow(SDL_Keymod.SDL_KMOD_MODE, '\uFFFD', true, DisplayName = "Several characters")]
    [DataRow(SDL_Keymod.SDL_KMOD_MODE, '\0', false, DisplayName = "Nothing")]
    [DataRow(SDL_Keymod.SDL_KMOD_MODE, 'q', false, DisplayName = "The same as without it")]
    public void ALayout_HasAltGr_WhenAKeyWritesSomethingElseWithIt(SDL_Keymod modifiers, char character, bool expected)
    {
        Assert.AreEqual(expected, SdlKeys.HasAltGr((code, asked) => code != SDL_Scancode.SDL_SCANCODE_Q ? 0 : asked == modifiers ? (SDL_Keycode)character : (asked & SDL_Keymod.SDL_KMOD_MODE) == 0 ? SDL_Keycode.SDLK_Q : 0));

        // The key itself counts as AltGr too, so it does not open the menu bar.
        Assert.AreEqual(expected ? KeyModifiers.AltGr : KeyModifiers.Alt, SdlKeys.GetModifiers(SdlKeys.FindAltGr(SDL_Keymod.SDL_KMOD_RALT, isWindows: true, expected), isWindows: true));
    }
}
