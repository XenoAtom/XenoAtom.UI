// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
#if DEMO
using XenoAtom.UI.Mcp;
#elif DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif
using XenoAtom.UI.Sdl;
using XenoAtom.UI.Tools;

// The package compiles this program too, with DEMO.
#if DEMO
const string? Tool = "xenoatom-ui-demo-gallery";
#else
const string? Tool = null;
#endif

Desktop.UseParentConsole();

var commandApp = GalleryOptions.CreateCommandApp(
    options => options.Waits || options.Starter is not null || ToolStart.StaysHere ? ValueTask.FromResult(Show(options)) : new ValueTask<int>(ToolStart.RunApartAsync(args)),
    Tool);
return await commandApp.RunAsync(args).ConfigureAwait(false);

int Show(GalleryOptions options)
{
    var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.gallery", Name = "Gallery", Icon = SampleStart.LoadIcon() };
    return ToolStart.Run(options.Starter, options.Renderer.CreatePlatform().WithScreenReaders(), info, () =>
    {
#if DEMO
        if (options.HasAgent)
        {
            McpEndpoint.Start(Application.Current);
        }
#elif DEBUG
        // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
        McpEndpoint.Start(Application.Current);
        AppInspector.Get(Application.Current).OverlayKey = Key.F12;
#endif
        return MainWindow.Create(GallerySettings.Read(args, options));
    });
}
