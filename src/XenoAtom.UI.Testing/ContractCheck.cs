// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Testing;

/// <summary>What <see cref="ControlContract"/> checks. A check that has nothing to do with a control passes.</summary>
public enum ContractCheck
{
    /// <summary>It has a role, a name when somebody can use it, and the states and actions of its role. A panel has none of them.</summary>
    Meaning,

    /// <summary>Tab goes through it forth, back and out again, and stops at each control in it once. What the pointer can use has a stop.</summary>
    Tab,

    /// <summary>
    /// The keys of the window, of a dialog and of commands stay free: Tab, F6, Escape, Shift+F10, unknown ones with Ctrl, and Enter in what is no button.
    /// </summary>
    FreeKeys,

    /// <summary>What the pointer does, a key and a screen reader do too, each once. A key that is held down does not press again.</summary>
    Actions,

    /// <summary>A press that ends elsewhere, or that something ends, does nothing: the control goes, is hidden or disabled, or a dialog opens.</summary>
    CanceledPress,

    /// <summary>Without <see cref="Visual.IsEnabled"/> it does nothing and says so, but it keeps the keyboard.</summary>
    Disabled,

    /// <summary>Its event tells whether a person or a program has acted.</summary>
    WhoActs,

    /// <summary>Who comes with Tab sees where the keyboard is.</summary>
    FocusIsSeen,

    /// <summary>From right to left it has the same size, and what is in it has the mirrored place. What it draws itself nobody can check: look at a <see cref="StateSheet"/> of one with <see cref="FlowDirection.RightToLeft"/>.</summary>
    RightToLeft,

    /// <summary>It has the same size on a display with a scale from 1 to 3.</summary>
    Scales,

    /// <summary>
    /// In a high contrast, with texts of 200 % and in <see cref="Rendering.DraftSkin"/> there is something to see, one who comes with Tab sees the keyboard, and what can be used
    /// looks different when it is disabled. With larger texts, no text is cut off when there is room.
    /// </summary>
    Looks,

    /// <summary>Hover, press, focus and a new value allocate nothing.</summary>
    Allocations,

    /// <summary>When it goes while it is used, the keyboard goes to a neighbor, and no timer, no frame and no reference stays.</summary>
    Leaving,

    /// <summary>After hot reload, what a person has changed is still there. A secret is not.</summary>
    Reload,

    /// <summary>What nobody may read is in no tree, no property and no change log.</summary>
    Secret,

    /// <summary>It survives <see cref="TestApplication.Explore(Func{Window}, int, int)"/>.</summary>
    Random,
}
