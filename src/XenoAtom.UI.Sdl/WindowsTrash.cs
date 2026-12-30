// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace XenoAtom.UI.Sdl;

/// <summary>The recycle bin of Windows.</summary>
/// <remarks>
/// <c>IFileOperation</c> is newer, but Wine cannot delete with it, so nobody could try it here. This older function also asks the user before it destroys what the bin cannot take, such as a
/// file of the network.
/// </remarks>
internal static unsafe partial class WindowsTrash
{
    private const uint Delete = 3;
    private const ushort Silent = 0x4, NoConfirmation = 0x10, AllowUndo = 0x40, NoErrorUI = 0x400, NoConnectedElements = 0x2000, WantNukeWarning = 0x4000;

    /// <summary>Moves a file or a folder.</summary>
    /// <exception cref="IOException">Windows does not move it, or the user has said no.</exception>
    /// <exception cref="PlatformNotSupportedException">The process has 32 bits.</exception>
    [SupportedOSPlatform("windows")]
    public static void Move(string path)
    {
        if (nint.Size != 8)
        {
            throw new PlatformNotSupportedException("The structure has another layout in a process with 32 bits.");
        }

        if (!Path.Exists(path))
        {
            throw new FileNotFoundException($"{path} is not there.", path);
        }

        // It takes a list of paths, and an empty one ends it.
        fixed (char* from = path + "\0")
        {
            var operation = new FileOperation { Function = Delete, From = from, Flags = AllowUndo | WantNukeWarning | NoConfirmation | Silent | NoErrorUI | NoConnectedElements };
            var error = SHFileOperationW(ref operation);
            if (error != 0 || operation.IsAborted != 0)
            {
                throw new IOException(error == 0 ? $"{path} was not moved into the recycle bin." : $"Windows does not move {path} into the recycle bin: error 0x{error:X}.");
            }
        }
    }

    [LibraryImport("shell32.dll")]
    private static partial int SHFileOperationW(ref FileOperation operation);

    /// <summary>SHFILEOPSTRUCTW in a process with 64 bits.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FileOperation
    {
        public nint Window;
        public uint Function;
        public char* From;
        public char* To;
        public ushort Flags;
        public int IsAborted;
        public nint NameMappings;
        public char* Title;
    }
}
