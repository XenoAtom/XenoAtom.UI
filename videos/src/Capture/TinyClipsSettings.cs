// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Videos.Capture;

/// <summary>Gives Tiny Clips the settings that a recording needs, and gives those of the user back at the end.</summary>
/// <remarks>The ones of the user are in a file meanwhile. When the tool is killed, its next start gives them back.</remarks>
internal sealed class TinyClipsSettings : IAsyncDisposable
{
    private static readonly (string Key, JsonNode Value)[] s_wanted =
    [
        ("videoFrameRate", 60),
        ("videoCountdownEnabled", false),
        ("showTrimmer", false),
        ("copyVideoToClipboard", false),
        ("showInExplorer", false),
        ("showRegionIndicator", false),
        ("showMouseClickVisualsInVideo", false),
        ("recordAudio", false),
    ];

    private TinyClipsSettings()
    {
    }

    private static string SavedFile => Path.Join(Folders.Output, "tiny-clips-settings.json");

    /// <summary>Changes the settings until the result is disposed.</summary>
    public static async Task<TinyClipsSettings> ApplyAsync(CancellationToken cancellationToken)
    {
        await RestoreAsync();
        var settings = (await TinyClips.CallAsync("settings.get", cancellationToken: cancellationToken))["settings"]!;
        var saved = new JsonObject();
        foreach (var (key, value) in s_wanted)
        {
            if (settings[key] is { } current && !JsonNode.DeepEquals(current, value))
            {
                saved[key] = current.DeepClone();
            }
        }

        Directory.CreateDirectory(Folders.Output);
        await File.WriteAllTextAsync(SavedFile + ".part", saved.ToJsonString(), cancellationToken);
        File.Move(SavedFile + ".part", SavedFile);
        var result = new TinyClipsSettings();
        try
        {
            foreach (var (key, _) in saved)
            {
                await SetAsync(key, s_wanted.Single(wanted => wanted.Key == key).Value, cancellationToken);
            }

            return result;
        }
        catch
        {
            await result.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync() => await RestoreAsync();

    private static async Task RestoreAsync()
    {
        if (!File.Exists(SavedFile))
        {
            return;
        }

        foreach (var (key, value) in JsonNode.Parse(await File.ReadAllTextAsync(SavedFile))!.AsObject())
        {
            await SetAsync(key, value!, CancellationToken.None);
        }

        File.Delete(SavedFile);
    }

    private static Task SetAsync(string key, JsonNode value, CancellationToken cancellationToken)
        => TinyClips.CallAsync("settings.set", new JsonObject { ["key"] = key, ["value"] = value.DeepClone() }, cancellationToken);
}
