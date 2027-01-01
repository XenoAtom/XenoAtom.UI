// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using WindowsSample;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
#if DEBUG
using XenoAtom.UI.Mcp;
#endif
using XenoAtom.UI.Sdl;

// "software" draws with the CPU. With an id, windows come back to where they were.
var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.windows", Name = "Windows" };
Application.Run(args is ["software"] ? Desktop.Software : Desktop.Default, info, static () =>
{
#if DEBUG
    McpEndpoint.Start(Application.Current);
#endif
    return MainWindow.Create();
});
