// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using XenoAtom.UI;

namespace Gallery.Shell;

/// <summary>The look that somebody has chosen for the gallery in the sample Settings. It is in a file, such as <c>{ "theme": "Aubade", "textSize": 120 }</c>.</summary>
internal static class GallerySettings
{
    // Each value is one of an option of the command line, so both mean the same.
    private static readonly (string Name, string Option)[] s_options =
    [
        ("theme", "--theme"),
        ("accent", "--accent"),
        ("skin", "--skin"),
        ("density", "--density"),
        ("textSize", "--text-size"),
        ("speed", "--speed"),
        ("motion", "--motion"),
    ];

    // These options have no value: they are there with one of the two.
    private static readonly (string Name, JsonValueKind With, string Option)[] s_switches =
    [
        ("movesControls", JsonValueKind.False, "--no-control-motion"),
        ("isRightToLeft", JsonValueKind.True, "--right-to-left"),
    ];

    /// <summary>Reads the file of the app.</summary>
    /// <param name="args">What the command line says. It wins over the file.</param>
    /// <param name="options">The options of the command line, for a file that is not there or cannot be read.</param>
    /// <returns>The options with both.</returns>
    public static GalleryOptions Read(ReadOnlySpan<string> args, GalleryOptions options)
    {
        if (Application.Current.Identity?.SettingsFolder is not { } folder)
        {
            return options;
        }

        try
        {
            return Combine(File.ReadAllText(Path.Combine(folder, "gallery.json")), args);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return options;
        }
    }

    /// <summary>Puts the options of the command line over those of a file. What is wrong in the file does not count.</summary>
    /// <param name="json">The text of the file.</param>
    /// <param name="args">The command line, which is right.</param>
    /// <returns>The options.</returns>
    public static GalleryOptions Combine(string json, ReadOnlySpan<string> args)
    {
        var all = new List<string>();
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var (name, option) in s_options)
                {
                    if (document.RootElement.TryGetProperty(name, out var value) && GalleryOptions.TryParse([option, value.ToString()], out _, out _))
                    {
                        all.AddRange([option, value.ToString()]);
                    }
                }

                foreach (var (name, with, option) in s_switches)
                {
                    if (document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == with)
                    {
                        all.Add(option);
                    }
                }
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // Also a text that is no Unicode. The sample Settings says so on its page.
        }

        all.AddRange(args);
        GalleryOptions.TryParse([.. all], out var options, out _);
        return options;
    }
}
