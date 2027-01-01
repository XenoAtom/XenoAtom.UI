// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Shell;
using Files.Sources;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;
#if DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif

Desktop.UseParentConsole();
var (isPractice, isSoftware, folder) = (false, false, (string?)null);

var commandApp = new CommandApp("files", "File manager sample application.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "practice", "Opens a sample disk in memory.", _ => isPractice = true },
    { "software", "Draws with the CPU.", _ => isSoftware = true },
    new HelpOption(),
    "",
    "Arguments:",
    { "<folder>?", "The folder to open.", v => folder = v, Validate.DirectoryExists(), false },
    (_, _) =>
    {
        var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.files", Name = "Files" };
        Application.Run((isSoftware ? Desktop.Software : Desktop.Default).WithScreenReaders(), info, () =>
        {
            var application = Application.Current;
#if DEBUG
            // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
            McpEndpoint.Start(application);
            AppInspector.Get(application).OverlayKey = Key.F12;
#endif
            IFileSource source = isPractice ? PracticeFiles.CreateSample(application.TimeProvider) : new ComputerFiles(application.Trash, folder);

            // The practice disk is a new one with each start, so there is nothing to remember.
            var store = !isPractice && application.Identity?.SettingsFolder is { } own ? new FileStore(Path.Combine(own, "files.json")) : null;
            return FilesWindow.Create(source, store, folder);
        });
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
