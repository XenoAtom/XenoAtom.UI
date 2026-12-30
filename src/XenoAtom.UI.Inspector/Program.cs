// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Inspector.Views;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Sdl;

// xenoatom-ui-inspector [app] [--software]
string? app = null;
var isSoftware = false;
foreach (var arg in args)
{
    if (arg == "--software")
    {
        isSoftware = true;
    }
    else if (app is null && !arg.StartsWith('-'))
    {
        app = arg;
    }
    else
    {
        Console.Error.WriteLine($"{arg} is no option.\nxenoatom-ui-inspector [app | file] [--software]\n  app         the name of a running app or the number of its process\n  file        a recording\n  --software  draws with the processor");
        return 1;
    }
}

var info = new ApplicationInfo { AppId = "io.xenoatom.ui.inspector", Name = "XenoAtom.UI Inspector" };
Application.Run((isSoftware ? Desktop.Software : Desktop.Default).WithScreenReaders(), info, () =>
{
#if DEBUG
    // An agent can look at the inspector too.
    McpEndpoint.Start(Application.Current);
#endif
    return new InspectorWindow(new LocalAppSource(RunningApp.DefaultFolder), app).Window;
});
return 0;
