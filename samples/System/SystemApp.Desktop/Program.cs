// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Model;
using SystemApp.Shell;
using SystemApp.Sources;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;
#if DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif

Desktop.UseParentConsole();
var (isPractice, isSoftware) = (false, false);

var commandApp = new CommandApp("system-app", "System monitor sample application.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "practice", "Plays a machine with sample services in memory.", _ => isPractice = true },
    { "software", "Draws with the CPU.", _ => isSoftware = true },
    new HelpOption(),
    (_, _) =>
    {
        var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.system", Name = "System" };
        Application.Run((isSoftware ? Desktop.Software : Desktop.Default).WithScreenReaders(), info, () =>
        {
            var application = Application.Current;
#if DEBUG
            // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
            McpEndpoint.Start(application);
            AppInspector.Get(application).OverlayKey = Key.F12;
#endif
            ISystemSource source = isPractice ? new PracticeSource(application.TimeProvider) : new ComputerSource();
            return SystemWindow.Create(source);
        });
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
