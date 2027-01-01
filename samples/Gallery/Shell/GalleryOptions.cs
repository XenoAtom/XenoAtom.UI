// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;

namespace Gallery.Shell;

/// <summary>What the command line says, such as <c>gallery --page Button --theme Aubade</c>.</summary>
internal sealed record GalleryOptions
{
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

    public static CommandApp CreateCommandApp(Func<GalleryOptions, ValueTask<int>>? action = null) => CreateCommandAppCore(action).App;

    public static bool TryParse(ReadOnlySpan<string> args, out GalleryOptions options, [NotNullWhen(false)] out string? error)
    {
        var (app, getOptions) = CreateCommandAppCore(action: null);
        var result = app.Parse(args.ToArray());
        if (result.HasErrors)
        {
            options = new GalleryOptions();
            error = result.Errors[0].Message;
            return false;
        }

        options = getOptions();
        error = null;
        return true;
    }

    private static (CommandApp App, Func<GalleryOptions> GetOptions) CreateCommandAppCore(Func<GalleryOptions, ValueTask<int>>? action)
    {
        var options = new GalleryOptions();
        var app = new CommandApp("gallery", "Interactive gallery of XenoAtom.UI controls and themes.")
        {
            new CommandUsage(),
            "",
            "Options:",
            { "page=", "Opens the specified {PAGE} on startup.", v => options = options with { Page = PageList.Find(v)!.Name }, Validate.That<string>(v => PageList.Find(v) is not null, "Unknown page."), false },
            { "theme=", $"Sets the theme ({EnumNames<ThemeChoice>()}).", v => options = options with { Theme = ParseEnum<ThemeChoice>(v) }, EnumValidator<ThemeChoice>(), false },
            { "accent=", "Sets the accent {COLOR}.", v => options = options with { Accent = FindAccent(v)! }, Validate.That<string>(v => FindAccent(v) is not null, $"The accent must be one of: {string.Join(", ", GalleryLook.Accents.Select(static a => a.Name))}."), false },
            { "density=", $"Sets the layout density ({EnumNames<Density>()}).", v => options = options with { Density = ParseEnum<Density>(v) }, EnumValidator<Density>(), false },
            { "text=", "Sets the text size in {PERCENT} (50..300).", (int v) => options = options with { TextSize = v }, Validate.Range(50, 300) },
            { "skin=", $"Sets the skin ({EnumNames<SkinChoice>()}).", v => options = options with { Skin = ParseEnum<SkinChoice>(v) }, EnumValidator<SkinChoice>(), false },
            { "speed=", "Sets animation speed in {PERCENT} (5..400).", (int v) => options = options with { Speed = v }, Validate.Range(5, 400) },
            { "still", "Disables control animations.", _ => options = options with { MovesControls = false } },
            { "softscroll", "Enables smooth scrolling for wheel and keyboard.", _ => options = options with { HasSoftScrolling = true } },
            { "motion=", $"Sets motion preference ({EnumNames<MotionChoice>()}).", v => options = options with { Motion = ParseEnum<MotionChoice>(v) }, EnumValidator<MotionChoice>(), false },
            { "rtl", "Uses right-to-left layout.", _ => options = options with { IsRightToLeft = true } },
            { "frame=", "Sets the window frame (Content, System).", v => options = options with { Frame = ParseEnum<WindowFrameKind>(v) }, Validate.That<string>(v => TryRead<WindowFrameKind>(v, out var frame) && frame != WindowFrameKind.None, "The frame must be Content or System."), false },
            { "software", "Draws with the CPU.", _ => options = options with { IsSoftware = true } },
            new HelpOption(),
            (_, _) => action is null ? ValueTask.FromResult(0) : action(options),
        };
        return (app, () => options);
    }

    private static string? FindAccent(string value)
        => Array.Find(GalleryLook.Accents, accent => accent.Name.Equals(value, StringComparison.OrdinalIgnoreCase)) is { Name: { } accent } ? accent : null;

    private static string EnumNames<T>()
        where T : struct, Enum
        => string.Join(", ", Enum.GetNames<T>());

    private static OptionValidator<string> EnumValidator<T>()
        where T : struct, Enum
        => Validate.That<string>(static v => TryRead<T>(v, out _), $"The value must be one of: {EnumNames<T>()}.");

    private static T ParseEnum<T>(string text)
        where T : struct, Enum
        => Enum.Parse<T>(text, ignoreCase: true);

    // Only the names. .NET also takes numbers, and several names at once.
    private static bool TryRead<T>(string text, out T value)
        where T : struct, Enum
    {
        value = default;
        return Array.Exists(Enum.GetNames<T>(), name => name.Equals(text, StringComparison.OrdinalIgnoreCase)) && Enum.TryParse(text, ignoreCase: true, out value);
    }
}
