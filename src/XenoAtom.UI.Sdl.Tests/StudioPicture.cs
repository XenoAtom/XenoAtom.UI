// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Studio;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Draws the 3D scene of the gallery with an engine, and checks what is seen.</summary>
internal static class StudioPicture
{
    private static readonly Size32 s_size = new(900, 560);

    /// <summary>With <c>XAUI_STUDIO=&lt;folder&gt;</c> the pictures stay there, to look at them.</summary>
    private static readonly string? s_folder = Environment.GetEnvironmentVariable("XAUI_STUDIO");

    /// <param name="name">The name of the engine.</param>
    /// <param name="create">Creates the engine.</param>
    /// <param name="options">The windows, with the GPU of the engine.</param>
    public static void Check(string name, Func<Action<StudioReport>, SceneEngine<StudioState>> create, TestOptions options)
    {
        StudioReport? report = null;
        var state = new State<StudioState>(new StudioState(StudioState.Items, 0, StudioState.Start, -55, true, true, Color.FromSrgb(0xEC, 0xEE, 0xF2), Color.FromSrgb(0x2F, 0x6B, 0xFF)));
        var view = new SceneView<StudioState>(() => state.Value, create(value => report = value)) { Width = s_size.Width, Height = s_size.Height, HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top };
        using var app = TestApplication.Show(view, options);
        app.Resize(new SizeF64(s_size.Width, s_size.Height));
        app.WaitUntil(() => report is not null);
        Assert.AreEqual(s_size, report!.Size);
        Assert.IsGreaterThan(10_000, report.Triangles);

        var light = Draw("light");
        Draw("all", state.Peek() with { Selected = -1, HasGrid = false });
        var dark = Draw("dark", state.Peek() with { Selected = 2, HasGrid = true, Background = Color.FromSrgb(0x15, 0x17, 0x1C) });

        // What the pointer finds is what the engine has drawn there.
        var aspect = (double)s_size.Width / s_size.Height;
        for (var i = 0; i < StudioState.Items.Length; i++)
        {
            var item = StudioState.Items[i];
            var (x, y) = state.Peek().Project(item.Center, aspect)!.Value;
            if (item.Shape is StudioShape.Sphere or StudioShape.Cube or StudioShape.Cone)
            {
                Assert.AreEqual(i, state.Peek().Find(aspect, x, y), item.Name);
                Assert.IsGreaterThan(40, Distance(Read(light, x, y), (0xEC, 0xEE, 0xF2)), item.Name);
            }
        }

        Assert.AreEqual(-1, state.Peek().Find(aspect, .02, .02));
        Assert.AreEqual((0xEC, 0xEE, 0xF2), Read(light, .01, .01));
        Assert.AreEqual((0x15, 0x17, 0x1C), Read(dark, .01, .01));

        // The website shows the scene too, and the computer that takes its pictures may have no GPU.
        if (s_folder is not null)
        {
            (view.Width, view.Height, view.ResolutionScale) = (644, 500, 2);
            foreach (var (what, theme) in new[] { ("site-dark", Theme.Nocturne), ("site-light", Theme.Aubade) })
            {
                Draw(what, state.Peek() with { Selected = 0, Background = theme[ThemeColor.Well], Accent = theme[ThemeColor.Accent] }, new PictureRequest { Target = app.Inspector.GetNode(view), Scale = 2, Padding = 0 });
            }
        }

        Bitmap Draw(string what, StudioState? next = null, PictureRequest request = default)
        {
            if (next is { } value)
            {
                app.Run(() => state.Value = value);
            }

            var task = app.Inspector.RenderAsync(request);
            while (!task.Wait(1))
            {
                app.Advance(TimeSpan.Zero);
            }

            if (s_folder is not null)
            {
                Directory.CreateDirectory(s_folder);
                task.Result.Bitmap!.Save(Path.Combine(s_folder, $"{name}-{what}.png"));
            }

            return task.Result.Bitmap!;
        }
    }

    private static int Distance((int R, int G, int B) a, (int R, int G, int B) b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

    private static (int, int, int) Read(Bitmap bitmap, double x, double y)
    {
        var pixel = bitmap.Pixels[(((int)(y * bitmap.Size.Height) * bitmap.Stride) + ((int)(x * bitmap.Size.Width) * 4))..];
        return bitmap.Format == BitmapFormat.Bgra8Srgb ? (pixel[2], pixel[1], pixel[0]) : (pixel[0], pixel[1], pixel[2]);
    }
}
