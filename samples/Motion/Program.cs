// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using MotionSample;
using XenoAtom.UI;
using XenoAtom.UI.Sdl;
#if DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif

#if DEBUG
Desktop.UseParentConsole();
#endif
Application.Run(Desktop.Default, static () =>
{
#if DEBUG
    // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
    McpEndpoint.Start(Application.Current);
    AppInspector.Get(Application.Current).OverlayKey = Key.F12;
#endif
    return MainWindow.Create();
});
