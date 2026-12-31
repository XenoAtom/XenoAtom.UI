// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;

namespace Gallery.Shell;

/// <summary>What the command line says, such as <c>gallery --page Button --theme Aubade</c>.</summary>
internal sealed record GalleryOptions
{
    public const string Usage = """
        gallery [--page Button] [--theme System|Nocturne|Aubade|Marcato] [--accent Green] [--density Compact|Regular|Touch]
                [--text 150] [--skin Timbre|Draft] [--speed 50] [--still] [--softscroll] [--motion System|Full|Less]
                [--rtl] [--frame Content|System] [--software]
        """;

    /// <summary>Gets the first page, or <see langword="null"/> for the overview.</summary>
    public string? Page { get; init; }

    public ThemeChoice Theme { get; init; }

    public string Accent { get; init; } = GalleryLook.Accents[0].Name;

    public Density Density { get; init; } = Density.Regular;

    /// <summary>Gets the size of texts in percent.</summary>
    public int TextSize { get; init; } = 100;

    public SkinChoice Skin { get; init; }

    /// <summary>Gets how fast everything moves, in percent.</summary>
    public int Speed { get; init; } = 100;

    /// <summary>Gets whether controls glide and fade by themselves.</summary>
    public bool MovesControls { get; init; } = true;

    /// <summary>Gets whether the wheel and the keys scroll softly.</summary>
    public bool HasSoftScrolling { get; init; }

    public MotionChoice Motion { get; init; }

    public bool IsRightToLeft { get; init; }

    /// <summary>Gets who draws the title and the edges of the window: the gallery, or the system.</summary>
    public WindowFrameKind Frame { get; init; } = WindowFrameKind.Content;

    /// <summary>Gets whether the CPU draws, and not the GPU.</summary>
    public bool IsSoftware { get; init; }

    public static bool TryParse(ReadOnlySpan<string> args, out GalleryOptions options, [NotNullWhen(false)] out string? error)
    {
        (options, error) = (new GalleryOptions(), null);
        for (var i = 0; i < args.Length; i++)
        {
            var name = args[i];
            if (name is "--rtl" or "--software" or "--still" or "--softscroll")
            {
                options = name switch
                {
                    "--rtl" => options with { IsRightToLeft = true },
                    "--software" => options with { IsSoftware = true },
                    "--still" => options with { MovesControls = false },
                    _ => options with { HasSoftScrolling = true },
                };
                continue;
            }

            if (i + 1 == args.Length)
            {
                error = name.StartsWith("--", StringComparison.Ordinal) ? $"{name} needs a value." : $"{name} is no option.";
                return false;
            }

            var value = args[++i];
            var next = name switch
            {
                "--page" => PageList.Find(value) is { } page ? options with { Page = page.Name } : null,
                "--accent" => Array.Find(GalleryLook.Accents, accent => accent.Name.Equals(value, StringComparison.OrdinalIgnoreCase)) is { Name: { } accent } ? options with { Accent = accent } : null,
                "--theme" => TryRead<ThemeChoice>(value, out var theme) ? options with { Theme = theme } : null,
                "--density" => TryRead<Density>(value, out var density) ? options with { Density = density } : null,
                "--skin" => TryRead<SkinChoice>(value, out var skin) ? options with { Skin = skin } : null,
                "--motion" => TryRead<MotionChoice>(value, out var motion) ? options with { Motion = motion } : null,
                "--frame" => TryRead<WindowFrameKind>(value, out var frame) && frame != WindowFrameKind.None ? options with { Frame = frame } : null,
                "--text" => TryReadNumber(value, 50, 300, out var size) ? options with { TextSize = size } : null,
                "--speed" => TryReadNumber(value, 5, 400, out var speed) ? options with { Speed = speed } : null,
                _ => null,
            };
            if (next is null)
            {
                error = $"{name} {value} is not known.";
                return false;
            }

            options = next;
        }

        return true;
    }

    // Only the names. .NET also takes numbers, and several names at once.
    private static bool TryRead<T>(string text, out T value)
        where T : struct, Enum
    {
        value = default;
        return Array.Exists(Enum.GetNames<T>(), name => name.Equals(text, StringComparison.OrdinalIgnoreCase)) && Enum.TryParse(text, ignoreCase: true, out value);
    }

    private static bool TryReadNumber(string text, int min, int max, out int value)
        => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;
}
