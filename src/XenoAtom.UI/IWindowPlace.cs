// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

/// <summary>What a window needs from the area in which it stands. An app without areas has nothing that implements it.</summary>
internal interface IWindowPlace
{
    /// <summary>Gets the window around the area, also when it is not open, or <see langword="null"/> without one.</summary>
    Window? Around { get; }

    /// <summary>Gets where the window stands in the window of the system when it is neither maximized nor put away, or <see langword="null"/> before it has a place.</summary>
    RectF64? SeenPlace { get; }

    /// <summary>Opens another window beside this one in the area.</summary>
    void ShowBeside(Window window);

    /// <summary>The app or the user has chosen another state. The place tells the app.</summary>
    /// <param name="old">The state before.</param>
    void OnStateChosen(WindowState old);

    /// <summary>The window stays on top from now on, or not any more.</summary>
    void OnLevelChanged();

    void Activate();

    void Resize(SizeF64 size);

    void Close();

    /// <summary>Takes the window out of the area, with all that is in it.</summary>
    void Remove();
}

/// <summary>What a window of the system needs to know of the windows in it.</summary>
internal interface IInnerWindows
{
    /// <summary>Gets the inner window in which the keyboard is, or <see langword="null"/>.</summary>
    Window? Active { get; }

    /// <summary>Gets whether a visual is behind a window that has to be closed first.</summary>
    bool IsBlocked(Visual visual);

    /// <summary>Finds the window in an area that has to be closed before another one can be used.</summary>
    Window? FindModal(Window owner);

    /// <summary>Adds the places of the windows in areas that lie above a visual, in the window of the system.</summary>
    void AddAbove(Visual visual, ref List<RectF64>? places);

    /// <summary>The keyboard is somewhere else.</summary>
    void OnFocusMoved();

    /// <summary>The user presses something, before it gets the keyboard.</summary>
    /// <param name="found">What is under the pointer, also when it cannot be used now.</param>
    void OnPressed(Visual? found);

    /// <summary>Handles a key that nobody has used.</summary>
    /// <returns><see langword="true"/> when an inner window used the key.</returns>
    bool Navigate(in InputEvent input);

    /// <summary>The window around them has got the keyboard of the system, or lost it.</summary>
    void UpdateStates();

    /// <summary>A dialog has opened or closes. That of an inner window covers only this one.</summary>
    void ShowDialogs();

    /// <summary>The scale of the window around them has changed, or whether it shows who has the keyboard.</summary>
    void Mirror();

    /// <summary>A visual has left the window.</summary>
    void Forget(Visual visual);
}
