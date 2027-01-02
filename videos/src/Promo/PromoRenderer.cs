// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using Videos.Capture;

namespace Videos.Promo;

/// <summary>
/// Makes the finished video from the page. The page has no clock of its own here: it draws the moment that it is told, so each frame is there and the video is
/// the same on a slow computer. Several browsers work on parts of it at the same time.
/// </summary>
internal static class PromoRenderer
{
    // A part is long enough that the start of ffmpeg does not count, and short enough that all browsers end at about the same time.
    private const int PartFrames = 90;

    // The pictures of which one frame is mixed while the page says that something moves fast.
    private const int BlurPictures = 8;

    /// <summary>Renders the video.</summary>
    /// <param name="page">The address of the page.</param>
    /// <param name="options">What to render.</param>
    /// <param name="folder">A folder for the parts.</param>
    /// <param name="output">The video, without sound.</param>
    /// <param name="cancellationToken">Ends it.</param>
    /// <returns>The length of the video.</returns>
    public static async Task<TimeSpan> RenderAsync(Uri page, RenderOptions options, string folder, string output, CancellationToken cancellationToken)
    {
        Folders.Clear(folder);
        Directory.CreateDirectory(folder);
        var start = Stopwatch.GetTimestamp();
        var browsers = new List<BrowserPage>();
        using var end = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            browsers.Add(await OpenAsync(page, options.Width, options.Height, end.Token));
            var length = (await browsers[0].EvaluateAsync("promo.length", end.Token)).GetDouble();
            var (first, last) = (GetFrame(options.From ?? 0), Math.Min(GetFrame(options.To ?? length), GetFrame(length)));
            if (last <= first)
            {
                throw new VideosException(string.Create(CultureInfo.InvariantCulture, $"The video has {length:0.0} seconds, so there is nothing to render."));
            }

            var parts = (last - first + PartFrames - 1) / PartFrames;
            var others = Enumerable.Range(1, Math.Min(options.Browsers, parts) - 1).Select(_ => OpenAsync(page, options.Width, options.Height, end.Token)).ToArray();
            await Task.WhenAll((IEnumerable<Task>)others).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            browsers.AddRange(others.Where(static other => other.IsCompletedSuccessfully).Select(static other => other.Result));
            await Task.WhenAll(others);
            var (next, done) = (-1, 0);
            var works = browsers.Select(async browser =>
            {
                try
                {
                    for (var part = Interlocked.Increment(ref next); part < parts; part = Interlocked.Increment(ref next))
                    {
                        var from = first + part * PartFrames;
                        await RenderPartAsync(browser, from, Math.Min(from + PartFrames, last), options.HasBlur, GetPart(part), end.Token);
                        Log.Info(string.Create(CultureInfo.InvariantCulture, $"{Interlocked.Increment(ref done)}/{parts} parts, {Stopwatch.GetElapsedTime(start).TotalSeconds:0} seconds"));
                    }
                }
                catch
                {
                    // The others need not go on.
                    await end.CancelAsync();
                    throw;
                }
            }).ToArray();
            try
            {
                await Task.WhenAll(works);
            }
            catch (Exception) when (Array.Find(works, static work => work.Exception?.InnerException is VideosException) is { } failed)
            {
                throw failed.Exception!.InnerException!;
            }

            var list = Path.Join(folder, "parts.txt");
            await File.WriteAllLinesAsync(list, Enumerable.Range(0, parts).Select(static part => $"file '{part:000}.mkv'"), cancellationToken);
            await Ffmpeg.RunAsync(
                ["-f", "concat", "-safe", "0", "-i", list, "-c:v", "libx264", "-preset", "slow", "-crf", "16", "-pix_fmt", "yuv420p", .. Ffmpeg.Colors, "-movflags", "+faststart", output], cancellationToken);
            return TimeSpan.FromSeconds((last - first) / (double)PromoVideo.FrameRate);
        }
        finally
        {
            await Task.WhenAll(browsers.Select(static browser => browser.DisposeAsync().AsTask()));
        }

        string GetPart(int part) => Path.Join(folder, $"{part:000}.mkv");

