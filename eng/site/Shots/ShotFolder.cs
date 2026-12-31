// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>What the website knows of a picture, in <c>.lunet/data/shots.json</c>.</summary>
/// <param name="Width">Its width on the page, in units.</param>
/// <param name="Height">Its height on the page, in units.</param>
/// <param name="Files">The widths of its files in pixels. The largest one has no width in its name.</param>
internal sealed record ShotEntry(int Width, int Height, int[] Files);

/// <summary>The files of the pictures: <c>img/shots/files-dark.webp</c>, and smaller ones such as <c>files-dark-800.webp</c>.</summary>
/// <param name="site">The folder <c>site</c>.</param>
internal sealed class ShotFolder(string site)
{
    private readonly ConcurrentDictionary<string, (ShotEntry Entry, string Colors)> _new = new();

    public string Pictures { get; } = Path.Join(site, "img", "shots");

    public string List { get; } = Path.Join(site, ".lunet", "data", "shots.json");

    /// <summary>Gets the file with the <see cref="ShotColors"/> of all pictures, a line for each.</summary>
    public string Colors { get; } = Path.GetFullPath(Path.Join(site, "..", "eng", "site", "Shots", "colors.json"));

    /// <summary>Gets the size of all files.</summary>
    public long Bytes => new DirectoryInfo(Pictures).EnumerateFiles().Sum(static file => file.Length);

    /// <summary>Finds the folder of the website from the place of this source file.</summary>
    public static string Find() => FindFrom();

    private static string FindFrom([CallerFilePath] string path = "") => Path.GetFullPath(Path.Join(Path.GetDirectoryName(path), "..", "..", "..", "site"));

    public Dictionary<string, ShotEntry> ReadList()
        => File.Exists(List) ? JsonSerializer.Deserialize<Dictionary<string, ShotEntry>>(File.ReadAllText(List), JsonSerializerOptions.Web)! : [];

    public Dictionary<string, string> ReadColors() => File.Exists(Colors) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Colors))! : [];

    /// <summary>Takes a picture without writing it.</summary>
    public static (ShotEntry Entry, byte[] Colors) Take(Shot shot, ShotLook look)
    {
        using var app = shot.Open(look);
        return Describe(shot, app);
    }

    /// <summary>Takes a picture and writes its files.</summary>
    /// <returns>The sizes of the files.</returns>
    public long[] Save(Shot shot, ShotLook look, string? raw)
    {
        Directory.CreateDirectory(Pictures);
        var name = $"{shot.Name}-{look.Ending}";
        using var app = shot.Open(look);
        var (entry, colors) = Describe(shot, app);
        var part = GetPart(shot, app);
        var sizes = new long[entry.Files.Length];
        for (var i = 0; i < sizes.Length; i++)
        {
            var width = entry.Files[i];
            var png = Path.Join(raw is null ? Path.GetTempPath() : Directory.CreateDirectory(raw).FullName, raw is null ? $"xaui-shot-{Guid.NewGuid():N}.png" : $"{name}-{width}.png");
            var file = Path.Join(Pictures, GetFileName(name, entry, width));
            shot.Capture(app, new CaptureOptions { Region = part, Scale = width / part.Width, ShowSecrets = true }).Save(png);
            Encode(png, file, shot.Quality);
            sizes[i] = new FileInfo(file).Length;
            if (raw is null)
            {
                File.Delete(png);
            }
        }

        _new[name] = (entry, ShotColors.Write(colors));
        return sizes;
    }

    /// <summary>Writes the list of the pictures.</summary>
    /// <param name="isAll">Whether all were taken, so that others are gone.</param>
    public void WriteList(bool isAll)
    {
        var all = new SortedDictionary<string, ShotEntry>(isAll ? [] : ReadList(), StringComparer.Ordinal);
        var colors = new SortedDictionary<string, string>(isAll ? [] : ReadColors(), StringComparer.Ordinal);
        foreach (var (name, (entry, text)) in _new)
        {
            (all[name], colors[name]) = (entry, text);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(List)!);
        WriteLines(List, all.Select(static pair => (pair.Key, JsonSerializer.Serialize(pair.Value, JsonSerializerOptions.Web))));
        WriteLines(Colors, colors.Select(static pair => (pair.Key, $"\"{pair.Value}\"")));

        var files = all.SelectMany(static pair => pair.Value.Files.Select(width => GetFileName(pair.Key, pair.Value, width))).ToHashSet(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Pictures, "*.webp").Where(file => !files.Contains(Path.GetFileName(file))))
        {
            File.Delete(file);
        }
    }

    /// <summary>Writes an object with a line for each name, so that git shows which ones have changed.</summary>
    private static void WriteLines(string file, IEnumerable<(string Name, string Value)> values)
        => File.WriteAllText(file, $"{{\n{string.Join(",\n", values.Select(static pair => $"  \"{pair.Name}\": {pair.Value}"))}\n}}\n");

    public static string GetFileName(string name, ShotEntry entry, int width) => width == entry.Files[^1] ? $"{name}.webp" : string.Create(CultureInfo.InvariantCulture, $"{name}-{width}.webp");

    private static RectF64 GetPart(Shot shot, TestApplication app) => shot.Part?.Invoke(app) ?? RectF64.FromSize(0, 0, shot.Size.Width, shot.Size.Height);

    private static (ShotEntry, byte[]) Describe(Shot shot, TestApplication app)
    {
        var part = GetPart(shot, app);
        var bitmap = shot.Capture(app, new CaptureOptions { Region = part, Scale = 1, ShowSecrets = true });
        return (new ShotEntry((int)Math.Round(part.Width), (int)Math.Round(part.Height), shot.Scale > 0 ? [(int)Math.Round(part.Width * shot.Scale)] : shot.Widths), ShotColors.Get(bitmap));
    }

    private static void Encode(string png, string webp, int quality)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("cwebp", ["-quiet", "-q", quality.ToString(CultureInfo.InvariantCulture), "-m", "6", "-sharp_yuv", png, "-o", webp]))!;
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"cwebp ends with {process.ExitCode} for {webp}.");
            }
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new InvalidOperationException("The program cwebp is needed: brew install webp, or apt install webp.", exception);
        }
    }
}
