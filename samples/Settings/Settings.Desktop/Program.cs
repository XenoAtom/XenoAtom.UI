// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Shell;
using Settings.Sources;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;
#if DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif

// settings [--page practice.network] [--folder <folder for the files>] [--software]
string? page = null, folder = null;
var isSoftware = false;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--software":
            isSoftware = true;
            break;
        case "--page" when i + 1 < args.Length:
            page = args[++i];
            break;
        case "--folder" when i + 1 < args.Length:
            folder = args[++i];
            break;
        default:
            Console.Error.WriteLine($"{args[i]} is no option, or it needs a value.\nsettings [--page practice.network] [--folder <folder for the files>] [--software]");
            return 1;
    }
}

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
return 0;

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
