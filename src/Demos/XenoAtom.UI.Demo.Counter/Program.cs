// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Counter;
using XenoAtom.CommandLine;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

// The sample has no command line, so that it stays as short as the guide shows it.
var start = new SampleStart(args);
var commandApp = new CommandApp("counter", "Smallest sample")
{
    new CommandUsage(),
    "",
    "Options:",
    start.Options,
    (_, _) => start.RunAsync(new ApplicationInfo { AppId = "io.xenoatom.ui.samples.counter", Name = "Counter" }, MainWindow.Create)
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
