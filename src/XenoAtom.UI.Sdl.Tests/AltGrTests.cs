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
    public void AltGrOfWindows_IsNotAlt(bool isWindows, SDL_Keymod modifiers, bool canWrite, KeyModifiers expected)
        => Assert.AreEqual(expected, SdlKeys.GetModifiers(SdlKeys.FindAltGr(modifiers, isWindows, canWrite), isWindows));
}
