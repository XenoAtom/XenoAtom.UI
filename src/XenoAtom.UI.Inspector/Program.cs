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
using XenoAtom.UI.Tools;

Desktop.UseParentConsole();

string? app = null;
string? starter = null;
var isSoftware = false;
var waits = false;

var commandApp = new CommandApp("xenoatom-ui-inspector", "Shows a running XenoAtom.UI application or a recording.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "software", "Draws with the processor.", v => isSoftware = v is not null },
    { "wait", "Keeps the terminal until the window closes.", v => waits = v is not null },
    { $"{ToolStart.WordOption}=", "The first of the two processes of the inspector.", v => starter = v, true },
    new HelpOption(),
    new VersionOption(),
    "",
    "Arguments:",
    { "<target>?", "The name of a running app, the number of its process, or a recording file.", v => app = v },
    (_, _) => waits || starter is not null || ToolStart.IsStartedByAgent
        ? ValueTask.FromResult(Show())
        // The other process starts in another folder.
        : new ValueTask<int>(ToolStart.RunApartAsync([.. args.Select(argument => argument == app && File.Exists(argument) ? Path.GetFullPath(argument) : argument)])),
};

return await commandApp.RunAsync(args).ConfigureAwait(false);

int Show()
{
    var info = new ApplicationInfo { AppId = "io.xenoatom.ui.inspector", Name = "XenoAtom.UI Inspector" };
    return ToolStart.Run(starter, (isSoftware ? Desktop.Software : Desktop.Default).WithScreenReaders(), info, () =>
    {
#if DEBUG
        // An agent can look at the inspector too.
        McpEndpoint.Start(Application.Current);
#endif
        return new InspectorWindow(new LocalAppSource(RunningApp.DefaultFolder), app).Window;
    });
}
