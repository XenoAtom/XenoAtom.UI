// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Compare;
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Sdl;

if (Sample.UsesGpu(args))
{
    Application.Run(Desktop.Vulkan, () => MainWindow.Create(args));
}
else
{
    Application.Run(Desktop.Software, () => MainWindow.Create(args));
}

internal static class MainWindow
{
    public static Window Create(string[] args)
    {
        var name = new State<string>("");
        var rows = new BindableList<Row>(Sample.CreateRows());

        var tools = new HStack(
            new TextBox { Name = "Name", Width = 300 }.Text(name),
            new Button("Add"),
            new Button("Remove"),
            new CheckBox("Running")).Spacing(8);
        tools.Height = 48;
        tools.Padding = new InsetsF64(12, 8, 12, 8);

        var list = new ListView<Row, int>(rows, static r => r.Index)
        {
            ItemContent = static (r, _) =>
            {
                var row = new HStack(
                    new Square().Color(() => r.Value.Color),
                    new TextBlock(() => r.Value.Name) { Width = 160 },
                    new TextBlock(() => r.Value.Machine).Grow(1),
                    new TextBlock(() => r.Value.Memory)).Spacing(10);
                return row;
            },
            Name = "Services",
            Width = 500,
            RowHeight = 32,
        };

        var text = new TextArea { Name = "Notes", Text = Sample.CreateText(args), Margin = new InsetsF64(8, 0, 8, 0), WrapsLines = false };

        var status = new EdgeLayout()
            .Right(new Square { Color = Sample.CornerColor, Margin = new InsetsF64(0, 8, 8, 8) })
            .Center(new TextBlock("100,000 services") { Margin = new InsetsF64(12, 4, 0, 4) });
        status.Height = 28;

        return new Window("Compare")
        {
            Width = 1000,
            Height = 700,

            // The other apps have the title of the window manager, so this one takes it too.
            FrameKind = WindowFrameKind.System,
            Content = new EdgeLayout().Top(tools).Bottom(status).Left(list).Center(text),
        };
    }
}

internal sealed partial class Square : Visual
{
    [Bindable]
    public partial uint Color { get; set; }

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(12, 12));

    protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, new ThemeColor(XenoAtom.Drawing.Color.FromSrgb((byte)(Color >> 16), (byte)(Color >> 8), (byte)Color)));
}
