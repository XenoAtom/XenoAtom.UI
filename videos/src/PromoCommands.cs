// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using Videos.Capture;
using Videos.Promo;

namespace Videos;

/// <summary>The commands for the promotional video of an event.</summary>
internal static class PromoCommands
{
    // What the sites for videos play. They make a louder one quieter, and one with peaks above the limit sounds distorted.
    private const double Loudness = -14;

    private static readonly TimeSpan s_fadeOut = TimeSpan.FromSeconds(1.6);

    /// <summary>Gets the video of an event.</summary>
    /// <param name="videoEvent">The event.</param>
    /// <param name="music">Another music than the one in the code, or <see langword="null"/>.</param>
    /// <param name="musicStart">Another start of the music in seconds, or <see langword="null"/>.</param>
    /// <exception cref="VideosException">It has none.</exception>
    public static PromoVideo Find(VideoEvent videoEvent, string? music, double? musicStart)
    {
        var promo = videoEvent.Promo ?? throw new VideosException($"The event {videoEvent.Name} has no promotional video.");
        return promo with
        {
            Music = music is null ? promo.Music : Path.GetRelativePath(Folders.Root, Path.GetFullPath(music)),
            MusicStart = musicStart is { } start ? TimeSpan.FromSeconds(start) : promo.MusicStart,
        };
    }

