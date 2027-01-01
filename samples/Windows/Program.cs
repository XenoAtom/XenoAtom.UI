// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using WindowsDemo;
using XenoAtom.CommandLine;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

var start = new SampleStart(args);
var commandApp = new CommandApp("Windows", "Sample with each kind of window")
{
    new CommandUsage(),
    "",
    "Options:",
    start.Options,
    (_, _) => start.RunAsync(new ApplicationInfo { AppId = "io.xenoatom.ui.samples.windows", Name = "Windows" }, MainWindow.Create)
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
