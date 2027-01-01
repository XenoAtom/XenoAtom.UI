// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Finds an item by the first letters of its text. The letters come as text and not as keys: the key of a Russian or a Greek keyboard has the name of a Latin
/// letter, and a Japanese word is made of many keys.
/// </summary>
internal sealed class TypeToFind
{
    // Somebody who looks for the next letter needs less, and after more it is another word.
    private static readonly TimeSpan s_pause = TimeSpan.FromSeconds(1);

    private const int MaxLength = 64;
    private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

    private string _text = "";
    private TimeSpan _time;

    // Whether the window gets texts. Who only has a finger gets no keyboard on the screen for a list.
    private bool _takesText;

    /// <summary>Begins again, for a list that opens.</summary>
    public void Start(Window window) => (_text, _takesText) = ("", !window.IsTouched);

    /// <summary>Gets whether a letter belongs to the ones before it. Then a space does too.</summary>
    public bool IsTyping(TimeSpan time) => _text.Length > 0 && time >= _time && time - _time < s_pause;

    /// <summary>Asks for text, for the visual that has the keyboard.</summary>
    public TextInputRequest? GetRequest(Visual visual) => _takesText ? new TextInputRequest { Area = new RectF64(visual.GetPositionInWindow(), visual.Size) } : null;

    /// <summary>Gets whether a key can write something with these modifiers: AltGr does, and Option on a Mac.</summary>
    public static bool CanWrite(KeyModifiers modifiers, Window window)
        => (modifiers & (KeyModifiers.Control | KeyModifiers.System)) == 0 && ((modifiers & KeyModifiers.Alt) == 0 || window.Application?.KeyboardStyle == KeyboardStyle.Mac);

    /// <summary>Handles a key that does nothing else in the list.</summary>
    /// <returns>The item to go to, or -1.</returns>
    public int OnKey(ref KeyEvent e, Window window, IItemList list, int current)
    {
        if (e.Key is Key.Tab or Key.Escape or Key.Menu or (>= Key.F1 and <= Key.F24) || !CanWrite(e.Modifiers, window))
        {
            // What is behind the list gets no key.
            e.IsHandled = true;
            return -1;
        }

        if (_takesText)
        {
            // A key that is not handled gives its text.
            return -1;
        }

        // There is a keyboard. The text of this key does not come any more, so its name has to do.
        (_takesText, e.IsHandled) = (true, true);
        return e.Key switch
        {
            // The small one, because the capital of a key depends on the language.
            >= Key.A and <= Key.Z => Find(list, current, ((char)('a' + (e.Key - Key.A))).ToString(), e.Time),
            >= Key.D0 and <= Key.D9 => Find(list, current, ((char)('0' + (e.Key - Key.D0))).ToString(), e.Time),
            _ => -1,
        };
    }

    /// <summary>Handles a text.</summary>
    /// <returns>The item to go to, or -1.</returns>
    public int OnText(in TextInputEvent e, IItemList list, int current) => e.Kind == TextInputEventKind.Commit ? Find(list, current, e.Text, e.Time) : -1;

    private int Find(IItemList list, int current, string text, TimeSpan time)
    {
        var isNew = !IsTyping(time);
        if (text.Length == 0 || char.IsControl(text[0]) || (isNew && string.IsNullOrWhiteSpace(text)))
        {
            return -1;
        }

        _time = time;
        if (!isNew && _text.Length + text.Length > MaxLength)
        {
            // Nobody writes so much of a name. But somebody can go on and on with one letter.
            if (!IsRepeated(list, text))
            {
                return -1;
            }

            _text = text;
        }

        _text = isNew ? text : _text + text;

        // With more letters, the item that was found stays when it fits.
        var found = Find(list, isNew ? current + 1 : current, _text);
        return found < 0 && IsRepeated(list, text) ? Find(list, current + 1, text) : found;
    }

    /// <summary>Finds the next item with a text at its start. After the last one comes the first one.</summary>
    private static int Find(IItemList list, int from, string text)
    {
        var (count, compare) = (list.ItemCount, list.Language.CompareInfo);
        from = Math.Max(from, 0);
        for (var i = 0; i < count; i++)
        {
            var index = (int)(((long)from + i) % count);
            if (list.FindHere(index) is var here && here > index)
            {
                i += Math.Min(here, count) - index - 1;
                continue;
            }

            if (compare.IsPrefix(list.GetText(index), text, Options) && list.CanUse(index))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Gets whether it was the same letter again and again. It goes from one item to the next.</summary>
    private bool IsRepeated(IItemList list, string text)
    {
        var compare = list.Language.CompareInfo;
        for (var i = 0; i < _text.Length; i += text.Length)
        {
            if (compare.Compare(_text, i, Math.Min(text.Length, _text.Length - i), text, 0, text.Length, Options) != 0)
            {
                return false;
            }
        }

        return true;
    }
}
