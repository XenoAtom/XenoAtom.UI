// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
#if DEBUG
using XenoAtom.UI.Mcp;
#endif
using XenoAtom.UI.Sdl;

Application.Run(Desktop.Vulkan, static () =>
{
#if DEBUG
    McpEndpoint.Start(Application.Current);
#endif
    var count = new State<int>(0);
    return new Window("Counter")
    {
        Width = 320,
        Height = 160,
        Content = new VStack(
            new TextBlock(() => $"Clicked {count.Value} times"),
            new Button("Click").Primary().Click(() => count.Value++)).Spacing(12).Padding(16),
    };
});
