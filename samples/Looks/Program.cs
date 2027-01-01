// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Looks;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Sdl;

Desktop.UseParentConsole();
var isSoftware = false;

var commandApp = new CommandApp("Looks", "Themes, skins, and custom renderers sample.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "software", "Draws with the CPU.", _ => isSoftware = true },
    new HelpOption(),
    (_, _) =>
    {
        Application.Run(isSoftware ? Desktop.Software : Desktop.Default, MainWindow.Create);
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
