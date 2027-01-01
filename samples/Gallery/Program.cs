// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;
using XenoAtom.UI.Tools;
#if DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif

Desktop.UseParentConsole();
var commandApp = GalleryOptions.CreateCommandApp(options =>
{
    var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.gallery", Name = "Gallery", Icon = SampleStart.LoadIcon() };
    Application.Run(options.Renderer.CreatePlatform().WithScreenReaders(), info, () =>
    {
#if DEBUG
        // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
        McpEndpoint.Start(Application.Current);
        AppInspector.Get(Application.Current).OverlayKey = Key.F12;
#endif
        return MainWindow.Create(GallerySettings.Read(args, options));
    });
    return ValueTask.FromResult(0);
});

return await commandApp.RunAsync(args).ConfigureAwait(false);
