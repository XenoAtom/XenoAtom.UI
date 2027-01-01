// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Stations;
using XenoAtom.CommandLine;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

var start = new SampleStart(args);
var commandApp = new CommandApp("Stations", "Sample with six faults, to find them with the tools")
{
    new CommandUsage(),
    "",
    "Options:",
    start.Options,
    (_, _) => start.RunAsync(new ApplicationInfo { AppId = "io.xenoatom.ui.samples.stations", Name = "Stations" }, MainWindow.Create)
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
