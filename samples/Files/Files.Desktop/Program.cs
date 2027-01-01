// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Shell;
using Files.Sources;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

var (isPractice, folder) = (false, (string?)null);
var start = new SampleStart(args);
var commandApp = new CommandApp("files", "Sample file manager")
{
    new CommandUsage(),
    "",
    "Options:",
    { "practice", "Play a disk in memory, so your files are safe", (bool v) => isPractice = v },
    start.Options,
    "",
    "Arguments:",
    { "<folder>?", "Folder to open", v => folder = v is null ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(v)), Validate.DirectoryExists() },
    (_, _) => start.RunAsync(new ApplicationInfo { AppId = "io.xenoatom.ui.samples.files", Name = "Files" }, () =>
    {
        var application = Application.Current;
        IFileSource source = isPractice ? PracticeFiles.CreateSample(application.TimeProvider) : new ComputerFiles(application.Trash, folder);

        // The practice disk is a new one with each start, so there is nothing to remember.
        var store = !isPractice && application.Identity?.SettingsFolder is { } own ? new FileStore(Path.Combine(own, "files.json")) : null;
        return FilesWindow.Create(source, store, folder);
    })
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
