// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Shell;
using Editor.Sources;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

var (isPractice, folder) = (false, (string?)null);
var start = new SampleStart(args);
var commandApp = new CommandApp("editor", "Sample code editor")
{
    new CommandUsage(),
    "",
    "Options:",
    { "practice", "Play a project in memory, so your files are safe", (bool v) => isPractice = v },
    start.Options,
    "",
    "Arguments:",
    { "<folder>?", "Folder to open", v => folder = v is null ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(v)), Validate.DirectoryExists() },
    (_, _) => start.RunAsync(new ApplicationInfo { AppId = "io.xenoatom.ui.samples.editor", Name = "Editor" }, () =>
    {
        var application = Application.Current;
        if (isPractice)
        {
            return EditorWindow.Create(PracticeDisk.CreateSample(application.TimeProvider, out var project), store: null, project);
        }

        var store = application.Identity?.SettingsFolder is { } own ? new EditorStore(own) : null;
        return EditorWindow.Create(new ComputerDisk(application.Trash), store, folder);
    })
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
