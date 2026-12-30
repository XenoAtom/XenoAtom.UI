// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Security.Cryptography;

namespace XenoAtom.UI.Text;

/// <summary>
/// The text of a password. It is never a string, and each memory that it leaves is wiped. The garbage collector does not move the array, so it leaves no copy
/// behind. There is no undo, because this would keep what somebody has deleted.
/// </summary>
internal sealed class SecretText : EditorText
{
    private char[] _characters = [];
    private int _length;

    public override int Length => _length;

    /// <summary>Gets the characters. Nobody may keep them.</summary>
    public ReadOnlySpan<char> Characters => _characters.AsSpan(0, _length);

    public override void CopyTo(int start, Span<char> destination)
    {
        VerifyRange(start, destination.Length);
        Characters.Slice(start, destination.Length).CopyTo(destination);
    }

    public override void Replace(int start, int length, ReadOnlySpan<char> text, EditKind kind, EditorSelection before, EditorSelection after, TimeSpan time)
        => Replace(start, length, text);

    public void Replace(int start, int length, ReadOnlySpan<char> text)
    {
        VerifyRange(start, length);
        if (length == 0 && text.IsEmpty)
        {
            return;
        }

        var (rest, newLength) = (_length - start - length, checked(_length - length + text.Length));
        var target = _characters;
        if (target.Length < newLength)
        {
            target = GC.AllocateUninitializedArray<char>(Math.Max(64, newLength * 2), pinned: true);
            target.AsSpan().Clear();
            _characters.AsSpan(0, start).CopyTo(target);
        }

        _characters.AsSpan(start + length, rest).CopyTo(target.AsSpan(start + text.Length));
        text.CopyTo(target.AsSpan(start));
        if (!ReferenceEquals(target, _characters))
        {
            Wipe(_characters);
            _characters = target;
        }
        else if (newLength < _length)
        {
            Wipe(target.AsSpan(newLength, _length - newLength));
        }

        _length = newLength;
        Version++;
    }

    public override void Load(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Load(text.AsSpan());
    }

    /// <summary>Replaces the whole text.</summary>
    public void Load(ReadOnlySpan<char> text) => Replace(0, _length, text);

    /// <summary>A control that nobody cares for any more has not wiped it.</summary>
    ~SecretText() => Wipe(_characters);

    /// <summary>Tells nothing.</summary>
    public override string ToString() => nameof(SecretText);

    /// <summary>What is told in the place of a message that quotes a secret.</summary>
    internal const string Hidden = "•••";

    /// <summary>
    /// Hides a message that quotes a secret, such as an error of the app. All of it goes: with only the quote hidden, the words around it would tell the secret,
    /// which is a single letter while somebody begins to type.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="secret">The secret.</param>
    internal static string? HideQuote(string? message, ReadOnlySpan<char> secret)
        => message is not null && IsQuotedIn(message, secret) ? Hidden : message;

    /// <summary>Gets whether a message has a secret in it.</summary>
    internal static bool IsQuotedIn(string message, ReadOnlySpan<char> secret) => !secret.IsEmpty && message.AsSpan().Contains(secret, StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets whether a secret is in a message with no letter or digit beside it.</summary>
    internal static bool IsWordOf(ReadOnlySpan<char> message, ReadOnlySpan<char> secret)
    {
        for (var start = 0; message[start..].IndexOf(secret, StringComparison.OrdinalIgnoreCase) is >= 0 and var index; start += index + 1)
        {
            var (first, end) = (start + index, start + index + secret.Length);
            if ((first == 0 || !char.IsLetterOrDigit(message[first - 1])) && (end == message.Length || !char.IsLetterOrDigit(message[end])))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Clears memory in a way that the compiler does not leave out.</summary>
    internal static void Wipe(Span<char> characters) => CryptographicOperations.ZeroMemory(System.Runtime.InteropServices.MemoryMarshal.AsBytes(characters));
}
