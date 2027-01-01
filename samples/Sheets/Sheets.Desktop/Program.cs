// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using Sheets.Shell;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

var start = new SampleStart(args);
var commandApp = new CommandApp("sheets", "Sample spreadsheet")
{
    new CommandUsage(),
    "",
    "Options:",
    start.Options,
    (_, _) => start.RunAsync(new ApplicationInfo { AppId = "io.xenoatom.ui.samples.sheets", Name = "Sheets" }, static () => SheetsWindow.Create(SampleBook.Create(Application.Current.TimeProvider), SampleBook.Name))
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
