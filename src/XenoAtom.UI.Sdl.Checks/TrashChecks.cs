// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.Versioning;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The trash of the system, only with files and disks that this has made itself.</summary>
internal static class TrashChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("trash", Moves)];

    private static void Moves(CheckOptions options)
    {
        var folder = Directory.CreateTempSubdirectory("xaui-trash-").FullName;
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                MovesOnMacOS(folder);
            }
            else if (OperatingSystem.IsLinux())
            {
                MovesOnLinux(folder);
            }
            else if (OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("CHECK_RECYCLE_BIN") is not null)
            {
                MovesOnWindows(folder);
            }
            else
            {
                throw new CheckSkippedException("With CHECK_RECYCLE_BIN it puts a file into the recycle bin of the user.");
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A disk has a trash of its own, so an image of one keeps this away from the trash of the user.</summary>
    [SupportedOSPlatform("macos")]
    private static void MovesOnMacOS(string folder)
    {
        var (image, disk) = (Path.Combine(folder, "disk.dmg"), Path.Combine(folder, "disk"));
        Execute("hdiutil", "create", "-size", "8m", "-fs", "APFS", "-volname", "xaui-trash", image);
        Execute("hdiutil", "attach", "-nobrowse", "-mountpoint", disk, image);
        try
        {
            var path = Path.Combine(disk, "a é.txt");
            File.WriteAllText(path, "one");
            var place = MacTrash.Move(path);
            CheckRun.IsTrue(!File.Exists(path));
            var there = Path.Combine(disk, ".Trashes", Environment.GetEnvironmentVariable("UID") ?? Execute("id", "-u").Trim(), "a é.txt");
            CheckRun.AreEqual("one", File.ReadAllText(there));
            CheckRun.IsTrue(GetError(() => MacTrash.Move(path)) is IOException { Message.Length: > 10 });
            CheckRun.AreEqual("one", File.ReadAllText(place!));

            // It comes back, and not over another file.
            File.WriteAllText(path, "two");
            CheckRun.IsTrue(GetError(() => MacTrash.Restore(place!, path)) is IOException);
            CheckRun.AreEqual("two", File.ReadAllText(path));
            File.Delete(path);
            MacTrash.Restore(place!, path);
            CheckRun.AreEqual("one", File.ReadAllText(path));
        }
        finally
        {
            Execute("hdiutil", "detach", "-force", disk);
        }
    }

    [SupportedOSPlatform("linux")]
    private static void MovesOnLinux(string folder)
    {
        var trash = new FolderTrash { Home = Path.Combine(folder, "Trash") };
        var path = Path.Combine(folder, "a.txt");
        File.WriteAllText(path, "one");
        trash.Move(path);
        CheckRun.IsTrue(!File.Exists(path));
        CheckRun.AreEqual("one", File.ReadAllText(Path.Combine(trash.Home, "files", "a.txt")));

        // This disk is in the memory.
        const string Disk = "/dev/shm";
        var own = Path.Combine(Disk, $".Trash-{Execute("id", "-u").Trim()}");
        if (!Directory.Exists(Disk) || Directory.Exists(own))
        {
            throw new CheckSkippedException($"There is no other disk, or {own} belongs to somebody.");
        }

        var other = Directory.CreateDirectory(Path.Combine(Disk, $"xaui-trash-{Environment.ProcessId}")).FullName;
        try
        {
            path = Path.Combine(other, "b é.txt");
            File.WriteAllText(path, "two");
            var place = trash.Move(path);
            CheckRun.IsTrue(!File.Exists(path));
            CheckRun.AreEqual("two", File.ReadAllText(Path.Combine(own, "files", "b é.txt")));
            CheckRun.IsTrue(File.ReadAllText(Path.Combine(own, "info", "b é.txt.trashinfo")).Contains($"\nPath={Path.GetFileName(other)}/b%20%C3%A9.txt\n", StringComparison.Ordinal));
            CheckRun.AreEqual(1, Directory.GetFileSystemEntries(Path.Combine(trash.Home, "info")).Length);

            FolderTrash.Restore(place, path);
            CheckRun.AreEqual("two", File.ReadAllText(path));
            CheckRun.AreEqual(0, Directory.GetFileSystemEntries(Path.Combine(own, "info")).Length);

            // Nobody can make a trash there, so the file stays.
            Directory.Delete(own, recursive: true);
            File.WriteAllText(own, "");
            File.WriteAllText(path, "three");
            CheckRun.IsTrue(GetError(() => trash.Move(path)) is IOException);
            CheckRun.AreEqual("three", File.ReadAllText(path));
            File.Delete(own);
        }
        finally
        {
            Directory.Delete(other, recursive: true);
            if (Directory.Exists(own))
            {
                Directory.Delete(own, recursive: true);
            }
        }
    }

    /// <summary>It goes into the recycle bin of the user, which is the only one. So this runs only where somebody asks for it.</summary>
    [SupportedOSPlatform("windows")]
    private static void MovesOnWindows(string folder)
    {
        var path = Path.Combine(folder, "a é.txt");
        File.WriteAllText(path, "one");
        WindowsTrash.Move(path);
        CheckRun.IsTrue(!File.Exists(path));
        CheckRun.IsTrue(GetError(() => WindowsTrash.Move(path)) is FileNotFoundException);
    }

    private static Exception? GetError(Action act)
    {
        try
        {
            act();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static string Execute(string program, params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true })!;
        var text = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        CheckRun.AreEqual(0, process.ExitCode, program);
        return text;
    }
}
