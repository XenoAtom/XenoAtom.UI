// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Encodings.Web;
using System.Text.Json;

namespace Videos.Capture;

/// <summary>The finished video of a scenario, as its file <c>.json</c> tells it: the page of a promotional video and the transcripts are made from it.</summary>
/// <param name="Name">The name of the scenario, and of its files.</param>
/// <param name="Title">Its title.</param>
/// <param name="Description">What it demonstrates.</param>
/// <param name="App">The sample.</param>
/// <param name="Arguments">The arguments of the sample.</param>
/// <param name="Length">The length in seconds.</param>
/// <param name="Lines">The transcript.</param>
internal sealed record Clip(string Name, string Title, string Description, string App, IReadOnlyList<string> Arguments, double Length, IReadOnlyList<ClipLine> Lines)
{
    private static readonly JsonSerializerOptions s_options = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string GetVideo(VideoEvent videoEvent, string name) => Path.Join(videoEvent.OutputFolder, name + ".mp4");

    public static string GetSheet(VideoEvent videoEvent, string name) => Path.Join(videoEvent.OutputFolder, name + ".jpg");

    public static string GetTranscript(VideoEvent videoEvent, string name) => Path.Join(videoEvent.OutputFolder, name + ".md");

    /// <summary>Reads what is known about a video, or <see langword="null"/> when it was not recorded.</summary>
    public static Clip? Read(VideoEvent videoEvent, string name)
        => File.Exists(GetData(videoEvent, name)) && File.Exists(GetVideo(videoEvent, name)) ? JsonSerializer.Deserialize<Clip>(File.ReadAllText(GetData(videoEvent, name)), s_options) : null;

    public void Write(VideoEvent videoEvent) => File.WriteAllText(GetData(videoEvent, Name), JsonSerializer.Serialize(this, s_options));

    private static string GetData(VideoEvent videoEvent, string name) => Path.Join(videoEvent.OutputFolder, name + ".json");
}

/// <summary>A line of the transcript of a <see cref="Clip"/>, with its time in seconds.</summary>
internal sealed record ClipLine(double Time, string Text);
