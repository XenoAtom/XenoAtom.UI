// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The sizes and places of the windows that have a key, in a file in the settings folder of the application. The application never learns them. An error of the
/// disk is ignored: the window opens as if it was the first time.
/// </summary>
/// <remarks>One line is one window: its key, the place in the coordinates of SDL, the size in units, and whether it was maximized.</remarks>
internal sealed class SdlPlacements(string? folder)
{
    private const string FileName = "windows.txt";

    // Somebody who changes names all the time must not fill the disk.
    private const int MaxCount = 200;

    // Another instance needs some milliseconds to write. One that hangs must not keep this one from closing.
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(1);

    private List<(string Key, SdlPlacement Placement)>? _all;

    /// <summary>Gets where a window was closed last, or <see langword="null"/>.</summary>
    public SdlPlacement? Find(string key)
    {
        if (_all is null)
        {
            try
            {
                // On Windows, an instance that reads the file would keep another one from replacing it.
                using var gate = folder is not null && Path.Combine(folder, FileName) is var path && File.Exists(path) ? TakeLock($"{path}.lock") : null;
                _all = Load();
            }
            catch (Exception exception) when (IsOfDisk(exception))
            {
                return null;
            }
        }

        foreach (var (other, placement) in _all)
        {
            if (other == key)
            {
                return placement;
            }
        }

        return null;
    }

    /// <summary>Remembers where a window is, and writes the file.</summary>
    public void Keep(string key, SdlPlacement placement)
    {
        if (folder is null)
        {
            return;
        }

        var path = Path.Combine(folder, FileName);
        var temporary = $"{path}.{Environment.ProcessId}.tmp";
        try
        {
            Directory.CreateDirectory(folder);
            using var gate = TakeLock($"{path}.lock");

            // Another instance of the application can have written the file meanwhile, and its windows count too.
            _all = Load();
            if (Find(key) == placement)
            {
                return;
            }

            _all.RemoveAll(item => item.Key == key);
            _all.Add((key, placement));
            if (_all.Count > MaxCount)
            {
                _all.RemoveRange(0, _all.Count - MaxCount);
            }

            try
            {
                File.WriteAllLines(temporary, _all.ConvertAll(static item => Format(item.Key, item.Placement)));
                File.Move(temporary, path, overwrite: true);
            }
            finally
            {
                // It is there only after an error.
                File.Delete(temporary);
            }
        }
        catch (Exception exception) when (IsOfDisk(exception))
        {
        }
    }

    internal static string Format(string key, SdlPlacement placement)
        => string.Create(CultureInfo.InvariantCulture, $"{Uri.EscapeDataString(key)} {placement.X} {placement.Y} {placement.Size.Width:R} {placement.Size.Height:R} {(placement.IsMaximized ? 1 : 0)}");

    /// <summary>Reads a line, or nothing when somebody has changed it to something else.</summary>
    internal static (string Key, SdlPlacement Placement)? Parse(string line)
    {
        var parts = line.Split(' ');
        const NumberStyles style = NumberStyles.Float;
        var culture = CultureInfo.InvariantCulture;
        if (parts.Length != 6
            || !int.TryParse(parts[1], NumberStyles.Integer, culture, out var x) || !int.TryParse(parts[2], NumberStyles.Integer, culture, out var y)
            || !double.TryParse(parts[3], style, culture, out var width) || !double.TryParse(parts[4], style, culture, out var height)
            || !(width >= 1 && height >= 1 && width <= 100_000 && height <= 100_000) || parts[5] is not ("0" or "1"))
        {
            return null;
        }

        return (Uri.UnescapeDataString(parts[0]), new SdlPlacement(x, y, new SizeF64(width, height), parts[5] == "1"));
    }

    /// <summary>
    /// Keeps the other instances from writing until the result is disposed. It is <see langword="null"/> when this is not possible, and then the file is
    /// written without it. The system frees the file of an instance that has crashed. Nobody deletes it: two instances could then lock two files.
    /// </summary>
    private static FileStream? TakeLock(string path)
    {
        for (var start = Stopwatch.GetTimestamp(); ;)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (Stopwatch.GetElapsedTime(start) < s_patience)
            {
                Thread.Sleep(5);
            }
            catch (Exception exception) when (IsOfDisk(exception))
            {
                return null;
            }
        }
    }

    /// <summary>Reads the file, or nothing when there is none.</summary>
    private List<(string Key, SdlPlacement Placement)> Load()
    {
        var all = new List<(string, SdlPlacement)>();
        if (folder is not null && Path.Combine(folder, FileName) is var path && Path.Exists(path))
        {
            using var reader = File.OpenText(path);
            for (var i = 0; i < MaxCount && reader.ReadLine() is { } line; i++)
            {
                if (Parse(line) is { } item)
                {
                    all.Add(item);
                }
            }
        }

        return all;
    }

    private static bool IsOfDisk(Exception exception) => exception is IOException or UnauthorizedAccessException;
}

/// <summary>Where a window was, when it did not fill the display.</summary>
/// <param name="X">The left edge of the content, in the coordinates of SDL.</param>
/// <param name="Y">The upper edge.</param>
/// <param name="Size">The size of the content in units.</param>
/// <param name="IsMaximized">Whether it filled the display when it was closed.</param>
internal readonly record struct SdlPlacement(int X, int Y, SizeF64 Size, bool IsMaximized);
