// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Files.Model;
using Microsoft.Win32.SafeHandles;

namespace Files.Sources;

/// <summary>What the system knows of a file and .NET does not tell: its number, and whether it is a pipe or a device.</summary>
internal static unsafe partial class NativeFiles
{
    // The kinds in the mode of a file.
    private const int KindMask = 0xF000;
    private const int IsFolder = 0x4000;
    private const int IsFile = 0x8000;
    private const int IsLink = 0xA000;
    private const int AnyoneWrites = 0x92;

    private const int NoSuchFile = 2;
    private const int NoFolderInPath = 20;

    /// <summary>Looks at a path, and not through a link at its end.</summary>
    public static EntryStamp? Look(string path)
        => OperatingSystem.IsWindows() ? LookOnWindows(path) : OperatingSystem.IsMacOS() ? LookOnMac(path) : OperatingSystem.IsLinux() ? LookOnLinux(path) : throw new PlatformNotSupportedException();

    /// <summary>Makes the exception for an error of the system.</summary>
    internal static Exception CreateError(int error, string path)
    {
        const int NotAllowed = 1;
        const int NoAccess = 13;
        var text = $"{Marshal.GetPInvokeErrorMessage(error)}: {Path.GetFileName(path)}";
        return !OperatingSystem.IsWindows() && error is NotAllowed or NoAccess ? new UnauthorizedAccessException(text) : new IOException(text);
    }

    private static EntryStamp? CheckMissing(string path) => Marshal.GetLastPInvokeError() is NoSuchFile or NoFolderInPath ? null : throw CreateError(Marshal.GetLastPInvokeError(), path);

    private static FileKind GetKind(int mode) => (mode & KindMask) switch { IsFolder => FileKind.Folder, IsFile => FileKind.File, IsLink => FileKind.Link, _ => FileKind.Other };

    private static FileMarks GetMarks(string path, int mode) => (Path.GetFileName(path.AsSpan()).StartsWith('.') ? FileMarks.Hidden : 0) | ((mode & AnyoneWrites) == 0 ? FileMarks.ReadOnly : 0);

    private static DateTime GetDate(long seconds, long nanoseconds) => DateTime.UnixEpoch.AddTicks((seconds * TimeSpan.TicksPerSecond) + (nanoseconds / 100));

    [SupportedOSPlatform("macos")]
    private static EntryStamp? LookOnMac(string path)
    {
        const uint HiddenFlag = 0x8000;
        const uint DatalessFlag = 0x40000000;

        MacStat stat;
        if ((RuntimeInformation.ProcessArchitecture == Architecture.X64 ? lstat64(path, &stat) : lstat(path, &stat)) != 0)
        {
            return CheckMissing(path);
        }

        var marks = GetMarks(path, stat.Mode) | ((stat.Flags & HiddenFlag) != 0 ? FileMarks.Hidden : 0) | ((stat.Flags & DatalessFlag) != 0 ? FileMarks.Remote : 0);
        var kind = GetKind(stat.Mode);
        return new EntryStamp(GetNumber(stat), kind, kind == FileKind.Folder ? 0 : stat.Size, GetDate(stat.ModifiedSeconds, stat.ModifiedNanoseconds), marks, GetDate(stat.CreatedSeconds, stat.CreatedNanoseconds));
    }

    /// <summary>Gets the number of a file that is open.</summary>
    [SupportedOSPlatform("macos")]
    private static FileNumber? LookOnMac(int file)
    {
        MacStat stat;
        return (RuntimeInformation.ProcessArchitecture == Architecture.X64 ? fstat64(file, &stat) : fstat(file, &stat)) == 0 ? GetNumber(stat) : null;
    }

    private static FileNumber GetNumber(in MacStat stat)
    {
        // On exFAT and FAT an empty file has no place that could give it a number, so the system makes one up, and another one each time.
        const ulong FirstMadeUp = 1UL << 63;
        return new FileNumber((uint)stat.Device, stat.Number >= FirstMadeUp ? 0 : stat.Number);
    }

    private static FileNumber GetNumber(in LinuxStat stat) => new(((ulong)stat.DeviceMajor << 32) | stat.DeviceMinor, stat.Number);

    /// <summary>Gets the number of a file that is open.</summary>
    [SupportedOSPlatform("linux")]
    private static FileNumber? LookOnLinux(SafeFileHandle file)
    {
        const int TheFileItself = 0x1000;
        const uint Number = 0x100;
        LinuxStat stat;
        return statx((int)file.DangerousGetHandle(), "", TheFileItself, Number, &stat) == 0 ? GetNumber(stat) : null;
    }

    [SupportedOSPlatform("linux")]
    private static EntryStamp? LookOnLinux(string path)
    {
        const int ThisFolder = -100;
        const int DoesNotFollow = 0x100;
        const uint BasicParts = 0x7ff;
        const uint Birth = 0x800;
        LinuxStat stat;
        if (statx(ThisFolder, path, DoesNotFollow, BasicParts | Birth, &stat) != 0)
        {
            return CheckMissing(path);
        }

        var kind = GetKind(stat.Mode);
        return new EntryStamp(GetNumber(stat), kind, kind == FileKind.Folder ? 0 : (long)stat.Size, GetDate(stat.ModifiedSeconds, stat.ModifiedNanoseconds), GetMarks(path, stat.Mode), (stat.Mask & Birth) != 0 ? GetDate(stat.CreatedSeconds, stat.CreatedNanoseconds) : default);
    }

