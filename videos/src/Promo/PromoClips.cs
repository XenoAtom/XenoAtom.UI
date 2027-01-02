// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Videos.Capture;

namespace Videos.Promo;

/// <summary>The clips as the page needs them. Each frame is a whole picture, so that a browser finds any of them at once, and there is a small one for walls of many videos.</summary>
internal static class PromoClips
{
    private const int MaxConversions = 4;

    /// <summary>Gets the folder that the page reads.</summary>
    public static string GetFolder(VideoEvent videoEvent) => Path.Join(videoEvent.OutputFolder, "promo", "clips");

    /// <summary>Converts the clips that are new since the last time.</summary>
    public static async Task PrepareAsync(VideoEvent videoEvent, CancellationToken cancellationToken)
    {
        var folder = GetFolder(videoEvent);
        Directory.CreateDirectory(folder);
        var names = videoEvent.Scenarios.Where(scenario => Clip.Read(videoEvent, scenario.Name) is not null).Select(static scenario => scenario.Name);
        var count = 0;
        await Parallel.ForEachAsync(names, new ParallelOptions { MaxDegreeOfParallelism = MaxConversions, CancellationToken = cancellationToken }, async (name, token) =>
        {
            var source = Clip.GetVideo(videoEvent, name);
            var (full, small) = (Path.Join(folder, name + ".mp4"), Path.Join(folder, name + ".small.mp4"));
            if (IsNewer(full, source) && IsNewer(small, source))
            {
                return;
            }

            // The last step is a rename, so that a file is never there by half.
            var (fullPart, smallPart) = (Path.Join(folder, name + ".part.mp4"), Path.Join(folder, name + ".small.part.mp4"));
            var rate = $"fps={PromoVideo.FrameRate}";
            string[] output = ["-an", "-c:v", "libx264", "-preset", "veryfast", "-tune", "fastdecode", "-g", "1", "-pix_fmt", "yuv420p", "-movflags", "+faststart"];
            await Ffmpeg.RunAsync(
                ["-i", source, "-filter_complex", $"[0:v]{rate},split[a][b];[b]scale=640:360:flags=lanczos[c]", "-map", "[a]", .. output, "-crf", "14", fullPart, "-map", "[c]", .. output, "-crf", "16", smallPart], token);
            File.Move(smallPart, small, overwrite: true);
            File.Move(fullPart, full, overwrite: true);
            Interlocked.Increment(ref count);
        });
        if (count > 0)
        {
            Log.Done($"{count} clips converted for the page");
        }
    }

    /// <summary>Converts the music to a format that browsers play.</summary>
    /// <returns>The file, or <see langword="null"/> when there is no music.</returns>
    public static async Task<string?> PrepareMusicAsync(VideoEvent videoEvent, string music, CancellationToken cancellationToken)
    {
        if (!File.Exists(music))
        {
            Log.Warn($"There is no music at {music}, so the video is silent. The option --music names another file.");
            return null;
        }

        var file = Path.Join(videoEvent.OutputFolder, "promo", Path.GetFileNameWithoutExtension(music) + ".m4a");
        if (!IsNewer(file, music))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await Ffmpeg.RunAsync(["-i", music, "-vn", "-c:a", "aac", "-b:a", "256k", "-movflags", "+faststart", file], cancellationToken);
        }

        return file;
    }

    private static bool IsNewer(string file, string source) => File.Exists(file) && File.GetLastWriteTimeUtc(file) >= File.GetLastWriteTimeUtc(source);
}
