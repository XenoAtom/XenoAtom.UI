// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;

namespace Videos.Capture;

/// <summary>Writes what a person reads about the videos: a transcript for each one, and a list of all.</summary>
internal static class Transcripts
{
    /// <summary>Writes the transcript of a video.</summary>
    public static void Write(VideoEvent videoEvent, Clip clip)
    {
        var text = new StringBuilder();
        text.AppendLine($"# {clip.Title}").AppendLine();
        text.AppendLine(clip.Description).AppendLine();
        text.AppendLine($"- Video: [{clip.Name}.mp4]({clip.Name}.mp4), {Format(clip.Length)} seconds, {Scenario.Width} × {Scenario.Height}");
        text.AppendLine($"- App: `dnx {string.Join(' ', [$"XenoAtom.UI.Demo.{clip.App}", .. clip.Arguments.Count == 0 ? (string[])[] : ["--", .. clip.Arguments.Select(Quote)]])}`");
        text.AppendLine($"- Record it again: `dotnet run --project videos/src -- run {clip.Name} --event {videoEvent.Name}`").AppendLine();
        text.AppendLine("| Time | What happens |").AppendLine("| ---: | :--- |");
        foreach (var line in clip.Lines)
        {
            text.AppendLine($"| {Format(line.Time)} s | {line.Text.Replace("|", "\\|", StringComparison.Ordinal)} |");
        }

        text.AppendLine().AppendLine($"![Twelve frames of the video, from its start to its end]({clip.Name}.jpg)");
        File.WriteAllText(Clip.GetTranscript(videoEvent, clip.Name), text.ToString().ReplaceLineEndings("\n"));
    }

    /// <summary>Writes the list of all scenarios of an event, also of those without a video.</summary>
    public static void WriteIndex(VideoEvent videoEvent)
    {
        var text = new StringBuilder();
        text.AppendLine($"# {videoEvent.Title}").AppendLine();
        text.AppendLine($"The videos of the event `{videoEvent.Name}`. The tool in `videos/src` has made all files here, and makes them again with `dotnet run --project videos/src -- run --event {videoEvent.Name}`.");
        foreach (var group in videoEvent.Scenarios.GroupBy(static scenario => scenario.App))
        {
            text.AppendLine().AppendLine($"## {group.Key}").AppendLine().AppendLine("| Video | Seconds | What it demonstrates |").AppendLine("| :--- | ---: | :--- |");
            foreach (var scenario in group)
            {
                var clip = Clip.Read(videoEvent, scenario.Name);
                text.AppendLine(clip is null
                    ? $"| {scenario.Title} | | {scenario.Description} Not recorded yet. |"
                    : $"| [{scenario.Title}]({scenario.Name}.md) | {Format(clip.Length)} | {scenario.Description} |");
            }
        }

        Directory.CreateDirectory(videoEvent.OutputFolder);
        File.WriteAllText(Path.Join(videoEvent.OutputFolder, "README.md"), text.ToString().ReplaceLineEndings("\n"));
    }

    private static string Format(double seconds) => seconds.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Quote(string argument) => argument.Contains(' ') ? $"\"{argument}\"" : argument;
}
