// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Sdl;

#if SOFTWARE
var platform = Desktop.Software;
#elif METAL
var platform = Desktop.Metal;
#else
var platform = Desktop.Default;
#endif
Application.Run(platform, static () =>
{
    var window = new Window("Frames");
    var frames = AppInspector.Get(Application.Current).Frames;
    frames.Listen();
    window.Content = new VStack(
        new Button("Print").Click(() => Console.WriteLine(frames.GetStatistics(window, TimeSpan.FromSeconds(2)).FrameTime.P99)),
        new Link("XenoAtom", new Uri("https://xenoatom.github.io")));
    return window;
});
