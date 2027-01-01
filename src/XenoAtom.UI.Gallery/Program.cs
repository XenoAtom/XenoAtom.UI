// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using GalleryTool;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Sdl;

Desktop.UseParentConsole();

var commandApp = GalleryOptions.CreateCommandApp(
    options => options.Waits ? ValueTask.FromResult(Show(options)) : new ValueTask<int>(DetachedStart.RunAsync(args)),
    "xenoatom-ui-gallery");
return await commandApp.RunAsync(args).ConfigureAwait(false);

int Show(GalleryOptions options)
{
    var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.gallery", Name = "Gallery" };
    var hasWindow = false;
    try
    {
        Application.Run((options.IsSoftware ? Desktop.Software : Desktop.Default).WithScreenReaders(), info, () =>
        {
            if (options.HasAgent)
            {
                McpEndpoint.Start(Application.Current);
            }

            var window = MainWindow.Create(GallerySettings.Read(args, options));
            DetachedStart.TellWhenOpen(Application.Current, window);
            hasWindow = true;
            return window;
        });
        return 0;
    }
    catch (SdlException exception) when (!hasWindow)
    {
        // Such as a terminal on a computer without a display.
        Console.Error.WriteLine($"No window can open here: {exception.Message}");
        return 1;
    }
}
