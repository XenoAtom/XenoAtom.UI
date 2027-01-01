// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Inspector.Views;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Sdl;

string? app = null;
var isSoftware = false;

var commandApp = new CommandApp("xenoatom-ui-inspector", "Shows a running XenoAtom.UI application or a recording.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "software", "Draws with the processor.", _ => isSoftware = true },
    new HelpOption(),
    new VersionOption(),
    "",
    "Arguments:",
    { "<target>?", "The name of a running app, the number of its process, or a recording file.", v => app = v },
    (_, _) =>
    {
        var info = new ApplicationInfo { AppId = "io.xenoatom.ui.inspector", Name = "XenoAtom.UI Inspector" };
        Application.Run((isSoftware ? Desktop.Software : Desktop.Default).WithScreenReaders(), info, () =>
        {
#if DEBUG
            // An agent can look at the inspector too.
            McpEndpoint.Start(Application.Current);
#endif
            return new InspectorWindow(new LocalAppSource(RunningApp.DefaultFolder), app).Window;
        });
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
