// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Mcp.Agents;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What the window thread does for the pointers of the agents, in each frame and for each input.</summary>
[TestClass]
[DoNotParallelize]
public class AgentDrawingTests
{
    [TestMethod]
    [Timeout(60_000)]
    public void ThePointerIsAlsoOverAPopupWithAWindowOfItsOwn()
    {
        using var scope = new ToolScope(static () => new Window("Test")
        {
            Width = 200,
            Height = 60,
            Content = new VStack(new MenuBar(new MenuBarItem("File", new MenuItem(new Command("Open", static () => { })), new MenuItem(new Command("Close", static () => { }))))),
        }) { RunsClock = true };
        scope.Call("ui_act", $$"""{ "node": "{{Find("File")}}", "action": "press" }""");
        scope.Call("ui_input", $$"""{ "kind": "hover", "node": "{{Find("Close")}}" }""");
        var popup = (WindowView)scope.App.Platform.Popups[0].Sink;
        DoOnWindowThread(scope, () =>
        {
            var desk = AgentDesk.Get(scope.App.Application);
            var pointer = desk.GetPointer(desk.GetAgents()[0].Agent);
            Assert.IsGreaterThan(60, pointer.Position.Y, "It is below the window, over the menu only.");
            var (_, place) = popup.GetPlace();
            var recorder = new PictureRecorder();
            desk.Draw(popup, recorder, desk.Now);
            var (tip, inside) = (new PointF64(pointer.Position.X - place.X + 6, pointer.Position.Y - place.Y + 9), popup.Scenes.Front.Metrics.Size);
            Assert.IsTrue(tip.X > 0 && tip.Y > 0 && tip.X < inside.Width && tip.Y < inside.Height, $"{tip} in {inside}");
            var pixel = recorder.ToBitmap(new Size32((int)inside.Width, (int)inside.Height), new RenderOptions()).Pixels.ToArray();
            Assert.IsTrue(pixel.AsSpan().ContainsAnyExcept((byte)0));
        });

        string Find(string name) => ToolTests.GetNumber(scope.Call("ui_find", $$"""{ "role": "MenuItem", "name": "{{name}}" }"""));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AFrameAndAnInputAllocateNothing()
    {
        using var scope = new ToolScope(static () => new Window("Test") { Width = 300, Height = 200, Content = new Button("One").Id("one") }) { RunsClock = true };
        scope.Call("ui_input", """{ "kind": "click", "node": "#one" }""");
        DoOnWindowThread(scope, () =>
        {
            var desk = AgentDesk.Get(scope.App.Application);
            var view = scope.App.Window.View!;
            var input = new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(250, 150) };
            var frame = new PictureRecorder();
            Draw(50);
            var before = GC.GetAllocatedBytesForCurrentThread();
            Draw(100);
            Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);

            void Draw(int count)
            {
                for (var i = 0; i < count; i++)
                {
                    frame.Clear();
                    desk.Keeps(view, input);
                    desk.BeginFrame(view, desk.Now);
                    desk.Draw(view, frame, desk.Now);
                }
            }
        });
    }

    /// <summary>Runs something on the window thread, and waits for it.</summary>
    private static void DoOnWindowThread(ToolScope scope, Action action)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        scope.App.Platform.Do(() =>
        {
            try
            {
                action();
                done.SetResult(true);
            }
            catch (Exception exception)
            {
                done.SetException(exception);
            }
        });
        Assert.IsTrue(scope.Wait(done.Task));
    }
}
