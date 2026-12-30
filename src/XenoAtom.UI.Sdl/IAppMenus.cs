// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The menu bar that all windows share. The platform knows only this of it: with a call of <see cref="MacMenu"/> itself, also a native app without menus would contain it.
/// </summary>
internal interface IAppMenus : IDisposable
{
    /// <summary>The user works with a window now, or it has gone.</summary>
    /// <param name="window">The window.</param>
    /// <param name="isActive">Whether the user works with it.</param>
    void OnOwnerChanged(IWindowSink window, bool isActive);

    /// <summary>SDL gives a key that goes down now to a window. The menus hear of the same one after this.</summary>
    void OnKeyHeard();

    /// <summary>The menu that was open has closed, and its item was chosen. See <see cref="SdlPlatform.IsMenuOpen"/>.</summary>
    void OnClosed();
}
