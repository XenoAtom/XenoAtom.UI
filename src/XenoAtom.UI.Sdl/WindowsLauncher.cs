// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace XenoAtom.UI.Sdl;

/// <summary>Opens a link on Windows, and shows a file in the Explorer. SDL would do it on the window thread, where no window shows a frame until the other program has started.</summary>
internal static unsafe partial class WindowsLauncher
{
    // The thread has no loop for messages and ends right after the call. Windows shows no error of its own, because the application tells the user.
    private const uint NoAsync = 0x100, NoUI = 0x400;
    private const int ShowNormal = 1;

    /// <summary>Opens a link on a thread of its own, because some extensions of the shell need one with a single-threaded apartment.</summary>
    /// <returns>Whether Windows has found an application for it.</returns>
    [SupportedOSPlatform("windows")]
    public static Task<bool> OpenAsync(string link) => RunAsync(() => Open(link));

    /// <summary>Shows a file in its folder.</summary>
    /// <returns>Whether the Explorer shows it.</returns>
    [SupportedOSPlatform("windows")]
    public static Task<bool> ShowInFolderAsync(string path) => RunAsync(() => ShowInFolder(path));

    [SupportedOSPlatform("windows")]
    private static Task<bool> RunAsync(Func<bool> work)
    {
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                answer.SetResult(work());
            }
            catch (Exception exception)
            {
                answer.SetException(exception);
            }
        })
        {
            IsBackground = true,
            Name = "Link",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return answer.Task;
    }

    private static bool Open(string link)
    {
        fixed (char* file = link, verb = "open")
        {
            var info = new ExecuteInfo { Size = (uint)sizeof(ExecuteInfo), Mask = NoAsync | NoUI, Verb = verb, File = file, Show = ShowNormal };
            return ShellExecuteExW(ref info) != 0;
        }
    }

    private static bool ShowInFolder(string path)
    {
        var item = ILCreateFromPathW(path);
        if (item == 0)
        {
            return false;
        }

        try
        {
            // Without a list of files, the path itself is what it selects in its folder.
            return SHOpenFolderAndSelectItems(item, 0, 0, 0) >= 0;
        }
        finally
        {
            ILFree(item);
        }
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint ILCreateFromPathW(string path);

    [LibraryImport("shell32.dll")]
    private static partial void ILFree(nint item);

    [LibraryImport("shell32.dll")]
    private static partial int SHOpenFolderAndSelectItems(nint folder, uint count, nint items, uint flags);

    [LibraryImport("shell32.dll")]
    private static partial int ShellExecuteExW(ref ExecuteInfo info);

    /// <summary>SHELLEXECUTEINFOW. Windows packs it in a process with 32 bits, where it has no gaps anyway.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct ExecuteInfo
    {
        public uint Size;
        public uint Mask;
        public nint Window;
        public char* Verb;
        public char* File;
        public char* Parameters;
        public char* Directory;
        public int Show;
        public nint Instance;
        public nint IdList;
        public char* Class;
        public nint ClassKey;
        public uint HotKey;
        public nint IconOrMonitor;
        public nint Process;
    }
}
