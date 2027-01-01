// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.CommandLine;
using XenoAtom.Drawing;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
#if DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
#endif
#if DEBUG || DEMO
using XenoAtom.UI.Mcp;
#endif
using XenoAtom.UI.Sdl;

namespace XenoAtom.UI.Tools;

/// <summary>The start of a sample: the options that all of them have, and the window.</summary>
/// <remarks>
/// The packages in <c>src/Demos</c> compile the same programs with <c>DEMO</c>. They give the terminal back when the window is open, and let an agent see the app when the person asks for it.
/// </remarks>
internal sealed class SampleStart
{
    private RendererKind _renderer;
#if DEMO
    private readonly string[] _args;
    private bool _hasAgent;
    private bool _waits;
    private string? _starter;
#endif

    /// <summary>Begins with the command line of the program.</summary>
    public SampleStart(string[] args)
    {
        Desktop.UseParentConsole();
#if DEMO
        _args = args;
#endif
    }

    /// <summary>Gets the options of each sample. They come after its own.</summary>
    public CommandGroup Options => new()
    {
        { "r|renderer=", $"Draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}", (EnumWrapper<RendererKind> v) => _renderer = v },
#if DEMO
        { "agent", "Let an agent on this computer see and use the app, with XenoAtom.UI.Mcp.Tool", (bool v) => _hasAgent = v },
        { "wait", "Keep the terminal until the window closes", (bool v) => _waits = v },
        { $"{ToolStart.WordOption}=", "Word of the process that has started this one", v => _starter = v, true },
#endif
        new HelpOption(),
#if DEMO
        new VersionOption(),
#endif
    };

    /// <summary>Opens the window.</summary>
    /// <param name="info">The name of the app. It gets the icon of the program.</param>
    /// <param name="create">Creates the window.</param>
    /// <returns>The exit code.</returns>
    public ValueTask<int> RunAsync(ApplicationInfo info, Func<Window> create)
    {
#if DEMO
        if (!_waits && _starter is null && !ToolStart.IsStartedByAgent)
        {
            return new ValueTask<int>(ToolStart.RunApartAsync(_args));
        }
#endif
        info = info with { Icon = LoadIcon() };
        var platform = _renderer.CreatePlatform().WithScreenReaders();
#if DEMO
        return ValueTask.FromResult(ToolStart.Run(_starter, platform, info, () =>
        {
            if (_hasAgent)
            {
                McpEndpoint.Start(Application.Current);
            }

            return create();
        }));
#else
        Application.Run(platform, info, () =>
        {
#if DEBUG
            // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
            McpEndpoint.Start(Application.Current);
            AppInspector.Get(Application.Current).OverlayKey = Key.F12;
#endif
            return create();
        });
        return ValueTask.FromResult(0);
#endif
    }

    /// <summary>Reads the icon that <c>eng/site/Shots</c> has drawn. A package runs in <c>dotnet</c>, whose icon, or none, the task bar and the Dock would show otherwise.</summary>
    public static Bitmap LoadIcon()
    {
        using var stream = typeof(SampleStart).Assembly.GetManifestResourceStream("icon.png")!;
        var icon = Bitmap.Load(stream);
        if (!OperatingSystem.IsMacOS())
        {
            return icon;
        }

        // The icons of a Mac have more room around them. Without it this one would be the largest in the Dock.
        var room = icon.Width / 18;
        var frame = new PictureRecorder();
        frame.DrawImage(icon, RectF64.FromSize(room, room, icon.Width, icon.Height));
        return frame.ToBitmap(new Size32(icon.Width + (2 * room), icon.Height + (2 * room)), new RenderOptions());
    }
}
