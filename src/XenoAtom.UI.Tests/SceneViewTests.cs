// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A view with an engine that draws with the CPU: when it draws, how large, and what becomes of it.</summary>
[TestClass]
public sealed class SceneViewTests
{
    private static readonly Color s_red = Color.FromSrgb(200, 30, 20);
    private static readonly Color s_green = Color.FromSrgb(20, 160, 40);

    [TestMethod]
    public void SceneView_KeepsTheContract() => ControlContract.Verify(
        static _ => new SceneView<Color>(new Painter()) { State = s_red, Name = "Scene" },
        new ContractOptions { Change = static view => ((SceneView<Color>)view).State = ((SceneView<Color>)view).State == s_red ? s_green : s_red }
            .Skip(ContractCheck.Reload, "It takes the keyboard only with a listener, and the one of the check is not on the new view."));

    [TestMethod]
    public void SceneView_ShowsTheSceneOrWhyThereIsNone() => StateSheet.Capture(
        static () => new SceneView<Color>(new Painter { ThrowsFor = s_green }) { State = s_red, Name = "Scene", Width = 360, Height = 180, CornerRadius = 12 },
        new StateSheetOptions
        {
            States =
            [
                ControlState.Normal,
                new("Failed", static (app, _) => { app.Find<SceneView<Color>>().Visual.State = s_green; }),
            ],
        }).Verify();

    [TestMethod]
    public void TheEngine_DrawsOnlyWhenItsStateChanges()
    {
        var engine = new Painter();
        var (color, other) = (new State<Color>(s_red), new State<string>("One"));
        using var app = TestApplication.Show(new VStack(new SceneView<Color>(() => color.Value, engine) { Width = 100, Height = 60 }, new TextBlock().Text(() => other.Value)) { HorizontalAlignment = HorizontalAlignment.Start });
        Assert.AreEqual(1, engine.Count);
        Assert.AreEqual(new Size32(100, 60), engine.Size);
        AssertColor(app, s_red, 50, 30);

        app.Run(() => other.Value = "Two");
        Assert.AreEqual(1, engine.Count, "Another visual has changed.");
        app.Run(() => color.Value = s_green);
        Assert.AreEqual(2, engine.Count);
        AssertColor(app, s_green, 50, 30);
        app.Run(() => color.Value = s_green);
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.AreEqual(2, engine.Count, "Nothing has changed.");
        app.Run(() => app.Find<SceneView<Color>>().Visual.Redraw());
        Assert.AreEqual(3, engine.Count);
    }

    [TestMethod]
    public void TheEngine_CanAskForAFrameFromEachThread()
    {
        var engine = new Painter();
        using var app = TestApplication.Show(new SceneView<Color>(engine) { State = s_red });
        Task.Run(engine.AskForFrame).Wait();
        app.WaitUntil(() => engine.Count == 2);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(2, engine.Count);
    }

    /// <summary>The image has as many pixels as its place on the screen, so nothing is stretched.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(2)]
    public void TheImage_HasThePixelsOfItsPlace(double scale)
    {
        var engine = new Painter();
        var view = new SceneView<Color>(engine) { State = s_red, Width = 101, Height = 67 };
        using var app = TestApplication.Show(new VStack(view) { HorizontalAlignment = HorizontalAlignment.Start, Margin = new InsetsF64(7) }, new TestOptions { Scale = scale });
        Assert.AreEqual(Pixels(), engine.Size);
        app.Run(() => view.Width = 133);
        Assert.AreEqual(2, engine.Count);
        Assert.AreEqual(Pixels(), engine.Size);
        app.Run(() => view.ResolutionScale = .5);
        Assert.AreEqual(new Size32((int)Math.Round(Pixels().Width * .5), (int)Math.Round(Pixels().Height * .5)), engine.Size);
        Assert.AreEqual(scale * .5, engine.Scale);

        Size32 Pixels() => new((int)Math.Round(view.Size.Width * scale), (int)Math.Round(view.Size.Height * scale));
    }

    [TestMethod]
    public void AViewThatRuns_DrawsEachFrame_AndItsTimeStandsStillWhileItRests()
    {
        var engine = new Painter();
        var view = new SceneView<Color>(engine) { State = s_red, IsRunning = true };
        using var app = TestApplication.Show(view);
        for (var i = 0; i < 30; i++)
        {
            app.Advance(TimeSpan.FromSeconds(1) / 60);
        }

        Assert.IsGreaterThan(25, engine.Count);
        Assert.AreEqual(.5, engine.Time.TotalSeconds, .05);
        app.Run(() => view.IsRunning = false);
        var (count, time) = (engine.Count, engine.Time);
        app.Advance(TimeSpan.FromSeconds(10));
        Assert.AreEqual(count, engine.Count, "A view that rests costs nothing.");
        app.Run(() => view.IsRunning = true);
        app.Advance(TimeSpan.FromSeconds(1) / 60);
        app.Advance(TimeSpan.FromSeconds(1) / 60);
        Assert.IsGreaterThan(count, engine.Count);
        Assert.AreEqual(time.TotalSeconds, engine.Time.TotalSeconds, .1, "It goes on where it was.");
    }

