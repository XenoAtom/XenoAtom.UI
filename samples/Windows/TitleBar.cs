// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace WindowsSample;

/// <summary>A title that the application draws. The system moves the window with it. What is on it, such as a button, is used as always.</summary>
internal sealed class TitleBar : Visual
{
    public TitleBar(Visual content)
    {
        (Height, HorizontalAlignment) = (36, HorizontalAlignment.Stretch);
        AddChild(content);
    }

    protected override bool IsPointerTarget => true;

    protected override WindowPart? WindowPart => XenoAtom.UI.Hosting.WindowPart.Title;

    public static Window CreateWindow()
    {
        var window = new Window("With its own title") { Width = 520, Height = 120, FrameKind = WindowFrameKind.Content };
        var last = new State<string>("Drag the title, and click it twice.");
        var menu = Popups.CreateMenu(last);
        var menuButton = new Button("Menu").Kind(ButtonKind.Quiet);
        menuButton.Click(() => menu.Open(menuButton));
        var buttons = new HStack(new TextBlock("With its own title"), menuButton).Spacing(8);
        if (!OperatingSystem.IsMacOS())
        {
            // macOS draws its own three buttons.
            buttons.Add(new Button("Hide").Kind(ButtonKind.Quiet).Click(() => window.State = WindowState.Hidden));
            buttons.Add(new Button("Large").Kind(ButtonKind.Quiet).Click(() => window.State ^= WindowState.Maximized));
            buttons.Add(new Button("Close").Kind(ButtonKind.Quiet).Click(window.RequestClose));
        }

        window.Content = new VStack(new TitleBar(buttons), new Plate(new TextBlock(() => last.Value)).Padding(16).HorizontalAlignment(HorizontalAlignment.Stretch)).HorizontalAlignment(HorizontalAlignment.Stretch);
        return window;
    }

    protected override void OnArrange(ArrangeContext context)
    {
        foreach (var child in Children)
        {
            context.Arrange(child, context.Bounds.Deflate(new InsetsF64(Window!.SystemButtons.Right + 12, 2, 4, 2)));
        }
    }

    protected override void OnRender(DrawContext context)
    {
        context.Fill(context.Bounds, ThemeColor.PlateLow);
        base.OnRender(context);
    }
}
