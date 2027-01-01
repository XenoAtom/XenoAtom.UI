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

Desktop.UseParentConsole();
var isSoftware = false;

var commandApp = new CommandApp("Windows", "Window types and behaviors sample.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "software", "Draws with the CPU.", _ => isSoftware = true },
    new HelpOption(),
    (_, _) =>
    {
        // With an id, windows come back to where they were.
        var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.windows", Name = "Windows" };
        Application.Run(isSoftware ? Desktop.Software : Desktop.Default, info, static () =>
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