    [TestMethod]
    public void AViewThatNobodySees_DrawsNothing()
    {
        var engine = new Painter();
        var view = new SceneView<Color>(engine) { State = s_red, IsRunning = true, Height = 100 };
        var scroll = new ScrollViewer(new VStack(view, new Plate { Height = 5000 }));
        using var app = TestApplication.Show(scroll);
        app.Advance(TimeSpan.FromSeconds(.1));
        app.Run(() => scroll.ScrollTo(new PointF64(0, 2000), Motion.None));
        app.Advance(TimeSpan.FromSeconds(1));
        var count = engine.Count;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(count, engine.Count);
        Assert.AreEqual(0, engine.ReleaseCount, "It is still in the window.");
        app.Run(() => scroll.ScrollTo(new PointF64(0, 0), Motion.None));
        app.Advance(TimeSpan.FromSeconds(.5));
        Assert.IsGreaterThan(count, engine.Count);
    }

    [TestMethod]
    public void AViewThatLeaves_IsReleased_AndComesBack()
    {
        var engine = new Painter();
        var view = new SceneView<Color>(engine) { State = s_red, Width = 50, Height = 50 };
        var (left, right) = (new VStack(view), new VStack());
        using var app = TestApplication.Show(new HStack(left, right));
        app.Run(() =>
        {
            left.Remove(view);
            right.Add(view);
        });
        app.Turn();
        Assert.AreEqual(0, engine.ReleaseCount, "It has only moved.");
        app.Run(() => right.Remove(view));
        app.WaitUntil(() => engine.ReleaseCount == 1);
        Assert.IsFalse(engine.Say(static () => { }), "There is no view that could hear it.");
        var count = engine.Count;
        app.Run(() => left.Add(view));
        app.WaitUntil(() => engine.Count > count);
        AssertColor(app, s_red, 20, 20);
        app.Dispose();
        Assert.AreEqual(2, engine.ReleaseCount);
    }

    [TestMethod]
    public void WhatTheEngineThrows_StandsInItsPlace_AndItCanBeginAgain()
    {
        var engine = new Painter { ThrowsFor = s_green };
        var view = new SceneView<Color>(engine) { State = s_red, Name = "Scene" };
        var other = new State<int>(0);
        using var app = TestApplication.Show(new VStack(new TextBlock().Text(() => $"{other.Value}"), view), new TestOptions { ShowsFailedParts = true });
        app.Application.Failed += static _ => { };
        app.Run(() => view.State = s_green);
        app.WaitUntil(() => view.Status == SceneStatus.Failed && engine.ReleaseCount == 1);
        Assert.AreEqual("No green", view.Error?.Message);
        app.Run(() => other.Value = 1);
        app.Find(Role.Text, "1");
        app.Find(Role.Text, "No green");

        app.Run(() => view.State = s_red);
        Assert.AreEqual(SceneStatus.Failed, view.Status, "A person decides when it begins again.");
        app.Find(Role.Button, "Try again").Click();
        app.WaitUntil(() => view.Status == SceneStatus.Shown);
        Assert.IsNull(view.Error);
        Assert.IsNull(view.Notice);
    }

    [TestMethod]
    [DataRow(200d, 40d, DisplayName = "low")]
    [DataRow(90d, 60d, DisplayName = "narrow")]
    [DataRow(20d, 40d, DisplayName = "narrower than a word")]
    [DataRow(400d, 300d, DisplayName = "large")]
    public void TryAgain_IsInSight_WhenItGetsTheKeyboard(double width, double height)
    {
        var engine = new Painter { ThrowsFor = s_green };
        var view = new SceneView<Color>(engine) { State = s_green, Name = "Scene", Width = width, Height = height };
        using var app = TestApplication.Show(new VStack(view), new TestOptions { ShowsFailedParts = true });
        app.Application.Failed += static _ => { };
        app.WaitUntil(() => view.Status == SceneStatus.Failed && engine.ReleaseCount == 1);
        app.PressKey(Key.Tab);
        app.Advance(TimeSpan.FromSeconds(1));
        var button = app.Find(Role.Button, "Try again");
        Assert.IsTrue(button.IsFocused);
        var (place, room) = (button.Bounds, app.Find(Role.Group, "Scene").Bounds);
        Assert.IsTrue(place.Top >= room.Top - .5 && place.Bottom <= room.Bottom + .5 && place.Left >= room.Left - .5 && place.Right <= room.Right + .5 && place.Width > 10, $"The button is at {place}, the scene at {room}.");
        app.PressKey(Key.Enter);
        app.WaitUntil(() => engine.ReleaseCount == 2);
    }

