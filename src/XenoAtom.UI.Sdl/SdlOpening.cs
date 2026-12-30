// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>What the system opens with the application. Only macOS tells it, with one event for each file, which SDL gives as a drop on no window.</summary>
internal sealed class SdlOpening
{
    private readonly List<string> _arguments = [];

    /// <summary>Handles an event of a drop that has no window.</summary>
    public unsafe void Handle(in SDL_DropEvent e)
    {
        if (e.type == SDL_EventType.SDL_EVENT_DROP_FILE && Marshal.PtrToStringUTF8((nint)e.data) is { Length: > 0 } text)
        {
            _arguments.Add(text);
        }
    }

    /// <summary>Tells what has come since the last call. Several files that the user opens together are one request.</summary>
    public void Tell(IPlatformSink sink)
    {
        if (_arguments.Count > 0)
        {
            var request = CreateRequest(_arguments, folder: null, token: null);
            _arguments.Clear();
            sink.Activated(request);
        }
    }

    /// <summary>Makes a request of the texts of a command line.</summary>
    /// <param name="arguments">The texts.</param>
    /// <param name="folder">The folder in which the command was given, or <see langword="null"/>.</param>
    /// <param name="token">What allows a window to come to the front, or <see langword="null"/>.</param>
    public static ActivationRequest CreateRequest(IReadOnlyList<string> arguments, string? folder, string? token)
    {
        var files = new List<FileGrant>();
        foreach (var argument in arguments)
        {
            // A name in the folder can begin with a hyphen, but programs read this as an option. It takes ./ before it.
            if (argument.Length > 0 && argument[0] != '-' && GetPath(argument, folder) is { } path && Path.Exists(path))
            {
                files.Add(new FileGrant(path));
            }
        }

        return new ActivationRequest { Files = files.Count > 0 ? new FileList(files) : FileList.Empty, Arguments = [.. arguments], Folder = folder, Token = token };
    }

    private static string? GetPath(string argument, string? folder)
    {
        try
        {
            return folder is not null ? Path.GetFullPath(argument, folder) : Path.IsPathFullyQualified(argument) ? argument : null;
        }
        catch (ArgumentException)
        {
            // It has a character that no path has.
            return null;
        }
    }
}
