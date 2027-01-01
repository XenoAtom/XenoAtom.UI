// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using WindowsSample;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
#if DEBUG
using XenoAtom.UI.Mcp;
#endif
using XenoAtom.UI.Sdl;
using XenoAtom.UI.Tools;

Desktop.UseParentConsole();
var renderer = RendererKind.Default;

var commandApp = new CommandApp("Windows", "Sample with each kind of window")
{
    new CommandUsage(),
    "",
    "Options:",
    { "r|renderer=", $"Draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}", (EnumWrapper<RendererKind> v) => renderer = v },
    new HelpOption(),
    (_, _) =>
    {
        // With an id, windows come back to where they were.
        var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.windows", Name = "Windows" };
        Application.Run(renderer.CreatePlatform(), info, static () =>
        {
#if DEBUG
            McpEndpoint.Start(Application.Current);
#endif
            return MainWindow.Create();
        });
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