        static int GetFrame(double seconds) => (int)Math.Round(seconds * PromoVideo.FrameRate);
    }

    /// <summary>Writes single moments of the video as pictures.</summary>
    /// <returns>The files.</returns>
    public static async Task<IReadOnlyList<string>> TakeStillsAsync(Uri page, IReadOnlyList<double>? times, double? every, RenderOptions options, string folder, CancellationToken cancellationToken)
    {
        Folders.Clear(folder);
        Directory.CreateDirectory(folder);
        await using var first = await OpenAsync(page, options.Width, options.Height, cancellationToken);
        var length = (await first.EvaluateAsync("promo.length", cancellationToken)).GetDouble();
        times ??= [.. Enumerable.Range(0, int.MaxValue).Select(i => (options.From ?? 0) + i * every!.Value).TakeWhile(time => time < Math.Min(options.To ?? length, length))];
        var files = new string[times.Count];
        var next = -1;
        await Task.WhenAll(Enumerable.Range(0, Math.Min(options.Browsers, times.Count)).Select(async browser =>
        {
            await using var other = browser == 0 ? null : await OpenAsync(page, options.Width, options.Height, cancellationToken);
            for (var i = Interlocked.Increment(ref next); i < files.Length; i = Interlocked.Increment(ref next))
            {
                await SeekAsync(other ?? first, times[i], cancellationToken);
                files[i] = Path.Join(folder, string.Create(CultureInfo.InvariantCulture, $"{times[i]:00.00}.png"));
                await File.WriteAllBytesAsync(files[i], await (other ?? first).TakePictureAsync(cancellationToken), cancellationToken);
            }
        }));
        return files;
    }

    private static async Task<BrowserPage> OpenAsync(Uri page, int width, int height, CancellationToken cancellationToken)
    {
        var browser = await BrowserPage.OpenAsync(new Uri(page, "?render"), width, height, cancellationToken);
        try
        {
            await browser.EvaluateAsync(
                """
                new Promise((resolve, reject) => {
                    const end = performance.now() + 30000;
                    (function look() {
                        if (window.promo) { window.promo.ready.then(() => resolve(), reject); }
                        else if (window.promoError) { reject(window.promoError); }
                        else if (performance.now() > end) { reject(new Error("The page has no window.promo.")); }
                        else { setTimeout(look, 20); }
                    })();
                })
                """,
                cancellationToken);
            return browser;
        }
        catch
        {
            await browser.DisposeAsync();
            throw;
        }
    }

    private static async Task RenderPartAsync(BrowserPage browser, int from, int to, bool hasBlur, string file, CancellationToken cancellationToken)
    {
        var count = hasBlur ? BlurPictures : 1;
        var start = ProcessRunner.CreateStart(
            "ffmpeg",
            [
                "-hide_banner", "-loglevel", "error", "-y", "-f", "image2pipe", "-framerate", $"{PromoVideo.FrameRate * count}", "-c:v", "png", "-i", "-",
                .. hasBlur ? ["-vf", $"tmix=frames={count},select='eq(mod(n\\,{count})\\,{count - 1})',setpts=N/({PromoVideo.FrameRate}*TB)"] : (string[])[],
                "-r", $"{PromoVideo.FrameRate}", "-c:v", "libx264rgb", "-preset", "ultrafast", "-qp", "0", file,
            ]);
        start.RedirectStandardInput = true;
        using var process = ProcessRunner.Start(start);
        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            for (var frame = from; frame < to; frame++)
            {
                // A camera with an open time of half a frame. What stands still is the same picture several times.
                var isMoving = await SeekAsync(browser, frame / (double)PromoVideo.FrameRate, cancellationToken) && hasBlur;
                var picture = await browser.TakePictureAsync(cancellationToken);
                for (var i = 0; i < count; i++)
                {
                    if (isMoving && i > 0)
                    {
                        await SeekAsync(browser, (frame + i * .5 / count) / PromoVideo.FrameRate, cancellationToken);
                        picture = await browser.TakePictureAsync(cancellationToken);
                    }

                    await process.StandardInput.BaseStream.WriteAsync(picture, cancellationToken);
                }
            }

            process.StandardInput.Close();
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (IOException)
        {
            // It has ended too early, and its errors say why.
            await process.WaitForExitAsync(cancellationToken);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
            }
        }

        if (process.ExitCode != 0)
        {
            throw new VideosException($"ffmpeg cannot write a part of the video:\n{ProcessRunner.GetEnd(await errors)}");
        }
    }

    /// <summary>Lets the page draw a moment.</summary>
    /// <returns>Whether something moves fast then.</returns>
    private static async Task<bool> SeekAsync(BrowserPage browser, double time, CancellationToken cancellationToken)
        => (await browser.EvaluateAsync(string.Create(CultureInfo.InvariantCulture, $"promo.seek({time:R})"), cancellationToken)).GetBoolean();
}

/// <summary>What <see cref="PromoRenderer"/> renders.</summary>
/// <param name="Browsers">The browsers that work at the same time.</param>
/// <param name="HasBlur">Whether fast movements are blurred, which takes several pictures for a frame.</param>
/// <param name="From">The start in seconds.</param>
/// <param name="To">The end in seconds.</param>
internal sealed record RenderOptions(int Browsers, bool HasBlur, double? From = null, double? To = null)
{
    /// <summary>Gets whether it is the video from its start to its end.</summary>
    public bool IsWhole => From is null && To is null;

    public int Width { get; init; } = Scenario.Width;

    public int Height { get; init; } = Scenario.Height;
}