    [TestMethod]
    public void AnEngineThatTheWindowCannotUse_IsLeftOut()
    {
        var painter = new Painter();
        using (var app = TestApplication.Show(new SceneView<Color>(new ForAnotherWindow(), painter) { State = s_red }))
        {
            app.WaitUntil(() => painter.Count == 1);
            AssertColor(app, s_red, 50, 50);
        }

        using (var app = TestApplication.Show(new SceneView<Color>(new ForAnotherWindow()) { State = s_red, Name = "Scene", IsRunning = true }))
        {
            var view = app.Find<SceneView<Color>>().Visual;
            app.WaitUntil(() => view.Status == SceneStatus.NotSupported);
            app.Find(Role.Text, "This view cannot be shown here");
            var frames = app.FrameCount;
            app.Advance(TimeSpan.FromSeconds(1));
            Assert.AreEqual(frames, app.FrameCount, "Nothing runs for it.");
        }
    }

    [TestMethod]
    public void WhatTheEngineSays_IsHeardOnTheUIThread()
    {
        var engine = new Painter();
        using var app = TestApplication.Show(new SceneView<Color>(engine) { State = s_red });
        var thread = 0;
        app.Run(() => thread = Environment.CurrentManagedThreadId);
        var (heard, isHeard) = (0, false);
        Assert.IsTrue(Task.Run(() => engine.Say(() => (heard, isHeard) = (Environment.CurrentManagedThreadId, true))).Result);
        app.WaitUntil(() => isHeard);
        Assert.AreEqual(thread, heard);
    }

    [TestMethod]
    public void WhatAnotherThreadMakes_IsTakenOrDisposed()
    {
        using var gate = new ManualResetEventSlim();
        var mesh = new Mesh();
        var engine = new Painter { Loads = _ => { gate.Wait(); return mesh; } };
        var view = new SceneView<Color>(engine) { State = s_red };
        var stack = new VStack(view);
        using var app = TestApplication.Show(stack);
        var count = engine.Count;
        Assert.IsNull(engine.Mesh);
        gate.Set();
        app.WaitUntil(() => engine.Count == count + 1);
        Assert.AreSame(mesh, engine.Mesh, "It is drawn with the mesh.");

        // The next one is not ready when its view leaves.
        using var canceled = new ManualResetEventSlim();
        var late = new Mesh();
        engine.Loads = token =>
        {
            token.WaitHandle.WaitOne();
            canceled.Set();
            return late;
        };
        app.Run(() => stack.Remove(view));
        app.WaitUntil(() => engine.ReleaseCount == 1);
        app.Run(() => stack.Add(view));
        app.Run(() => stack.Remove(view));
        app.WaitUntil(() => engine.ReleaseCount == 2);
        Assert.IsTrue(canceled.IsSet);
        Assert.IsTrue(late.IsDisposed);
        Assert.AreNotSame(late, engine.Mesh);
    }

    [TestMethod]
    public void AnEngine_BelongsToOneView()
    {
        var engine = new Painter();
        _ = new SceneView<Color>(engine);
        Assert.ThrowsExactly<ArgumentException>(() => new SceneView<Color>(engine));
        Assert.ThrowsExactly<ArgumentException>(static () => new SceneView<Color>());
        Assert.ThrowsExactly<ArgumentNullException>(static () => new SceneView<Color>([null!]));

        // A view that was never made has none.
        var free = new Painter();
        Assert.ThrowsExactly<ArgumentException>(() => new SceneView<Color>(free, free));
        Assert.ThrowsExactly<ArgumentException>(() => new SceneView<Color>(free, engine));
        _ = new SceneView<Color>(free);
    }

    [TestMethod]
    [DoNotParallelize]
    public void ManyStates_AllocateNothing()
    {
        var turn = new State<double>(0);
        using var app = TestApplication.Show(new SceneView<Turn>(() => new Turn(turn.Value, 1), new Turner()) { IsRunning = true }, new TestOptions { Threads = TestThreads.One });
        var steps = 0;
        Step();
        Assert.AreEqual(0, app.Allocations(Step));

        void Step()
        {
            for (var i = 0; i < 100; i++)
            {
                turn.Value = ++steps;
                app.Advance(TimeSpan.FromSeconds(1) / 60);
            }
        }
    }

