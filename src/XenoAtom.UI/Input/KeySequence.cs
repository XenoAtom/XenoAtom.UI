// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>The keys of a <see cref="Command"/>: one shortcut such as <c>Ctrl+S</c>, or two after each other such as <c>Ctrl+K, S</c>.</summary>
public readonly record struct KeySequence
{
    /// <summary>Initializes a new instance of the <see cref="KeySequence"/> struct with one shortcut.</summary>
    /// <param name="first">The shortcut.</param>
    public KeySequence(KeyGesture first) => First = first;

    /// <summary>Initializes a new instance of the <see cref="KeySequence"/> struct with two shortcuts.</summary>
    /// <param name="first">What comes first.</param>
    /// <param name="second">What comes then.</param>
    /// <exception cref="ArgumentException">One of them has no key.</exception>
    public KeySequence(KeyGesture first, KeyGesture second)
    {
        if (first.Key == Key.None || second.Key == Key.None)
        {
            throw new ArgumentException("Both need a key.");
        }

        (First, Second) = (first, second);
    }

    /// <summary>Gets the first shortcut.</summary>
    public KeyGesture First { get; }

    /// <summary>Gets the second shortcut, or <see langword="null"/>.</summary>
    public KeyGesture? Second { get; }

    /// <summary>Gets whether there is no key.</summary>
    public bool IsEmpty => First.Key == Key.None;

    /// <summary>Makes a sequence with one shortcut.</summary>
    /// <param name="gesture">The shortcut.</param>
    public static implicit operator KeySequence(KeyGesture gesture) => new(gesture);

    /// <summary>Gets the text for people who use Windows. A user sees the one for their system.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => ToString(KeyboardStyle.Windows);

    /// <summary>Gets the text as a system writes it, such as <c>Ctrl+K, S</c> or <c>⌘K S</c>.</summary>
    /// <param name="style">The style of the keyboard, see <see cref="Application.KeyboardStyle"/>.</param>
    /// <returns>The text, which is empty without a key.</returns>
    public string ToString(KeyboardStyle style) => ToString(style, UIStrings.English);

    /// <summary>Gets the text as a system writes it, with the names of the keys in a language.</summary>
    /// <param name="style">The style of the keyboard, see <see cref="Application.KeyboardStyle"/>.</param>
    /// <param name="strings">What names the keys, see <see cref="UIStrings.GetKeyName"/>.</param>
    /// <returns>The text, which is empty without a key.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <see langword="null"/>.</exception>
    public string ToString(KeyboardStyle style, UIStrings strings)
    {
        var first = First.ToString(style, strings);
        return Second is { } second ? $"{first}{(style == KeyboardStyle.Mac ? " " : ", ")}{second.ToString(style, strings)}" : first;
    }

    /// <summary>Gets whether the same keys can mean both, or can begin the one and be the other one, on one of the systems.</summary>
    internal bool Overlaps(KeySequence other) => Overlaps(other, KeyboardStyle.Windows) || Overlaps(other, KeyboardStyle.Mac);

    private bool Overlaps(KeySequence other, KeyboardStyle style)
        => First.Overlaps(other.First, style) && (Second is not { } second || other.Second is not { } otherSecond || second.Overlaps(otherSecond, style));
}
