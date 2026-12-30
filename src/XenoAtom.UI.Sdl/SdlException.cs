// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.


namespace XenoAtom.UI.Sdl;

/// <summary>SDL, or the system below it, has failed.</summary>
public sealed class SdlException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="SdlException"/> class.</summary>
    /// <param name="message">What SDL says.</param>
    public SdlException(string message) : base(message)
    {
    }

    internal static void Check(bool isSuccess)
    {
        if (!isSuccess)
        {
            throw new SdlException(SDL_GetError() ?? "");
        }
    }

    /// <summary>Checks a handle or a pointer, which is 0 after a failure.</summary>
    internal static T Check<T>(T value) where T : unmanaged, IEquatable<T> => !value.Equals(default) ? value : throw new SdlException(SDL_GetError() ?? "");
}
