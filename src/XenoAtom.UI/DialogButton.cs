// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>An answer to a <see cref="Dialog"/>. A verb says more than a yes: "Remove", "Keep".</summary>
/// <remarks>Two with the same values are equal, so <c>answer == DialogButton.Save</c> works. The texts of the buttons here come from <see cref="UIStrings"/>.</remarks>
/// <param name="Text">What a user reads.</param>
public sealed record DialogButton(string Text)
{
    /// <summary>Gets what a user reads.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public string Text { get; init => field = value ?? throw new ArgumentNullException(nameof(value)); } = Text ?? throw new ArgumentNullException(nameof(Text));

    /// <summary>Gets "OK", the main answer.</summary>
    public static DialogButton Ok { get; } = new("OK") { Word = static strings => strings.Ok, IsMain = true };

    /// <summary>Gets "Cancel", the safe answer.</summary>
    public static DialogButton Cancel { get; } = new("Cancel") { Word = static strings => strings.Cancel, IsSafe = true };

    /// <summary>Gets "Save", the main answer.</summary>
    public static DialogButton Save { get; } = new("Save") { Word = static strings => strings.Save, IsMain = true };

    /// <summary>Gets "Discard", which destroys something.</summary>
    public static DialogButton Discard { get; } = new("Discard") { Word = static strings => strings.Discard, IsDangerous = true };

    /// <summary>Gets "Yes", the main answer.</summary>
    public static DialogButton Yes { get; } = new("Yes") { Word = static strings => strings.Yes, IsMain = true };

    /// <summary>Gets "No", the safe answer.</summary>
    public static DialogButton No { get; } = new("No") { Word = static strings => strings.No, IsSafe = true };

    /// <summary>Gets "Close", the safe answer.</summary>
    public static DialogButton Close { get; } = new("Close") { Word = static strings => strings.Close, IsSafe = true };

    /// <summary>Gets whether it is what most users want. Enter chooses it when the control with the keyboard does not use this key.</summary>
    public bool IsMain { get; init; }

    /// <summary>
    /// Gets whether nothing happens with it. It is also the answer when the user presses Escape or closes the window, and when the owner of the dialog goes
    /// away. A dialog with several buttons needs one, and so does one with a <see cref="Check"/>.
    /// </summary>
    public bool IsSafe { get; init; }

    /// <summary>Gets whether it destroys something.</summary>
    public bool IsDangerous { get; init; }

    /// <summary>
    /// Gets a function that tells whether it can be chosen now, such as when a form is complete, or <see langword="null"/> when it always can. It runs again
    /// after a change of a bindable value that it has read. It does not count for the safe answer: a dialog can always be left.
    /// </summary>
    public Func<bool>? CanChoose { get; init; }

    /// <summary>
    /// Gets a function that runs when somebody chooses it, such as <see cref="Form.Check"/>, or <see langword="null"/>. With <see langword="false"/> the dialog stays open, so the function says
    /// in it what is missing. It does not count for the safe answer: a dialog can always be left.
    /// </summary>
    public Func<bool>? Check { get; init; }

    /// <summary>Gets from where the text of a button here comes.</summary>
    private Func<UIStrings, string>? Word { get; init; }

    /// <summary>Gets whether the text is a word of the framework. It is none after a change of the text of a button here.</summary>
    internal bool HasWord => Word is not null && Word(UIStrings.English) == Text;

    /// <summary>Gets the text for a visual.</summary>
    internal string GetText(Visual visual) => HasWord ? Word!(UIStrings.Of(visual)) : Text;

    /// <summary>Gets whether two buttons have the same values.</summary>
    /// <param name="other">The other one.</param>
    /// <returns>Whether they have. From where the text comes does not count.</returns>
    public bool Equals(DialogButton? other)
        => other is not null && Text == other.Text && IsMain == other.IsMain && IsSafe == other.IsSafe && IsDangerous == other.IsDangerous && CanChoose == other.CanChoose && Check == other.Check;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Text, IsMain, IsSafe, IsDangerous, CanChoose, Check);

    internal ButtonKind Kind => IsDangerous ? ButtonKind.Danger : IsMain ? ButtonKind.Primary : ButtonKind.Normal;
}
