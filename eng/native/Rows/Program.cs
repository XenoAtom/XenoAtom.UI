// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Sdl;

Application.Run(Desktop.Vulkan, static () =>
{
    var items = new BindableList<string> { "One", "Two" };
    return new Window("Rows")
    {
        Content = new VStack(
            new ListView<string, string>(items, static item => item) { ItemText = static item => item },
            new TreeView<string, string>(items, static item => item, static _ => TreeItems<string>.None) { ItemText = static item => item }),
    };
});
