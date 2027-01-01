// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Sdl;
using XenoAtom.UI.Tools;

Desktop.UseParentConsole();

var commandApp = GalleryOptions.CreateCommandApp(
    options => options.Waits || options.Starter is not null || ToolStart.IsStartedByAgent ? ValueTask.FromResult(Show(options)) : new ValueTask<int>(ToolStart.RunApartAsync(args)),
    "xenoatom-ui-demo-gallery");
return await commandApp.RunAsync(args).ConfigureAwait(false);

int Show(GalleryOptions options)
{
    var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.gallery", Name = "Gallery", Icon = SampleStart.LoadIcon() };
    return ToolStart.Run(options.Starter, options.Renderer.CreatePlatform().WithScreenReaders(), info, () =>
    {
        if (options.HasAgent)
        {
            McpEndpoint.Start(Application.Current);
        }

        return MainWindow.Create(GallerySettings.Read(args, options));
    });
}