    [SupportedOSPlatform("windows")]
    private static EntryStamp? LookOnWindows(string path)
    {
        const uint ReadsMarks = 0x80;
        const uint OpensLinkItself = 0x00200000;
        const uint OpensFolders = 0x02000000;
        const int NoSuchPath = 3;
        using var handle = CreateFileW(GetLongPath(path), ReadsMarks, FileShare.ReadWrite | FileShare.Delete, 0, FileMode.Open, OpensLinkItself | OpensFolders, 0);
        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            return error is NoSuchFile or NoSuchPath ? null : throw CreateError(error, path);
        }

        var number = GetNumberOnWindows(handle) ?? throw CreateError(Marshal.GetLastPInvokeError(), path);

        // NTFS counts in the number how often it was used, so it gives none twice. The day on which a file was made says less there: a file gets the one of another that had its name a moment before.
        var attributes = File.GetAttributes(handle);
        var kind = ComputerFiles.GetKind(attributes, (attributes & FileAttributes.Directory) != 0);
        return new EntryStamp(number, kind is FileKind.FolderLink ? FileKind.Link : kind, kind == FileKind.File ? RandomAccess.GetLength(handle) : 0, File.GetLastWriteTimeUtc(handle), ComputerFiles.GetMarks(attributes));
    }

    /// <summary>Gets the number of a file that is open.</summary>
    [SupportedOSPlatform("windows")]
    private static FileNumber? GetNumberOnWindows(SafeFileHandle handle)
    {
        const int FileIdInfo = 18;
        WindowsId id;
        if (GetFileInformationByHandleEx(handle, FileIdInfo, &id, (uint)sizeof(WindowsId)) != 0)
        {
            return new FileNumber(id.Disk, id.File);
        }

        // Some disks, such as those of the network, know only the older number.
        WindowsOldId old;
        return GetFileInformationByHandle(handle, &old) != 0 ? new FileNumber(old.Disk, ((ulong)old.FileHigh << 32) | old.FileLow) : null;
    }

    /// <summary>Without this, the functions of Windows take at most 260 letters.</summary>
    [SupportedOSPlatform("windows")]
    internal static string GetLongPath(string path) => path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path : path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC" + path[1..] : @"\\?\" + path;

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int lstat(string path, MacStat* stat);

    // A Mac with an Intel processor has an older function with the short name, whose numbers have 32 bits.
    [LibraryImport("libc", EntryPoint = "lstat$INODE64", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int lstat64(string path, MacStat* stat);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int fstat(int file, MacStat* stat);

    [LibraryImport("libc", EntryPoint = "fstat$INODE64", SetLastError = true)]
    private static partial int fstat64(int file, MacStat* stat);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int statx(int folder, string path, int flags, uint mask, LinuxStat* stat);

    [LibraryImport("kernel32", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(string path, uint access, FileShare share, nint security, FileMode mode, uint flags, nint template);

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial int GetFileInformationByHandleEx(SafeFileHandle file, int kind, void* information, uint size);

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial int GetFileInformationByHandle(SafeFileHandle file, WindowsOldId* information);

    [StructLayout(LayoutKind.Explicit, Size = 144)]
    private struct MacStat
    {
        [FieldOffset(0)]
        public int Device;

        [FieldOffset(4)]
        public ushort Mode;

        [FieldOffset(8)]
        public ulong Number;

        [FieldOffset(48)]
        public long ModifiedSeconds;

        [FieldOffset(56)]
        public long ModifiedNanoseconds;

        [FieldOffset(80)]
        public long CreatedSeconds;

        [FieldOffset(88)]
        public long CreatedNanoseconds;

        [FieldOffset(96)]
        public long Size;

        [FieldOffset(116)]
        public uint Flags;
    }

    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct LinuxStat
    {
        [FieldOffset(0)]
        public uint Mask;

        [FieldOffset(28)]
        public ushort Mode;

        [FieldOffset(32)]
        public ulong Number;

        [FieldOffset(40)]
        public ulong Size;

        [FieldOffset(80)]
        public long CreatedSeconds;

        [FieldOffset(88)]
        public uint CreatedNanoseconds;

        [FieldOffset(112)]
        public long ModifiedSeconds;

        [FieldOffset(120)]
        public uint ModifiedNanoseconds;

        [FieldOffset(136)]
        public uint DeviceMajor;

        [FieldOffset(140)]
        public uint DeviceMinor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowsId
    {
        public ulong Disk;
        public UInt128Parts File;
    }

    [StructLayout(LayoutKind.Explicit, Size = 52)]
    private struct WindowsOldId
    {
        [FieldOffset(28)]
        public uint Disk;

        [FieldOffset(44)]
        public uint FileHigh;

        [FieldOffset(48)]
        public uint FileLow;
    }

    /// <summary>16 bytes that stand at a multiple of 8, and not of 16.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct UInt128Parts
    {
        public ulong Low;
        public ulong High;

        public static implicit operator UInt128(UInt128Parts parts) => new(parts.High, parts.Low);
    }
}
