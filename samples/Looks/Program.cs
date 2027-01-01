// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Looks;
using XenoAtom.CommandLine;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

var start = new SampleStart(args);
var commandApp = new CommandApp("Looks", "Sample with themes, skins and a renderer of its own")
{
    new CommandUsage(),
    "",
    "Options:",
    start.Options,
    (_, _) => start.RunAsync(new ApplicationInfo { AppId = "io.xenoatom.ui.samples.looks", Name = "Looks" }, MainWindow.Create)
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
