// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>What the website knows of a picture, in <c>.lunet/data/shots.json</c>.</summary>
/// <param name="Width">Its width on the page, in units.</param>
/// <param name="Height">Its height on the page, in units.</param>
/// <param name="Files">The widths of its files in pixels. The largest one has no width in its name.</param>
/// <param name="Moves">Whether there is also a moving one, such as <c>control-scope-dark-moving.webp</c>.</param>
internal sealed record ShotEntry(int Width, int Height, int[] Files, bool Moves);

/// <summary>The files of the pictures: <c>img/shots/files-dark.webp</c>, and smaller ones such as <c>files-dark-800.webp</c>.</summary>
/// <param name="site">The folder <c>site</c>.</param>
internal sealed class ShotFolder(string site)
{
    private readonly ConcurrentDictionary<string, (ShotEntry Entry, string Hash, string Colors)> _new = new();

    public string Pictures { get; } = Path.Join(site, "img", "shots");

    public string List { get; } = Path.Join(site, ".lunet", "data", "shots.json");

    /// <summary>Gets the file with a line for each picture: the hash of its files, and its <see cref="ShotColors"/>.</summary>
    public string Colors { get; } = Path.GetFullPath(Path.Join(site, "..", "eng", "site", "Shots", "colors.json"));

    /// <summary>Gets the size of all files.</summary>
    public long Bytes => new DirectoryInfo(Pictures).EnumerateFiles().Sum(static file => file.Length);

    /// <summary>Finds the folder of the website from the place of this source file.</summary>
    public static string Find() => FindFrom();

    private static string FindFrom([CallerFilePath] string path = "") => Path.GetFullPath(Path.Join(Path.GetDirectoryName(path), "..", "..", "..", "site"));

    public Dictionary<string, ShotEntry> ReadList()
        => File.Exists(List) ? JsonSerializer.Deserialize<Dictionary<string, ShotEntry>>(File.ReadAllText(List), JsonSerializerOptions.Web)! : [];

