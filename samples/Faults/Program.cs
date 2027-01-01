// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Stations;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Sdl;
using XenoAtom.UI.Tools;
#if DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif

Desktop.UseParentConsole();
var renderer = RendererKind.Default;

var commandApp = new CommandApp("Stations", "Sample with six faults, to find them with the tools")
{
    new CommandUsage(),
    "",
    "Options:",
    { "r|renderer=", $"Draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}", (EnumWrapper<RendererKind> v) => renderer = v },
    new HelpOption(),
    (_, _) =>
    {
        Application.Run(renderer.CreatePlatform(), static () =>
        {
#if DEBUG
            // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
            McpEndpoint.Start(Application.Current);
            AppInspector.Get(Application.Current).OverlayKey = Key.F12;
#endif
            return MainWindow.Create();
        });
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
