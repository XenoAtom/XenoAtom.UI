// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Model;
using SystemApp.Shell;
using SystemApp.Sources;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;
#if DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif

// system-app [--practice] [--software]
var (isPractice, isSoftware) = (false, false);
foreach (var arg in args)
{
    switch (arg)
    {
        case "--practice":
            isPractice = true;
            break;
        case "--software":
            isSoftware = true;
            break;
        default:
            Console.Error.WriteLine($"{arg} is no option.\nsystem-app [--practice] [--software]");
            return 1;
    }
}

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
return 0;
