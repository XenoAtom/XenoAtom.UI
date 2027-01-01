// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.RegularExpressions;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Sdl;
using XenoAtom.UI.Tools;

Desktop.UseParentConsole();

// XenoAtom.CommandLine ignores the value of an option that has none, so "--agent=false" would let an agent in. Remove this when a version of it refuses such a value.
if (args.Any(static argument => Regex.IsMatch(argument, "^(--?|/)agent[=:]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)))
{
    Console.Error.WriteLine("xenoatom-ui-gallery: The option `--agent` has no value. Leave it out, and no agent can see the gallery.");
    return 1;
}

var commandApp = GalleryOptions.CreateCommandApp(
    options => options.Waits || options.Starter is not null || ToolStart.IsStartedByAgent ? ValueTask.FromResult(Show(options)) : new ValueTask<int>(ToolStart.RunApartAsync(args)),
    "xenoatom-ui-gallery");
return await commandApp.RunAsync(args).ConfigureAwait(false);

int Show(GalleryOptions options)
{
    var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.gallery", Name = "Gallery" };
    return ToolStart.Run(options.Starter, (options.IsSoftware ? Desktop.Software : Desktop.Default).WithScreenReaders(), info, () =>
    {
        if (options.HasAgent)
        {
            McpEndpoint.Start(Application.Current);
        }

        return MainWindow.Create(GallerySettings.Read(args, options));
    });
}