    [TestMethod]
    public void AToolGetsTheStateOfItsPicture()
    {
        var view = new SceneView<Color>(new Painter()) { State = s_red };
        using var app = TestApplication.Show(view);
        foreach (var color in new[] { s_green, s_red, s_green })
        {
            Task<Inspection.PictureResult>? task = null;
            app.Run(() =>
            {
                view.State = color;
                task = app.Inspector.RenderAsync(default);
            });
            app.WaitUntil(() => task!.IsCompleted);
            var pixel = task!.Result.Bitmap!.GetRow(20).Slice(80, 4).ToArray();
            Assert.AreEqual(Painter.GetBytes(color, isBgra: false)[1], pixel[1]);
        }
    }

    [TestMethod]
    public void AScreenReader_HearsTheNameAndTheDescription()
    {
        using var app = TestApplication.Show(new SceneView<Color>(new Painter()) { Name = "Engine", Description = "A motor with four cylinders" });
        var node = app.Find(Role.Image, "Engine");
        Assert.AreEqual(Role.Image, node.Role);
        Assert.AreEqual("A motor with four cylinders", node.Value);
    }

    private static void AssertColor(TestApplication app, Color color, int x, int y)
    {
        var bitmap = app.Capture();
        var pixel = bitmap.GetRow(y).Slice(x * 4, 4);
        var expected = new Bitmap(new Size32(1, 1), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, Painter.GetBytes(color, isBgra: false));
        var isBgra = bitmap.Format == BitmapFormat.Bgra8Srgb;
        var (red, blue) = (pixel[isBgra ? 2 : 0], pixel[isBgra ? 0 : 2]);
        Assert.AreEqual((expected.Pixels[0], expected.Pixels[1], expected.Pixels[2]), (red, pixel[1], blue));
    }

    private readonly record struct Turn(double Angle, double Zoom);

    private sealed class Turner : BitmapSceneEngine<Turn>
    {
        protected override void Render(BitmapSceneFrame frame)
        {
            using var pixels = frame.Bitmap.LockWrite();
            pixels.GetRow(0).Fill((byte)State.Angle);
        }
    }

    private sealed class Mesh : IDisposable
    {
        public volatile bool IsDisposed;

        public void Dispose() => IsDisposed = true;
    }

    private sealed class ForAnotherWindow : SceneEngine<Color>;

    /// <summary>Fills its image with the color of the state.</summary>
    private sealed class Painter : BitmapSceneEngine<Color>
    {
        private static readonly byte[] s_redBytes = GetBytes(s_red, isBgra: true);
        private static readonly byte[] s_greenBytes = GetBytes(s_green, isBgra: true);
        private bool _isReady;

        public int Count { get; private set; }

        public int ReleaseCount { get; private set; }

        public Size32 Size { get; private set; }

        public double Scale { get; private set; }

        public TimeSpan Time { get; private set; }

        public Color? ThrowsFor { get; init; }

        public Mesh? Mesh { get; private set; }

        public Func<CancellationToken, Mesh>? Loads { get; set; }

        public void AskForFrame() => Redraw();

        public bool Say(Action action) => Post(action);

        public static byte[] GetBytes(Color color, bool isBgra)
        {
            var (red, green, blue) = color == s_red ? (200, 30, 20) : (20, 160, 40);
            return isBgra ? [(byte)blue, (byte)green, (byte)red, 255] : [(byte)red, (byte)green, (byte)blue, 255];
        }

        protected override void Render(BitmapSceneFrame frame)
        {
            if (State == ThrowsFor)
            {
                throw new InvalidOperationException("No green");
            }

            if (!_isReady)
            {
                _isReady = true;
                if (Loads is { } loads)
                {
                    Load(loads, mesh => Mesh = mesh);
                }
            }

            var bytes = State == s_red ? s_redBytes : s_greenBytes;
            using (var pixels = frame.Bitmap.LockWrite())
            {
                for (var y = 0; y < frame.Size.Height; y++)
                {
                    var row = pixels.GetRow(y);
                    for (var x = 0; x < row.Length; x += 4)
                    {
                        bytes.CopyTo(row[x..]);
                    }
                }
            }

            (Size, Scale, Time) = (frame.Size, frame.Scale, frame.Time);
            Count++;
        }

        protected override void Release() => (_isReady, ReleaseCount) = (false, ReleaseCount + 1);
    }
}
