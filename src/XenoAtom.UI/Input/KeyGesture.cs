// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace XenoAtom.UI.Input;

/// <summary>A key together with modifier keys, such as <c>Ctrl+S</c>.</summary>
/// <remarks>
/// <code>
/// KeyGesture.Primary(Key.S);                        // Ctrl+S, and Command+S on a Mac
/// new KeyGesture(Key.F5);
/// KeyGesture.Primary(Key.K).Then(new(Key.S));       // First Ctrl+K, then S
/// </code>
/// <see cref="Key.Plus"/> also stands for the key with <c>=</c> and <c>+</c> on it, with Shift and without it.
/// </remarks>
public readonly record struct KeyGesture
{
    private const KeyModifiers AllModifiers = KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.System | KeyModifiers.AltGr;

    private readonly KeyModifiers _modifiers;

    /// <summary>Initializes a new instance of the <see cref="KeyGesture"/> struct with a key alone.</summary>
    /// <param name="key">The key, by what is printed on it.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="key"/> is no key.</exception>
    public KeyGesture(Key key) : this(key, KeyModifiers.None)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="KeyGesture"/> struct.</summary>
    /// <param name="key">The key, by what is printed on it.</param>
    /// <param name="modifiers">The modifier keys. <see cref="Primary(Key)"/> is the one of each system for shortcuts.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="key"/> is no key, or <paramref name="modifiers"/> has something else in it.</exception>
    public KeyGesture(Key key, KeyModifiers modifiers) : this(key, modifiers, isPrimary: false)
    {
    }

    private KeyGesture(Key key, KeyModifiers modifiers, bool isPrimary)
    {
        if (key == Key.None || !Enum.IsDefined(key))
        {
            throw new ArgumentOutOfRangeException(nameof(key), key, "A shortcut needs a key.");
        }

        if ((modifiers & ~AllModifiers) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(modifiers), modifiers, "This is no modifier key.");
        }

        (Key, _modifiers, IsPrimary) = (key, modifiers, isPrimary);
    }

    /// <summary>Gets the key, or <see cref="Key.None"/> for the value <see langword="default"/>, which no key is.</summary>
    public Key Key { get; }

    /// <summary>Gets whether it has the main modifier key for shortcuts: Command on a Mac, and Ctrl elsewhere.</summary>
    public bool IsPrimary { get; }

    /// <summary>Makes a shortcut with the main modifier key: Command on a Mac, and Ctrl elsewhere.</summary>
    /// <param name="key">The key, by what is printed on it.</param>
    /// <returns>The shortcut.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="key"/> is no key.</exception>
    public static KeyGesture Primary(Key key) => Primary(key, KeyModifiers.None);

    /// <summary>Makes a shortcut with the main modifier key, which is Command on a Mac and Ctrl elsewhere, and others.</summary>
    /// <param name="key">The key, by what is printed on it.</param>
    /// <param name="modifiers">The other modifier keys.</param>
    /// <returns>The shortcut.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="key"/> is no key, or <paramref name="modifiers"/> has something else in it.</exception>
    public static KeyGesture Primary(Key key, KeyModifiers modifiers) => new(key, modifiers, isPrimary: true);

    /// <summary>Gets the modifier keys.</summary>
    /// <param name="style">The style of the keyboard, see <see cref="Application.KeyboardStyle"/>.</param>
    /// <returns>The modifier keys.</returns>
    public KeyModifiers GetModifiers(KeyboardStyle style) => _modifiers | (!IsPrimary ? KeyModifiers.None : style == KeyboardStyle.Mac ? KeyModifiers.System : KeyModifiers.Control);

    /// <summary>Makes a sequence: first this one, and then another one.</summary>
    /// <param name="next">What comes after it.</param>
    /// <returns>The sequence.</returns>
    /// <exception cref="ArgumentException">One of them has no key.</exception>
    public KeySequence Then(KeyGesture next) => new(this, next);

    /// <summary>Gets the text for people who use Windows. A user sees the one for their system.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => ToString(KeyboardStyle.Windows);

    /// <summary>Gets the text as a system writes it, such as <c>Ctrl+S</c> or <c>⌘S</c>.</summary>
    /// <param name="style">The style of the keyboard, see <see cref="Application.KeyboardStyle"/>.</param>
    /// <returns>The text.</returns>
    public string ToString(KeyboardStyle style) => ToString(style, UIStrings.English);

    /// <summary>Gets the text as a system writes it, with the names of the keys in a language.</summary>
    /// <param name="style">The style of the keyboard, see <see cref="Application.KeyboardStyle"/>.</param>
    /// <param name="strings">What names the keys, see <see cref="UIStrings.GetKeyName"/>.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <see langword="null"/>.</exception>
    public string ToString(KeyboardStyle style, UIStrings strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        var text = new StringBuilder();
        foreach (var name in GetNames(style))
        {
            // A sign or a letter has no name.
            _ = text.Append(text.Length > 0 && style != KeyboardStyle.Mac ? "+" : "").Append(name.Length > 1 ? strings.GetKeyName(name) : name);
        }

        return text.ToString();
    }

    /// <summary>Gets the English names or the signs of all keys, in the order in which the system writes them.</summary>
    internal List<string> GetNames(KeyboardStyle style)
    {
        var names = new List<string>();
        if (Key == Key.None)
        {
            return names;
        }

        var modifiers = GetModifiers(style);
        if (style == KeyboardStyle.Mac)
        {
            // The order of Apple.
            Add(KeyModifiers.Control, "⌃");
            Add(KeyModifiers.Alt, "⌥");
            Add(KeyModifiers.AltGr, "⌥");
            Add(KeyModifiers.Shift, "⇧");
            Add(KeyModifiers.System, "⌘");
        }
        else
        {
            Add(KeyModifiers.System, style == KeyboardStyle.Linux ? "Super" : "Win");
            Add(KeyModifiers.Control, "Ctrl");
            Add(KeyModifiers.Alt, "Alt");
            Add(KeyModifiers.AltGr, "AltGr");
            Add(KeyModifiers.Shift, "Shift");
        }

        names.Add(GetName(Key, style == KeyboardStyle.Mac));
        return names;

        void Add(KeyModifiers modifier, string name)
        {
            if ((modifiers & modifier) != 0)
            {
                names.Add(name);
            }
        }
    }

    /// <summary>Gets what was pressed, without a primary key: the event knows which one it is.</summary>
    internal static KeyGesture? Find(in KeyEvent e)
    {
        var key = e.Key;
        if (key == Key.None)
        {
            // Letters that are not Latin: Ctrl and the key at the place of S saves in Russian too. Digits with a sign on them in French are the same.
            key = e.PhysicalKey switch
            {
                >= PhysicalKey.A and <= PhysicalKey.Z => Key.A + (e.PhysicalKey - PhysicalKey.A),
                >= PhysicalKey.D0 and <= PhysicalKey.D9 => Key.D0 + (e.PhysicalKey - PhysicalKey.D0),
                _ => Key.None,
            };
        }

        return key == Key.None ? null : new KeyGesture(key, e.Modifiers & AllModifiers);
    }

    /// <summary>Gets whether this is what was pressed.</summary>
    internal bool Matches(KeyGesture pressed, KeyboardStyle style)
    {
        var (modifiers, others) = (GetModifiers(style), pressed.GetModifiers(style));
        return Key == pressed.Key ? modifiers == others && Key != Key.None
            : Key == Key.Plus && pressed.Key == Key.Equal && modifiers == (others & ~KeyModifiers.Shift);
    }

    /// <summary>Gets whether one press can mean both, on a system or on another one.</summary>
    internal bool Overlaps(KeyGesture other)
        => Matches(other, KeyboardStyle.Windows) || Matches(other, KeyboardStyle.Mac) || other.Matches(this, KeyboardStyle.Windows) || other.Matches(this, KeyboardStyle.Mac);

    /// <summary>Gets whether the key writes a character, so that it belongs to a field while the user types.</summary>
    internal bool IsText(KeyboardStyle style)
    {
        var writing = KeyModifiers.Shift | KeyModifiers.AltGr | (style == KeyboardStyle.Mac ? KeyModifiers.Alt : KeyModifiers.None);
        return (GetModifiers(style) & ~writing) == 0 && Key is Key.Space or (>= Key.A and <= Key.Z) or (>= Key.D0 and <= Key.D9) or (>= Key.Plus and <= Key.BracketRight);
    }

    private static string GetName(Key key, bool isMac) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        Key.Plus => "+",
        Key.Minus => "-",
        Key.Equal => "=",
        Key.Comma => ",",
        Key.Period => ".",
        Key.Slash => "/",
        Key.Backslash => "\\",
        Key.Semicolon => ";",
        Key.Quote => "'",
        Key.Backquote => "`",
        Key.BracketLeft => "[",
        Key.BracketRight => "]",
        Key.Enter when isMac => "↩",
        Key.Tab when isMac => "⇥",
        Key.Backspace when isMac => "⌫",
        Key.Home when isMac => "↖",
        Key.End when isMac => "↘",
        Key.PageUp when isMac => "⇞",
        Key.PageDown when isMac => "⇟",
        Key.Left when isMac => "←",
        Key.Up when isMac => "↑",
        Key.Right when isMac => "→",
        Key.Down when isMac => "↓",
        Key.Escape => isMac ? "⎋" : "Esc",
        Key.Delete => isMac ? "⌦" : "Del",
        Key.Insert => "Ins",
        Key.PageUp => "PgUp",
        Key.PageDown => "PgDn",
        _ => key.ToString(),
    };
}
