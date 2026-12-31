// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Editor.Model;

/// <summary>Files and folders of the app that no other user of the computer can read.</summary>
internal static class OwnFiles
{
    /// <summary>The ending of a file that is not whole yet.</summary>
    public const string NewEnding = ".part";

    private const UnixFileMode OwnFolder = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const UnixFileMode OwnFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    /// <summary>Makes a folder that only the user can open, also when it is there already.</summary>
    public static void CreateFolder(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            // The folder for settings of a user is closed to others, and all in it has the same rights.
            Directory.CreateDirectory(path);
            return;
        }

        Directory.CreateDirectory(path, OwnFolder);
        if (File.GetUnixFileMode(path) != OwnFolder)
        {
            File.SetUnixFileMode(path, OwnFolder);
        }
    }

    /// <summary>Opens a file that nobody else can open meanwhile. A new one belongs to the user alone.</summary>
    public static FileStream Open(string path, FileMode mode)
    {
        var options = new FileStreamOptions { Mode = mode, Access = FileAccess.ReadWrite, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = OwnFile;
        }

        return new FileStream(path, options);
    }

    /// <summary>Gives a file a new content. The old one is there until the new one is whole and on the disk.</summary>
    public static void Replace<TState>(string path, TState state, Action<Stream, TState> write)
    {
        CreateFolder(Path.GetDirectoryName(path)!);
        var part = path + NewEnding;
        try
        {
            // One of before can have other rights.
            File.Delete(part);
            using (var stream = Open(part, FileMode.CreateNew))
            {
                write(stream, state);
                stream.Flush(flushToDisk: true);
            }

            File.Move(part, path, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(part);
            }
            catch (Exception exception) when (DiskThread.IsFromDisk(exception))
            {
                // The first error says more.
            }

            throw;
        }
    }
}
