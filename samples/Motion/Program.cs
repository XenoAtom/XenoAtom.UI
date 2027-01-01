// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using MotionDemo;
using XenoAtom.CommandLine;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

var start = new SampleStart(args);
var commandApp = new CommandApp("Motion", "Sample with everything that moves")
{
    new CommandUsage(),
    "",
    "Options:",
    start.Options,
    (_, _) => start.RunAsync(new ApplicationInfo { AppId = "io.xenoatom.ui.samples.motion", Name = "Motion" }, MainWindow.Create)
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
