// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Shell;
using Settings.Sources;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Tools;

string? page = null, folder = null;
var start = new SampleStart(args);
var commandApp = new CommandApp("settings", "Sample app with settings in forms")
{
    new CommandUsage(),
    "",
    "Options:",
    { "settings-folder=", "Keep the files of the settings in {FOLDER}", v => folder = v is null ? null : Path.GetFullPath(v) },
    start.Options,
    "",
    "Arguments:",
    { "<page>?", "Page to open, such as practice.network", v => page = v, Validate.OneOf(SettingsWindow.Pages) },
    (_, _) => start.RunAsync(new ApplicationInfo { AppId = "io.xenoatom.ui.samples.settings", Name = "Settings" }, () =>
    {
        // The gallery is another app, so its file is in the folder beside.
        var application = Application.Current;
        var own = folder ?? application.Identity?.SettingsFolder ?? Path.Combine(Path.GetTempPath(), "io.xenoatom.ui.samples.settings");
        var gallery = folder ?? Path.Combine(Path.GetDirectoryName(own)!, "io.xenoatom.ui.samples.gallery");
        var files = new FileSettings(
            new SettingsFile(Schemas.Read("look"), Path.Combine(own, "look.json"), "This computer"),
            new SettingsFile(Schemas.Read("gallery"), Path.Combine(gallery, "gallery.json"), "This computer"));
        return SettingsWindow.Create(new SeveralSettings(files, PracticeSettings.CreateMachine(application.TimeProvider)), ReadLook(files), page);
    })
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
