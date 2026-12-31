// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Sdl;

Application.Run(Desktop.Vulkan, static () => new Window("Area")
{
    Content = new VStack(new TextBox { Name = "Title" }, new TextArea { Name = "Text" }),
});
