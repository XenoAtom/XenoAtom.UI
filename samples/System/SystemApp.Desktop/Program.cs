// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Model;
using SystemApp.Shell;
using SystemApp.Sources;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

var isPractice = false;
var start = new SampleStart(args);
var commandApp = new CommandApp("system-app", "Sample monitor for processes and services")
{
    new CommandUsage(),
    "",
    "Options:",
    { "practice", "Play a machine with services in memory", (bool v) => isPractice = v },
    start.Options,
    (_, _) => start.RunAsync(new ApplicationInfo { AppId = "io.xenoatom.ui.samples.system", Name = "System" }, () =>
    {
        ISystemSource source = isPractice ? new PracticeSource(Application.Current.TimeProvider) : new ComputerSource();
        return SystemWindow.Create(source);
    })
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
