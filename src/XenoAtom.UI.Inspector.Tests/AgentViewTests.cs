// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Mcp.Agents;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Tests;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>Agents over the app and over the inspector. Whoever looks sees the app first, and then them.</summary>
[TestClass]
public class AgentViewTests
{
    [TestMethod]
    [Timeout(60_000)]
    public async Task ThePictureHasNoAgents_UntilSomebodyAsksForThem()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        await using var agent = app.Connect();
        using var bench = new InspectorBench(new SizeF64(1500, 900), Theme.Nocturne, app);
        var client = agent.GetClient<IInspectedApp>();
        Ask(bench, client.IntroduceAsync(new AgentRequest("Claude: the prices")));
        bench.WaitUntil(() => bench.Session.Picture is not null);
        var before = GetPixels(bench);

        // Where the pointer changes nothing in the app.
        Ask(bench, client.InputAsync(new InputRequest(InputKind.Hover, X: 4, Y: 4)));
        bench.RunFor(TimeSpan.FromMilliseconds(600));
        CollectionAssert.AreEqual(before, GetPixels(bench));

        bench.App.Find(Role.Switch, "Agents").Click();
        bench.WaitUntil(() => !before.AsSpan().SequenceEqual(GetPixels(bench)));

        // The pointer goes without a frame of the app, and the picture hears of it.
        app.Do(static test => test.Advance(TimeSpan.FromSeconds(10)));
        bench.WaitUntil(() => before.AsSpan().SequenceEqual(GetPixels(bench)));
    }

    /// <summary>All that can be seen of an agent, in each color, on the grounds of the themes, also with large texts.</summary>
    [TestMethod]
    public void TheyAreSeenOnEachGround()
    {
        const double Width = 190;
        const double Height = 44;
        using var app = new TestApplication(static () => new Window("Test") { Width = 100, Height = 100 });
        Bitmap? bitmap = null;
        app.Run(() =>
        {
            var frame = new PictureRecorder();
            Theme[] themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato];
            for (var column = 0; column < 2 * themes.Length; column++)
            {
                var theme = themes[column / 2];
                var ground = theme[column % 2 == 0 ? ThemeColor.Plate : ThemeColor.Accent];
                frame.FillRect(RectF64.FromSize(column * Width, 0, Width, AgentNames.ColorCount * Height), ground);
                for (var color = 0; color < AgentNames.ColorCount; color++)
                {
                    DrawAgent(frame, app.Application.Texts, new PointF64((column * Width) + 14, (color * Height) + 12), color);
                }
            }

            bitmap = frame.ToBitmap(new Size32((int)(2 * themes.Length * Width), (int)(AgentNames.ColorCount * Height)), new RenderOptions());
        });
        bitmap!.Verify();

        static void DrawAgent(PictureRecorder frame, TextService texts, PointF64 place, int color)
        {
            var scale = color == 7 ? 1.5 : 1;
            var label = AgentPainter.CreateLabel(texts, AgentNames.GetColorName(color), color, scale);
            AgentPainter.DrawDrop(frame, place, color, isDown: false, Matrix3x2F64.Identity);
            frame.Draw(label.Picture, Matrix3x2F64.CreateTranslation(place.X + 14, place.Y + 9));
            AgentPainter.DrawDrop(frame, new PointF64(place.X + 88, place.Y), color, isDown: true, Matrix3x2F64.Identity);
            AgentPainter.DrawRing(frame, new PointF64(place.X + 116, place.Y + 8), color, AgentPainter.RingTime / 3, Matrix3x2F64.Identity);
            AgentPainter.DrawMark(frame, RectF64.FromSize(place.X + 136, place.Y, 26, 18), color, Matrix3x2F64.Identity);
        }
    }

    [TestMethod]
    [DataRow(100d, 100d, null)]
    [DataRow(395d, 100d, null)]
    [DataRow(395d, 295d, null)]
    [DataRow(2d, 295d, null)]
    [DataRow(100d, 100d, 28d)]
    [DataRow(395d, 290d, 28d)]
    public void TheNameCoversNeitherThePointerNorASmallNode(double x, double y, double? height)
    {
        var (tip, size, room) = (new PointF64(x, y), new SizeF64(60, 16), new SizeF64(400, 300));
        RectF64? node = height is { } high ? RectF64.FromSize(x - 40, y - (high / 2), 80, high) : null;
        var place = AgentPainter.PlaceLabel(tip, size, node, room);
        var label = RectF64.FromSize(place.X, place.Y, size.Width, size.Height);
        Assert.IsTrue(label.Left >= 0 && label.Top >= 0 && label.Right <= room.Width && label.Bottom <= room.Height, $"{label}");
        Assert.IsTrue(RectF64.Intersect(label, node ?? RectF64.FromSize(x, y, AgentPainter.DropSize.Width, AgentPainter.DropSize.Height)).IsEmpty, $"{label}");
        Assert.IsLessThan(80, Math.Abs(label.Center.Y - y), "It stays near.");
    }

    private static byte[] GetPixels(InspectorBench bench)
    {
        byte[] pixels = [];
        bench.App.Run(() => pixels = bench.Session.Picture!.Bitmap.Pixels.ToArray());
        return pixels;
    }

    /// <summary>Waits for an answer, while the inspector runs.</summary>
    private static T Ask<T>(InspectorBench bench, Task<T> task)
    {
        bench.WaitUntil(() => task.IsCompleted);
        return task.GetAwaiter().GetResult();
    }
}
