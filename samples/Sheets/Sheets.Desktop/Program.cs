// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using Sheets.Shell;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;
using XenoAtom.UI.Tools;
#if DEBUG
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif

Desktop.UseParentConsole();
var renderer = RendererKind.Default;

var commandApp = new CommandApp("sheets", "Sample spreadsheet")
{
    new CommandUsage(),
    "",
    "Options:",
    { "r|renderer=", $"Draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}", (EnumWrapper<RendererKind> v) => renderer = v },
    new HelpOption(),
    (_, _) =>
    {
        var info = new ApplicationInfo { AppId = "io.xenoatom.ui.samples.sheets", Name = "Sheets" };
        Application.Run(renderer.CreatePlatform().WithScreenReaders(), info, () =>
        {
            var application = Application.Current;
#if DEBUG
            // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
            McpEndpoint.Start(application);
            AppInspector.Get(application).OverlayKey = Key.F12;
#endif
            return SheetsWindow.Create(SampleBook.Create(application.TimeProvider), SampleBook.Name);
        });
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
