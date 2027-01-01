// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

namespace Gallery.Shell;

/// <summary>What the command line says, such as <c>gallery button --theme aubade</c>.</summary>
internal sealed record GalleryOptions
{
    private static readonly string s_accents = string.Join(", ", GalleryLook.Accents.Select(static accent => accent.Name));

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

    public RendererKind Renderer { get; init; }

    /// <summary>Gets whether an agent can see and use the gallery. Only the package has an option for it: during development an agent always can.</summary>
    public bool HasAgent { get; init; }

    /// <summary>Gets whether the package keeps the terminal until the window closes.</summary>
    public bool Waits { get; init; }

    /// <summary>Gets the word of the process that has started the package once more, or <see langword="null"/>.</summary>
    public string? Starter { get; init; }

    /// <summary>Creates the command line.</summary>
    /// <param name="action">What to do with the options.</param>
    /// <param name="tool">The name of the command of the package, which has more options, or <see langword="null"/>.</param>
    public static CommandApp CreateCommandApp(Func<GalleryOptions, ValueTask<int>>? action = null, string? tool = null) => CreateCommandAppCore(action, tool).App;

    public static bool TryParse(ReadOnlySpan<string> args, out GalleryOptions options, [NotNullWhen(false)] out string? error)
    {
        var (app, getOptions) = CreateCommandAppCore(action: null, tool: "gallery");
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

    private static (CommandApp App, Func<GalleryOptions> GetOptions) CreateCommandAppCore(Func<GalleryOptions, ValueTask<int>>? action, string? tool)
    {
        var options = new GalleryOptions();
        var app = new CommandApp(tool ?? "gallery", "All controls of XenoAtom.UI, to try")
        {
            new CommandUsage(),
            "",
            "Options:",
            { "theme=", $"Set the theme: {EnumWrapper<ThemeChoice>.Names}", (EnumWrapper<ThemeChoice> v) => options = options with { Theme = v } },
            { "accent=", $"Set the accent {{COLOR}}: {s_accents}", v => options = options with { Accent = FindAccent(v!) } },
            { "density=", $"Set the space between things: {EnumWrapper<Density>.Names}", (EnumWrapper<Density> v) => options = options with { Density = v } },
            { "text-size=", "Set the size of texts in {PERCENT}, from 50 to 300", (int v) => options = options with { TextSize = v }, Validate.Range(50, 300) },
            { "skin=", $"Set the skin: {EnumWrapper<SkinChoice>.Names}", (EnumWrapper<SkinChoice> v) => options = options with { Skin = v } },
            { "right-to-left", "Lay out from right to left", (bool v) => options = options with { IsRightToLeft = v } },
            { "motion=", $"Set how much moves: {EnumWrapper<MotionChoice>.Names}", (EnumWrapper<MotionChoice> v) => options = options with { Motion = v } },
            { "speed=", "Set the speed of what moves in {PERCENT}, from 5 to 400", (int v) => options = options with { Speed = v }, Validate.Range(5, 400) },
            { "no-control-motion", "Keep controls from gliding and fading", (bool v) => options = options with { MovesControls = !v } },
            { "soft-scroll", "Scroll softly with the wheel and the keys", (bool v) => options = options with { HasSoftScrolling = v } },
            { "frame=", "Set who draws the frame of the window: Content, System", (EnumWrapper<WindowFrameKind> v) => options = options with { Frame = v }, Validate.OneOf<EnumWrapper<WindowFrameKind>>(WindowFrameKind.Content, WindowFrameKind.System) },
            { "r|renderer=", $"Draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}", (EnumWrapper<RendererKind> v) => options = options with { Renderer = v } },
        };
        if (tool is not null)
        {
            app.Add("agent", "Let an agent on this computer see and use the gallery, with XenoAtom.UI.Mcp.Tool", (bool v) => options = options with { HasAgent = v });
            app.Add("wait", "Keep the terminal until the window closes", (bool v) => options = options with { Waits = v });
            app.Add("starter=", "Word of the process that has started this one", v => options = options with { Starter = v }, true);
        }

        app.Add(new HelpOption());
        if (tool is not null)
        {
            app.Add(new VersionOption());
        }

        app.Add("");
        app.Add("Arguments:");
        app.Add("<page>?", "Page to open, such as button or \"combo box\"", v => options = options with { Page = v is null ? null : FindPage(v) });
        app.Add("");
        app.Add("Examples:");
        app.Add($"  {app.Name} button --theme aubade");
        app.Add($"  {app.Name} --renderer software");
        app.Add((_, _) => action is null ? ValueTask.FromResult(0) : action(options));
        return (app, () => options);
    }

    private static string FindPage(string value)
        => PageList.Find(value)?.Name ?? throw new CommandException($"There is no page `{value}`.");

    private static string FindAccent(string value)
        => Array.Find(GalleryLook.Accents, accent => accent.Name.Equals(value, StringComparison.OrdinalIgnoreCase)) is { Name: { } accent }
            ? accent
            : throw new CommandOptionException($"The accent must be one of: {s_accents}.", "accent");
}
