// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Stations;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Sdl;
#if DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif

Desktop.UseParentConsole();
var isSoftware = false;

var commandApp = new CommandApp("Stations", "Sample application with intentional faults for diagnostics.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "software", "Draws with the CPU.", _ => isSoftware = true },
    new HelpOption(),
    (_, _) =>
    {
        Application.Run(isSoftware ? Desktop.Software : Desktop.Default, static () =>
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
