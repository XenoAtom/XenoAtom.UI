// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Writes into the console of the process that has started this one. A program with <c>OutputType</c> <c>WinExe</c> has no console on Windows, so its texts would be lost.
/// </summary>
/// <remarks>
/// The program belongs to the console only while it writes. Otherwise Ctrl+C there, or closing the terminal, would always end the application with it. In the moment of a write it still does.
/// </remarks>
[SupportedOSPlatform("windows")]
internal sealed partial class ParentConsole : TextWriter
{
    private const int InputHandle = -10;
    private const int OutputHandle = -11;
    private const int ErrorHandle = -12;
    private const uint AnyParent = uint.MaxValue;
    private const uint ReadAndWrite = 0xC0000000;
    private const uint ShareAll = 3;
    private const uint OpenExisting = 3;

    // The console refuses texts that are much longer than this.
    private const int MaxLength = 8192;

    private static readonly Lock s_lock = new();
    private static bool s_isUsed;
    private static bool s_hasWritten;

    private readonly int _name;

    private ParentConsole(int name) : base(null) => (_name, CoreNewLine) = (name, ['\r', '\n']);

    /// <inheritdoc/>
    public override Encoding Encoding => Encoding.Unicode;

    /// <summary>Gives <see cref="Console.Out"/> and <see cref="Console.Error"/> this console where nobody reads them yet.</summary>
    public static void Use()
    {
        // A program with a console of its own writes there.
        if (GetConsoleCP() != 0 || Interlocked.Exchange(ref s_isUsed, true))
        {
            return;
        }

        if (!IsFileOrPipe(OutputHandle))
        {
            Console.SetOut(Synchronized(new ParentConsole(OutputHandle)));
        }

        if (!IsFileOrPipe(ErrorHandle))
        {
            Console.SetError(Synchronized(new ParentConsole(ErrorHandle)));

            // .NET writes it to the handle of the process, which leads nowhere.
            AppDomain.CurrentDomain.UnhandledException += static (_, e) => Console.Error.WriteLine($"Unhandled exception. {e.ExceptionObject}");
        }
    }

    /// <inheritdoc/>
    public override void Write(char value) => Write([value]);

    /// <inheritdoc/>
    public override void Write(string? value) => Write(value.AsSpan());

    /// <inheritdoc/>
    public override void Write(char[] buffer, int index, int count) => Write(buffer.AsSpan(index, count));

    /// <inheritdoc/>
    public override void WriteLine(string? value) => Write($"{value}\r\n".AsSpan());

    /// <inheritdoc/>
    public override void Write(ReadOnlySpan<char> buffer)
    {
        if (buffer.IsEmpty)
        {
            return;
        }

        lock (s_lock)
        {
            // Attaching replaces the handles of the process, and they lead nowhere after it. A process that starts later would get them.
            var (input, output, error) = (GetStdHandle(InputHandle), GetStdHandle(OutputHandle), GetStdHandle(ErrorHandle));
            if (!AttachConsole(AnyParent))
            {
                // The one that has started this process is gone, or has no console.
                return;
            }

            try
            {
                var own = _name == OutputHandle ? output : error;
                if (IsNull(own))
                {
                    return;
                }

                var screen = CreateFile("CONOUT$", ReadAndWrite, ShareAll, 0, OpenExisting, 0, 0);
                if (screen == -1)
                {
                    return;
                }

                if (!s_hasWritten)
                {
                    // The shell has shown its next prompt already, and the text begins below it.
                    s_hasWritten = true;
                    WriteConsole(screen, "\r\n", 2, out _, 0);
                }

                while (!buffer.IsEmpty)
                {
                    var part = buffer[..Math.Min(buffer.Length, MaxLength)];
                    if (!WriteConsole(screen, part, (uint)part.Length, out var written, 0) || written == 0)
                    {
                        break;
                    }

                    buffer = buffer[(int)written..];
                }

                CloseHandle(screen);
            }
            finally
            {
                FreeConsole();
                SetStdHandle(InputHandle, input);
                SetStdHandle(OutputHandle, output);
                SetStdHandle(ErrorHandle, error);
            }
        }
    }

    /// <summary>Gets whether a handle of the process leads to a file or to another program.</summary>
    private static bool IsFileOrPipe(int name) => GetStdHandle(name) is not (0 or -1) and var handle && GetFileType(handle) is FileType.Disk or FileType.Pipe;

    /// <summary>Gets whether somebody has sent the output to <c>nul</c>. It looks like a console, but has no mode of one.</summary>
    private static bool IsNull(nint handle) => handle is not (0 or -1) && GetFileType(handle) == FileType.Character && !GetConsoleMode(handle, out _);

    private enum FileType : uint
    {
        Disk = 1,
        Character = 2,
        Pipe = 3,
    }

    [LibraryImport("kernel32.dll")]
    private static partial uint GetConsoleCP();

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int name);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetStdHandle(int name, nint handle);

    [LibraryImport("kernel32.dll")]
    private static partial FileType GetFileType(nint handle);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetConsoleMode(nint handle, out uint mode);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(uint process);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FreeConsole();

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateFile(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);

    [LibraryImport("kernel32.dll", EntryPoint = "WriteConsoleW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WriteConsole(nint screen, ReadOnlySpan<char> text, uint length, out uint written, nint reserved);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