    public Dictionary<string, (string Hash, string Colors)> ReadColors()
        => File.Exists(Colors) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Colors))!.ToDictionary(static pair => pair.Key, static pair => pair.Value.Split(' ') is [var hash, var colors] ? (hash, colors) : ("", "")) : [];

    /// <summary>Gets a hash of all files of a picture, so that a test finds one that this program has not written.</summary>
    public string GetHash(string name, ShotEntry entry)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in GetFileNames(name, entry))
        {
            hash.AppendData(File.ReadAllBytes(Path.Join(Pictures, file)));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset().AsSpan(0, 8));
    }

    /// <summary>Takes a picture without writing it.</summary>
    public static (ShotEntry Entry, byte[] Colors) Take(Shot shot, ShotLook look)
    {
        using var app = shot.Open(look);
        var (entry, still) = Describe(shot, look, app);
        var colors = new List<byte>(still);
        if (shot.MovesIn(look))
        {
            shot.TakeFrames(app, GetMovingOptions(shot, GetPart(shot, app)), picture => colors.AddRange(ShotColors.Get(picture)));
        }

        return (entry, [.. colors]);
    }

    /// <summary>Takes a picture and writes its files.</summary>
    /// <returns>The sizes of the files.</returns>
    public long[] Save(Shot shot, ShotLook look, string? raw)
    {
        Directory.CreateDirectory(Pictures);
        var name = $"{shot.Name}-{look.Ending}";
        using var app = shot.Open(look);
        var (entry, still) = Describe(shot, look, app);
        var colors = new List<byte>(still);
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

        if (shot.MovesIn(look))
        {
            SaveMoving(shot, app, part, Path.Join(Pictures, GetMovingName(name)), raw is null ? null : Path.Join(raw, $"{name}-moving"), colors);
            sizes = [.. sizes, new FileInfo(Path.Join(Pictures, GetMovingName(name))).Length];
        }

        _new[name] = (entry, GetHash(name, entry), ShotColors.Write([.. colors]));
        return sizes;
    }

    /// <summary>Writes the list of the pictures.</summary>
    /// <param name="isAll">Whether all were taken, so that others are gone.</param>
    public void WriteList(bool isAll)
    {
        var all = new SortedDictionary<string, ShotEntry>(isAll ? [] : ReadList(), StringComparer.Ordinal);
        var colors = new SortedDictionary<string, (string Hash, string Colors)>(isAll ? [] : ReadColors(), StringComparer.Ordinal);
        foreach (var (name, (entry, hash, text)) in _new)
        {
            (all[name], colors[name]) = (entry, (hash, text));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(List)!);
        WriteLines(List, all.Select(static pair => (pair.Key, JsonSerializer.Serialize(pair.Value, JsonSerializerOptions.Web))));
        WriteLines(Colors, colors.Select(static pair => (pair.Key, $"\"{pair.Value.Hash} {pair.Value.Colors}\"")));

        var files = all.SelectMany(static pair => GetFileNames(pair.Key, pair.Value)).ToHashSet(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Pictures, "*.webp").Where(file => !files.Contains(Path.GetFileName(file))))
        {
            File.Delete(file);
        }
    }

    /// <summary>Writes an object with a line for each name, so that git shows which ones have changed.</summary>
    private static void WriteLines(string file, IEnumerable<(string Name, string Value)> values)
        => File.WriteAllText(file, $"{{\n{string.Join(",\n", values.Select(static pair => $"  \"{pair.Name}\": {pair.Value}"))}\n}}\n");

    public static string GetFileName(string name, ShotEntry entry, int width) => width == entry.Files[^1] ? $"{name}.webp" : string.Create(CultureInfo.InvariantCulture, $"{name}-{width}.webp");

    public static string GetMovingName(string name) => $"{name}-moving.webp";

    /// <summary>Gets the names of all files of a picture.</summary>
    public static IEnumerable<string> GetFileNames(string name, ShotEntry entry)
        => [.. entry.Files.Select(width => GetFileName(name, entry, width)), .. entry.Moves ? [GetMovingName(name)] : Array.Empty<string>()];

    /// <summary>Writes the moving picture, which begins again at its end.</summary>
    private static void SaveMoving(Shot shot, TestApplication app, RectF64 part, string file, string? raw, List<byte> colors)
    {
        var folder = raw is null ? Directory.CreateTempSubdirectory("xaui-film-") : Directory.CreateDirectory(raw);
        try
        {
            List<string> arguments = ["-loop", "0", "-min_size", "-lossy", "-q", shot.MovingQuality.ToString(CultureInfo.InvariantCulture), "-m", "4", "-d", Film.FrameTime.TotalMilliseconds.ToString(CultureInfo.InvariantCulture)];
            var count = 0;
            shot.TakeFrames(app, GetMovingOptions(shot, part), picture =>
            {
                colors.AddRange(ShotColors.Get(picture));
                var png = Path.Join(folder.FullName, string.Create(CultureInfo.InvariantCulture, $"{count++:0000}.png"));
                picture.Save(png);
                arguments.Add(png);
            });
            Run("img2webp", [.. arguments, "-o", file]);
        }
        finally
        {
            if (raw is null)
            {
                folder.Delete(recursive: true);
            }
        }
    }

    private static CaptureOptions GetMovingOptions(Shot shot, RectF64 part) => new() { Region = part, Scale = shot.MovingScale, ShowSecrets = true };

    private static RectF64 GetPart(Shot shot, TestApplication app) => shot.Part?.Invoke(app) ?? RectF64.FromSize(0, 0, shot.Size.Width, shot.Size.Height);

    private static (ShotEntry, byte[]) Describe(Shot shot, ShotLook look, TestApplication app)
    {
        var part = GetPart(shot, app);
        var bitmap = shot.Capture(app, new CaptureOptions { Region = part, Scale = 1, ShowSecrets = true });
        return (new ShotEntry((int)Math.Round(part.Width), (int)Math.Round(part.Height), shot.Scale > 0 ? [(int)Math.Round(part.Width * shot.Scale)] : shot.Widths, shot.MovesIn(look)), ShotColors.Get(bitmap));
    }

    private static void Encode(string png, string webp, int quality)
        => Run("cwebp", ["-quiet", "-q", quality.ToString(CultureInfo.InvariantCulture), "-m", "6", "-sharp_yuv", png, "-o", webp]);

    private static void Run(string program, string[] arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true })!;
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"{program} ends with {process.ExitCode} for {arguments[^1]}: {errors}{output.Result}");
            }
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new InvalidOperationException($"The program {program} is needed: brew install webp, or apt install webp.", exception);
        }
    }
}
