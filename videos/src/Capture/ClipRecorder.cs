// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using Videos.Driving;
using XenoAtom.UI.Mcp;

namespace Videos.Capture;

/// <summary>Plays scenarios and records them.</summary>
internal static class ClipRecorder
{
    // A cut needs a moment before and after what happens.
    private static readonly TimeSpan s_lead = TimeSpan.FromSeconds(.35);
    private static readonly TimeSpan s_tail = TimeSpan.FromSeconds(.6);

    private const int MaxTakes = 4;

    /// <summary>Plays a scenario, and writes its video, its transcript and its frames. It does this again when somebody has disturbed it.</summary>
    /// <exception cref="VideosException">It cannot be played or recorded.</exception>
    public static async Task<Clip> RecordAsync(VideoEvent videoEvent, Scenario scenario, CancellationToken cancellationToken)
    {
        for (var take = 1; ; take++)
        {
            var (clip, problem) = await TakeAsync(videoEvent, scenario, cancellationToken);
            if (clip is not null)
            {
                return clip;
            }

            if (take == MaxTakes)
            {
                throw new VideosException($"{problem} This was so in {MaxTakes} takes.");
            }

            Log.Warn($"{scenario.Name}: {problem} Once more.");
        }
    }

    private static async Task<(Clip? Clip, string? Problem)> TakeAsync(VideoEvent videoEvent, Scenario scenario, CancellationToken cancellationToken)
    {
        var foreground = FilmedWindow.GetForeground();
        await using var app = await SampleApp.StartAsync(scenario, cancellationToken);
        await using var window = await FilmedWindow.PlaceAsync(app.WindowHandle, foreground);
        await using var stage = await Stage.CreateAsync(app, cancellationToken);
        await PrepareAsync(app, stage, scenario, cancellationToken);
        var title = (await app.Client.GetTreeAsync(new TreeQuery(app.Window, MaxNodes: 1), cancellationToken)).Nodes[0].Name!;
        window.Reset();
        var recording = await TinyClips.StartWindowAsync(title, cancellationToken);
        string file;
        bool isCovered;
        try
        {
            stage.Begin();
            await Task.Delay(s_lead, cancellationToken);
            await scenario.PlayAsync(stage);
            await Task.Delay(s_tail, cancellationToken);
            isCovered = (await app.Client.ProbeAsync(new ProbeRequest(app.Window), cancellationToken)).WindowState?.Contains("Covered", StringComparison.Ordinal) ?? false;
        }
        finally
        {
            // Also after an error: nobody else ends it.
            file = await recording.StopAsync();
        }

        var problem = window.HasSeenMouse ? "The mouse was over the window." : isCovered ? "Another window was over it." : null;
        if (problem is not null)
        {
            File.Delete(file);
            return (null, problem);
        }

        return (await KeepAsync(videoEvent, scenario, file, stage.Transcript, cancellationToken), null);
    }

    /// <summary>Plays a scenario without a recording, and takes a picture after each line of its transcript. This is how somebody writes one.</summary>
    /// <returns>The folder with the pictures, and the time without the pictures, which is about that of the video.</returns>
    public static async Task<(string Folder, TimeSpan Length)> RehearseAsync(VideoEvent videoEvent, Scenario scenario, CancellationToken cancellationToken)
    {
        var folder = Path.Join(videoEvent.OutputFolder, "rehearsals", scenario.Name);
        Folders.Clear(folder);
        Directory.CreateDirectory(folder);
        await using var app = await SampleApp.StartAsync(scenario, cancellationToken);
        var (count, pictures) = (0, TimeSpan.Zero);
        await using var stage = await Stage.CreateAsync(app, cancellationToken);
        stage.OnSaid = _ => TakeAsync();
        await PrepareAsync(app, stage, scenario, cancellationToken);
        await TakeAsync();
        pictures = TimeSpan.Zero;
        stage.Begin();
        var start = Stopwatch.GetTimestamp();
        try
        {
            await scenario.PlayAsync(stage);
        }
        finally
        {
            await TakeAsync();
        }

        return (folder, Stopwatch.GetElapsedTime(start) - pictures + s_lead + s_tail);

        async Task TakeAsync()
        {
            var begin = Stopwatch.GetTimestamp();
            await app.TakePictureAsync(Path.Join(folder, $"{count++:00}.png"), cancellationToken);
            pictures += Stopwatch.GetElapsedTime(begin);
        }
    }

    private static async Task PrepareAsync(SampleApp app, Stage stage, Scenario scenario, CancellationToken cancellationToken)
    {
        if (scenario.PrepareAsync is { } prepare)
        {
            await prepare(stage);
        }

        // What moves forever, such as a curve with live values, never comes to rest.
        await app.Client.WaitAsync(new WaitQuery(Seconds: 1.5), cancellationToken);
    }

    private static async Task<Clip> KeepAsync(VideoEvent videoEvent, Scenario scenario, string file, IReadOnlyList<TranscriptLine> transcript, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(videoEvent.OutputFolder);
        var target = Clip.GetVideo(videoEvent, scenario.Name);
        var info = await Ffmpeg.ProbeAsync(file, cancellationToken);
        if ((info.Width, info.Height) == (Scenario.Width, Scenario.Height))
        {
            File.Move(file, target, overwrite: true);
        }
        else
        {
            // Another scale of the screen gives the window other pixels.
            await Ffmpeg.RunAsync(
                ["-i", file, "-vf", $"scale={Scenario.Width}:{Scenario.Height}:flags=lanczos:force_original_aspect_ratio=decrease,pad={Scenario.Width}:{Scenario.Height}:-1:-1", "-c:v", "libx264", "-crf", "12", "-preset", "medium", "-pix_fmt", "yuv420p", target], cancellationToken);
            File.Delete(file);
        }

        await Ffmpeg.WriteSheetAsync(target, Clip.GetSheet(videoEvent, scenario.Name), info.Length, cancellationToken);
        var clip = new Clip(
            scenario.Name, scenario.Title, scenario.Description, scenario.App, scenario.Arguments, Math.Round(info.Length.TotalSeconds, 2), [.. transcript.Select(static line => new ClipLine(Math.Round(line.Time.TotalSeconds, 2), line.Text))]);
        clip.Write(videoEvent);
        Transcripts.Write(videoEvent, clip);
        return clip;
    }
}