    /// <summary>Opens the page in the browser of the user, where it plays with the music, until Ctrl+C.</summary>
    public static async Task PreviewAsync(VideoEvent videoEvent, PromoVideo promo, int port, bool opens, CancellationToken cancellationToken)
    {
        await using var server = await StartAsync(videoEvent, promo, port, cancellationToken);
        Log.Done($"{server.Page} plays the video. Ctrl+C ends it.");
        if (opens)
        {
            Process.Start(new ProcessStartInfo(server.Page.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }

        await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    /// <summary>Writes moments of the video as pictures, and one picture with all of them.</summary>
    public static async Task StillAsync(VideoEvent videoEvent, PromoVideo promo, IReadOnlyList<double> times, double? every, RenderOptions options, CancellationToken cancellationToken)
    {
        if (times.Count == 0 && every is null)
        {
            throw new VideosException("Say which moments in seconds, such as 7.4 12, or --every 0.5.");
        }

        if (every is { } step && !(step >= 1d / PromoVideo.FrameRate))
        {
            throw new VideosException("--every needs at least the time of a frame, such as 0.5.");
        }

        await using var server = await StartAsync(videoEvent, promo, port: 0, cancellationToken);
        var folder = Path.Join(videoEvent.OutputFolder, "promo", "stills");
        var files = await PromoRenderer.TakeStillsAsync(server.Page, times.Count > 0 ? times : null, every, options, folder, cancellationToken);
        if (files.Count > 1)
        {
            // ffmpeg reads the names from a list, because the numbers in them have gaps.
            var list = Path.Join(folder, "stills.txt");
            await File.WriteAllLinesAsync(list, files.Select(static file => $"file '{Path.GetFileName(file)}'\nduration 1"), cancellationToken);
            var columns = Math.Min(files.Count, files.Count > 12 ? 6 : 4);
            await Ffmpeg.RunAsync(
                ["-f", "concat", "-safe", "0", "-i", list, "-vf", $"fps=1,scale={1920 / columns}:-2,tile={columns}x{(files.Count + columns - 1) / columns}:padding=4", "-frames:v", "1", "-q:v", "2", Path.Join(folder, "all.jpg")],
                cancellationToken);
        }

        Log.Done($"{files.Count} pictures in {folder}");
    }

    /// <summary>Makes the finished video, with the music.</summary>
    /// <param name="videoEvent">The event.</param>
    /// <param name="promo">Its video.</param>
    /// <param name="options">What to render.</param>
    /// <param name="isSoundOnly">Whether the pictures of the last finished video stay, and only its music is new.</param>
    /// <param name="output">The file, or <see langword="null"/> for the one of the event.</param>
    /// <param name="cancellationToken">Ends it.</param>
    /// <exception cref="VideosException">There are no pictures yet, or something has failed.</exception>
    public static async Task RenderAsync(VideoEvent videoEvent, PromoVideo promo, RenderOptions options, bool isSoundOnly, string? output, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        using var rendering = Folders.Lock("render");
        var folder = Path.Join(videoEvent.OutputFolder, "promo");
        var pictures = Path.Join(folder, "pictures.mp4");
        if (isSoundOnly)
        {
            if (options is not { IsWhole: true, HasBlur: true })
            {
                throw new VideosException("--sound-only takes the pictures of the whole video as they are, so it has no part and no draft.");
            }

            if (!File.Exists(pictures))
            {
                throw new VideosException("There are no pictures yet. Make them once without --sound-only.");
            }
        }
        else
        {
            // The pictures of a part or of a draft must not take the place of the finished ones.
            var draft = Path.Join(folder, "draft.mp4");
            await using (var server = await StartAsync(videoEvent, promo, port: 0, cancellationToken))
            {
                await PromoRenderer.RenderAsync(server.Page, options, Path.Join(folder, "parts"), draft, cancellationToken);
            }

            Folders.Clear(Path.Join(folder, "parts"));
            if (options is { IsWhole: true, HasBlur: true })
            {
                File.Move(draft, pictures, overwrite: true);
            }
            else
            {
                pictures = draft;
            }
        }

        var length = (await Ffmpeg.ProbeAsync(pictures, cancellationToken)).Length;
        output = Path.GetFullPath(output ?? Path.Join(videoEvent.OutputFolder, $"{videoEvent.Name}.mp4"));
        string[] title = ["-metadata", $"title={promo.Title}", "-movflags", "+faststart"];
        if (File.Exists(promo.MusicFile))
        {
            // The start counts the samples. A jump in the file lands on one of its packets, and the times in some files do not begin at zero.
            var part = $"asetpts=N/SR/TB,atrim=start={Format(promo.MusicStart + TimeSpan.FromSeconds(options.From ?? 0))}:duration={Format(length)},asetpts=PTS-STARTPTS";
            var gain = Loudness - await Ffmpeg.MeasureLoudnessAsync(promo.MusicFile, part, cancellationToken);
            var filter = string.Create(
                CultureInfo.InvariantCulture, $"{part},volume={gain:0.##}dB,alimiter=limit=-1.5dB:level=false,afade=t=in:d=0.02,afade=t=out:st={Format(length - s_fadeOut)}:d={Format(s_fadeOut)},apad");
            await Ffmpeg.RunAsync(
                ["-i", pictures, "-i", promo.MusicFile, "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-af", filter, "-c:a", "aac", "-b:a", "320k", "-t", Format(length), .. title, output],
                cancellationToken);
        }
        else
        {
            await Ffmpeg.RunAsync(["-i", pictures, "-c", "copy", .. title, output], cancellationToken);
        }

        Log.Done(string.Create(CultureInfo.InvariantCulture, $"{output}, {length.TotalSeconds:0.0} seconds, made in {Stopwatch.GetElapsedTime(start).TotalSeconds:0} seconds"));

        static string Format(TimeSpan time) => Math.Max(0, time.TotalSeconds).ToString("0.######", CultureInfo.InvariantCulture);
    }

    private static async Task<PromoServer> StartAsync(VideoEvent videoEvent, PromoVideo promo, int port, CancellationToken cancellationToken)
    {
        await PromoClips.PrepareAsync(videoEvent, cancellationToken);
        var music = await PromoClips.PrepareMusicAsync(videoEvent, promo.MusicFile, cancellationToken);
        return await PromoServer.StartAsync(videoEvent, promo, music, port, cancellationToken);
    }
}
