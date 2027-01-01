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
var renderer = RendererKind.Default;
var waits = false;

var commandApp = new CommandApp("xenoatom-ui-inspector", "Look into a running app of XenoAtom.UI, or into a recording")
{
    new CommandUsage(),
    "",
    "Options:",
    { "r|renderer=", $"Draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}", (EnumWrapper<RendererKind> v) => renderer = v },
    { "wait", "Keep the terminal until the window closes", (bool v) => waits = v },
    { $"{ToolStart.WordOption}=", "Word of the process that has started this one", v => starter = v, true },
    new HelpOption(),
    new VersionOption(),
    "",
    "Arguments:",
    { "<target>?", "Name of a running app, number of its process, or file with a recording. Without it, the only app that runs or a list", v => app = v },
    (_, _) =>
    {
        if (app is not null && !File.Exists(app) && !RunningApp.Find(RunningApp.DefaultFolder).Any(running => InspectorWindow.IsWanted(running, app)))
        {
            throw new CommandException($"There is no running app and no file `{app}`.");
        }

        if (waits || starter is not null || ToolStart.IsStartedByAgent)
        {
            return ValueTask.FromResult(Show());
        }

        // The other process starts in another folder.
        string[] target = app is null ? [] : ["--", File.Exists(app) ? Path.GetFullPath(app) : app];
        return new ValueTask<int>(ToolStart.RunApartAsync([$"--renderer={renderer}", .. target]));
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);

int Show()
{
    var info = new ApplicationInfo { AppId = "io.xenoatom.ui.inspector", Name = "XenoAtom.UI Inspector" };
    return ToolStart.Run(starter, renderer.CreatePlatform().WithScreenReaders(), info, () =>
    {
#if DEBUG
        // An agent can look at the inspector too.
        McpEndpoint.Start(Application.Current);
#endif
        return new InspectorWindow(new LocalAppSource(RunningApp.DefaultFolder), app).Window;
    });
}
