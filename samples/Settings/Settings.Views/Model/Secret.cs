// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Security.Cryptography;

namespace Settings.Model;

/// <summary>The text of a password on its way to a source. It is never a <see langword="string"/>, and is wiped as soon as nobody needs it.</summary>
public sealed class Secret : IDisposable
{
    private readonly char[] _characters;

    /// <summary>Initializes a new instance of the <see cref="Secret"/> class.</summary>
    /// <param name="characters">The text. It is copied into memory that the garbage collector does not move, so no other copy stays.</param>
    public Secret(ReadOnlySpan<char> characters)
    {
        _characters = GC.AllocateUninitializedArray<char>(characters.Length, pinned: true);
        characters.CopyTo(_characters);
    }

    /// <summary>Gets the text. After <see cref="Dispose"/> it is empty.</summary>
    public ReadOnlySpan<char> Characters => IsDisposed ? default : _characters;

    /// <summary>Gets whether the text is wiped.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Wipes the text.</summary>
    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(System.Runtime.InteropServices.MemoryMarshal.AsBytes(_characters.AsSpan()));
        IsDisposed = true;
    }

    /// <summary>Says nothing of the text, so that no log has it by mistake.</summary>
    /// <returns>Bullets.</returns>
    public override string ToString() => "•••";
}
