// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Shell;
using Settings.Sources;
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
string? page = null, folder = null;
var isSoftware = false;

var commandApp = new CommandApp("settings", "Settings sample application.")
{
    new CommandUsage(),
    "",
    "Options:",
    { "page=", "Opens the specified {PAGE}, such as practice.network.", v => page = v },
    { "folder=", "Uses {FOLDER} for the settings files.", v => folder = v },
    { "software", "Draws with the CPU.", _ => isSoftware = true },
    new HelpOption(),
    (_, _) =>
    {
        var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.settings", Name = "Settings" };
        Application.Run((isSoftware ? Desktop.Software : Desktop.Default).WithScreenReaders(), info, () =>
        {
            var application = Application.Current;
#if DEBUG
            // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
            McpEndpoint.Start(application);
            AppInspector.Get(application).OverlayKey = Key.F12;
#endif

            // The gallery is another app, so its file is in the folder beside.
            var own = folder ?? application.Identity?.SettingsFolder ?? Path.Combine(Path.GetTempPath(), "io.xenoatom.ui.samples.settings");
            var gallery = folder ?? Path.Combine(Path.GetDirectoryName(own)!, "io.xenoatom.ui.samples.gallery");
            var files = new FileSettings(
                new SettingsFile(Schemas.Read("look"), Path.Combine(own, "look.json"), "This computer"),
                new SettingsFile(Schemas.Read("gallery"), Path.Combine(gallery, "gallery.json"), "This computer"));
            return SettingsWindow.Create(new SeveralSettings(files, PracticeSettings.CreateMachine(application.TimeProvider)), ReadLook(files), page);
        });
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);

// The first frame has the look already. When the file cannot be read, the page says why.
static SettingsLook ReadLook(FileSettings files)
{
    try
    {
        return SettingsLook.Read(files.Read(SettingsLook.Group));
    }
    catch (SettingsException)
    {
        return new SettingsLook();
    }
}
