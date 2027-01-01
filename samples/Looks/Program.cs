// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Looks;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Sdl;
using XenoAtom.UI.Tools;

Desktop.UseParentConsole();
var renderer = RendererKind.Default;

var commandApp = new CommandApp("Looks", "Sample with themes, skins and a renderer of its own")
{
    new CommandUsage(),
    "",
    "Options:",
    { "r|renderer=", $"Draw with {{RENDERER}}: {EnumWrapper<RendererKind>.Names}", (EnumWrapper<RendererKind> v) => renderer = v },
    new HelpOption(),
    (_, _) =>
    {
        Application.Run(renderer.CreatePlatform(), MainWindow.Create);
        return ValueTask.FromResult(0);
    }
};

return await commandApp.RunAsync(args).ConfigureAwait(false);
