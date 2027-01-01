// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Shell;
using Editor.Sources;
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

var commandApp = new CommandApp("editor", "Code editor sample application.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "practice", "Opens a sample project in memory.", _ => isPractice = true },
    { "software", "Draws with the CPU.", _ => isSoftware = true },
    new HelpOption(),
    "",
    "Arguments:",
    { "<folder>?", "The folder to open.", v => folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(v)), Validate.DirectoryExists(), false },
    (_, _) =>
    {
        var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.editor", Name = "Editor" };
        Application.Run((isSoftware ? Desktop.Software : Desktop.Default).WithScreenReaders(), info, () =>
        {
            var application = Application.Current;
#if DEBUG
            // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
            McpEndpoint.Start(application);
            AppInspector.Get(application).OverlayKey = Key.F12;
#endif
            if (isPractice)
            {
                return EditorWindow.Create(PracticeDisk.CreateSample(application.TimeProvider, out var project), store: null, project);
            }

            var store = application.Identity?.SettingsFolder is { } own ? new EditorStore(own) : null;
            return EditorWindow.Create(new ComputerDisk(application.Trash), store, folder);
        });
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
