// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>An answer to a <see cref="Dialog"/>. A verb says more than a yes: "Remove", "Keep".</summary>
/// <remarks>Two with the same values are equal, so <c>answer == DialogButton.Save</c> works. The texts here are English: make your own for other languages.</remarks>
/// <param name="Text">What a user reads.</param>
public sealed record DialogButton(string Text)
{
    /// <summary>Gets "OK", the main answer.</summary>
    public static DialogButton OK { get; } = new("OK") { IsMain = true };

    /// <summary>Gets "Cancel", the safe answer.</summary>
    public static DialogButton Cancel { get; } = new("Cancel") { IsSafe = true };

    /// <summary>Gets "Save", the main answer.</summary>
    public static DialogButton Save { get; } = new("Save") { IsMain = true };

    /// <summary>Gets "Discard", which destroys something.</summary>
    public static DialogButton Discard { get; } = new("Discard") { IsDangerous = true };

    /// <summary>Gets "Yes", the main answer.</summary>
    public static DialogButton Yes { get; } = new("Yes") { IsMain = true };

    /// <summary>Gets "No", the safe answer.</summary>
    public static DialogButton No { get; } = new("No") { IsSafe = true };

    /// <summary>Gets "Close", the safe answer.</summary>
    public static DialogButton Close { get; } = new("Close") { IsSafe = true };

    /// <summary>Gets whether it is what most users want. Enter chooses it when the control with the keyboard does not use this key.</summary>
    public bool IsMain { get; init; }

    /// <summary>
    /// Gets whether nothing happens with it. It is also the answer when the user presses Escape or closes the window, and when the owner of the dialog goes
    /// away. Without one, the last button is the safe one.
    /// </summary>
    public bool IsSafe { get; init; }

    /// <summary>Gets whether it destroys something.</summary>
    public bool IsDangerous { get; init; }

    /// <summary>
    /// Gets a function that tells whether it can be chosen now, such as when a form is complete, or <see langword="null"/> when it always can. It runs again
    /// after a change of a bindable value that it has read. It does not count for the safe answer: a dialog can always be left.
    /// </summary>
    public Func<bool>? CanChoose { get; init; }

    internal ButtonKind Kind => IsDangerous ? ButtonKind.Danger : IsMain ? ButtonKind.Primary : ButtonKind.Normal;
}
