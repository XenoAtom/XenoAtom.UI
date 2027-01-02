// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.Json.Nodes;

namespace Videos.Capture;

/// <summary>What the tool does with finished files of videos, with the programs ffmpeg and ffprobe.</summary>
internal static class Ffmpeg
{
    /// <summary>Says which colors a video has, so that each player shows the same ones. The pictures are converted to them.</summary>
    public static string[] Colors { get; } = ["-vf", "scale=out_color_matrix=bt709:out_range=tv", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709"];

    /// <summary>Runs ffmpeg, which overwrites its output and only writes errors.</summary>
    public static Task RunAsync(IEnumerable<string> arguments, CancellationToken cancellationToken)
        => ProcessRunner.RunAsync("ffmpeg", ["-hide_banner", "-loglevel", "error", "-nostdin", "-y", .. arguments], cancellationToken);

    /// <summary>Gets the size and the length of a video.</summary>
    public static async Task<VideoInfo> ProbeAsync(string path, CancellationToken cancellationToken)
    {
        var text = await ProcessRunner.RunAsync(
            "ffprobe", ["-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height,nb_frames,avg_frame_rate:format=duration", "-of", "json", path], cancellationToken);
        var json = JsonNode.Parse(text)!;
        var stream = json["streams"]![0]!;
        var rate = ((string)stream["avg_frame_rate"]!).Split('/');
        return new VideoInfo(
            (int)stream["width"]!,
            (int)stream["height"]!,
            TimeSpan.FromSeconds(double.Parse((string)json["format"]!["duration"]!, CultureInfo.InvariantCulture)),
            double.Parse(rate[0], CultureInfo.InvariantCulture) / double.Parse(rate[1], CultureInfo.InvariantCulture));
    }

    /// <summary>Measures how loud a sound is, as people hear it.</summary>
    /// <param name="file">The file with the sound.</param>
    /// <param name="filter">The filter that takes the part to measure.</param>
    /// <param name="cancellationToken">Ends it.</param>
    /// <returns>The loudness in LUFS.</returns>
    /// <exception cref="VideosException">There is no sound.</exception>
    public static async Task<double> MeasureLoudnessAsync(string file, string filter, CancellationToken cancellationToken)
    {
        // It says the loudness up to each moment, and the last one is the one of all.
        const string name = "lavfi.r128.I=";
        var text = await ProcessRunner.RunAsync(
            "ffmpeg", ["-hide_banner", "-loglevel", "error", "-nostdin", "-i", file, "-vn", "-af", $"{filter},ebur128=metadata=1,ametadata=mode=print:key=lavfi.r128.I:file=-", "-f", "null", "-"], cancellationToken, allowsFailure: true);
        var start = text.LastIndexOf(name, StringComparison.Ordinal);
        return start >= 0 && double.TryParse(text.AsSpan(start + name.Length).Trim(), CultureInfo.InvariantCulture, out var loudness) && loudness > -70
            ? loudness
            : throw new VideosException("The music is silent there, or ends before. Choose another start for it.");
    }

    /// <summary>Makes a picture with frames from the whole length of a video, so that somebody sees at one look what is in it.</summary>
    public static async Task WriteSheetAsync(string video, string picture, TimeSpan length, CancellationToken cancellationToken)
    {
        const int columns = 4, rows = 3;
        var rate = columns * rows / length.TotalSeconds;
        await RunAsync(
            ["-i", video, "-vf", string.Create(CultureInfo.InvariantCulture, $"fps={rate:0.####}:start_time=0,scale=640:-2,tile={columns}x{rows}:padding=6:color=0x0b0e14"), "-frames:v", "1", "-q:v", "3", picture], cancellationToken);
    }
}

/// <summary>What <see cref="Ffmpeg.ProbeAsync"/> tells about a video.</summary>
internal sealed record VideoInfo(int Width, int Height, TimeSpan Length, double FrameRate);
