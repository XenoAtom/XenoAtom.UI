// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The function that creates the first window runs again in an app that runs. A test cannot change code, so the function reads what it creates.</summary>
[TestClass]
public sealed class HotReloadTests
{
    [TestMethod]
    public void TheNewWindow_TakesThePlace()
    {
        using var app = new Reloaded(static () => new Window("Before") { Content = new Button("Before") });
        app.Screen.Resize(500, 300);
        app.Turn();
        var (screen, old, scene) = (app.Screen, app.Window, app.Window.SceneNumber);
        var closed = 0;
        old.Closed += (_, _) => closed++;
        app.Create = static () => new Window("After") { Width = 100, Content = new VStack(new TextBlock("After"), new Button("After")) };
        Assert.IsTrue(app.Reload());
        Assert.AreEqual(1, closed, "What belongs to it has to end.");
        app.Turn();
        var window = app.Window;
        Assert.AreNotSame(old, window);
        Assert.AreSame(screen, app.Screen, "The system knows nothing of it.");
        CollectionAssert.AreEqual(new[] { "Create Before" }, app.Platform.Log);
        Assert.AreEqual("After", screen.Request.Title);
        Assert.AreEqual(new SizeF64(500, 300), window.Size, "The user has chosen the size.");
        Assert.IsNull(old.Application);
        Assert.IsNull(old.View);
        Assert.AreSame(window, window.View!.Window);
        Assert.AreEqual(scene + 1, window.SceneNumber);
        Assert.AreEqual("""
            Window "After"
              Text "After"
              Button "After"
            """.ReplaceLineEndings("\n"), window.GetSemanticTree().ToString().ReplaceLineEndings("\n").TrimEnd());

        // Another size and the end come to the new one.
        screen.Resize(600, 300);
        app.Turn();
        Assert.AreEqual(new SizeF64(600, 300), window.Size);
        window.Close();
        app.Turn();
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    public void Input_GoesToTheNewVisuals()
    {
        var clicks = 0;
        using var app = new Reloaded(static () => new Window("Test") { Content = new Button("Before") { Width = 100, Height = 100 } });
        app.Click(new PointF64(10, 10));
        app.Create = () =>
        {
            // The handler has the window, as code often does.
            var window = new Window("Test");
            window.Content = new Button("After") { Width = 100, Height = 100 }.Click(() =>
            {
                clicks++;
                window.Title = $"{clicks}";
            });
            return window;
        };
        Assert.IsTrue(app.Reload());
        app.Turn();
        app.Click(new PointF64(10, 10));
        Assert.AreEqual(1, clicks);
        Assert.AreEqual("1", app.Screen.Request.Title);
    }

    [TestMethod]
    [DataRow("create")]
    [DataRow("null")]
    [DataRow("attach")]
    [DataRow("measure")]
    [DataRow("open")]
    public void WhenTheNewWindowFails_TheOldOneGoesOn(string failure)
    {
        var clicks = 0;
        using var app = new Reloaded(() => new Window("Before") { Content = new Button("Before") { Width = 100, Height = 100 }.Click(() => clicks++) });
        var old = app.Window;
        var frames = app.Screen.Frames.Count;
        app.Create = failure switch
        {
            "create" => static () => throw new InvalidOperationException("create"),
            "null" => static () => null!,
            "open" => () => old,
            _ => () => new Window("After") { Content = new Failing(failure) },
        };
        Assert.IsFalse(app.Reload());
        app.Turn();
        Assert.AreSame(old, app.Window);
        Assert.AreSame(old, old.View!.Window);
        Assert.AreEqual("Before", app.Screen.Request.Title);
        Assert.AreEqual(frames, app.Screen.Frames.Count);
        app.Click(new PointF64(10, 10));
        Assert.AreEqual(1, clicks);

        // The next change of the code can be right again.
        app.Create = static () => new Window("After");
        Assert.IsTrue(app.Reload());
        app.Turn();
        Assert.AreEqual("After", app.Screen.Request.Title);
    }

    [TestMethod]
    public void TheFocus_IsWhereItWas()
    {
        using var app = new Reloaded(static () => new Window("Test") { Content = new VStack(new Button("One"), new Button("Two"), new Button("Three").Id("three")) });

        // By its place among those of its type
        Focus(1);
        app.Create = static () => new Window("Test") { Content = new VStack(new TextBlock("New"), new Button("One"), new Button("Two!"), new Button("Three").Id("three")) };
        Assert.IsTrue(app.Reload());
        Assert.AreEqual("Two!", Text(app.Window.FocusedVisual));
        Assert.IsTrue(app.Window.FocusedVisual!.IsFocused);

        // By its id
        Focus(3);
        app.Create = static () => new Window("Test") { Content = new HStack(new VStack(new Button("Three!").Id("three")), new Button("One")) };
        Assert.IsTrue(app.Reload());
        Assert.AreEqual("Three!", Text(app.Window.FocusedVisual));

        // It is gone.
        app.Create = static () => new Window("Test") { Content = new TextBlock("Nothing") };
        Assert.IsTrue(app.Reload());
        Assert.IsNull(app.Window.FocusedVisual);
        app.Turn();

        void Focus(int index) => Assert.IsTrue(app.Window.Content!.Children[index].Focus());

        static string? Text(Visual? button) => ((button as Button)?.Content as TextBlock)?.Text;
    }

    [TestMethod]
    public void WindowsThatBelongToIt_Stay()
    {
        using var app = new Reloaded(static () => new Window("Test") { Content = new Button("One") });
        var question = new Window("Question") { IsModal = true, Owner = app.Window };
        app.Application.Show(question);
        app.Turn();
        app.Create = static () => new Window("After");
        Assert.IsTrue(app.Reload());
        app.Turn();
        Assert.AreSame(app.Window, question.Owner);
        CollectionAssert.AreEqual(new[] { app.Window, question }, app.Application.Windows.ToArray());
        app.Window.Close();
        Assert.IsNull(question.Application);
    }

    [TestMethod]
    public void ScrollViewer_StaysWhereTheUserHasScrolled()
    {
        using var app = new Reloaded(static () => Create("Before", 0));
        ((ScrollViewer)app.Window.Content!).Offset = new PointF64(0, 120);
        app.Turn();
        app.Create = static () => Create("After", 30);
        Assert.IsTrue(app.Reload());
        app.Turn();
        var viewer = (ScrollViewer)app.Window.Content!;
        Assert.AreEqual(new PointF64(0, 120), viewer.Offset);
        Assert.AreEqual(30 - 120, viewer.Content!.Children[0].GetSeenBounds().Top);

        static Window Create(string title, double top)
            => new(title) { Content = new ScrollViewer(new VStack(new Probe(20, 1000) { Margin = new InsetsF64(0, top, 0, 0) })) { Height = 100 } };
    }

    [TestMethod]
    public void TheOverlayAndTheLog_GoOn()
    {
        using var app = new Reloaded(static () => new Window("Test") { Content = new Button("One") });
        var inspector = AppInspector.Get(app.Application);
        inspector.ShowOverlay(app.Window, OverlayContent.Redraws | OverlayContent.Statistics);
        app.Turn();
        Assert.IsTrue(app.Reload());
        app.Turn();
        Assert.AreEqual(OverlayContent.Redraws | OverlayContent.Statistics, ((StatisticsOverlay)app.Window.Overlay!).Content);
        Assert.AreEqual(1, inspector.Frames.GetStatistics(app.Window, TimeSpan.FromHours(1)).Scenes);
        inspector.HideOverlay(app.Window);
        Assert.IsNull(app.Application.Frames, "The old one has stopped to listen.");
    }

    [TestMethod]
    public void AMotion_IsNewForTheWindowThread()
    {
        var clock = new TestClock();
        var panel = CreatePanel();
        using var app = new Reloaded(() => new Window("Test") { Content = panel }, clock);
        for (var i = 1; i < 4; i++)
        {
            Move(i * 50);
            clock.MoveTo(clock.Now + TimeSpan.FromSeconds(5));
            app.Screen.TellFrame(clock.Now.TotalMilliseconds);
            app.Turn();
        }

        panel = CreatePanel();
        Assert.IsTrue(app.Reload());
        app.Turn();
        Move(50);
        Assert.IsTrue(app.Window.View!.IsMoving);

        // If a number came again, the window thread would take the motion for one that is over, and a late first frame would jump.
        var motions = app.Window.Motions;
        Assert.IsTrue(motions.Main.Refresh());
        motions.BeginScene(motions.Main, 0);
        var place = new MovingPlace(default);
        motions.Go(ref place, new PointF64(100, 0), new Motion(TimeSpan.FromSeconds(2)), 1);
        Assert.IsTrue(motions.Clock.IsNew(place.X.Batch));

        void Move(double left)
        {
            panel.Children[0].Margin = new InsetsF64(left, 0, 0, 0);
            app.Turn();
            app.Turn();
        }

        static VStack CreatePanel() => new(new Probe(20, 20) { HorizontalAlignment = HorizontalAlignment.Start }.Animate(new Motion(TimeSpan.FromSeconds(2))));
    }

    [TestMethod]
    public void ThePointer_CanLeaveTheNewWindowAtOnce()
    {
        using var app = new Reloaded(static () => new Window("Test") { Content = new Button("Go") });
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(10, 10) });
        app.Turn();
        Assert.IsTrue(app.Reload());
        Assert.AreEqual(new PointF64(10, 10), app.Window.PointerPosition);
        app.Screen.Sink.Input(new InputEvent { Kind = InputEventKind.PointerLeft });
        app.Turn();
        Assert.IsNull(app.Window.PointerPosition);
    }

    [TestMethod]
    public void APopupWithAWindow_ClosesWithTheOldVisuals()
    {
        using var app = new Reloaded(static () => new Window("Test") { Width = 100, Height = 100, Content = new Button("Menu") }, features: PlatformFeatures.Popups);
        var button = app.Window.Content!;
        var layer = new Layer { Content = new Probe(80, 300), Anchor = button };
        layer.Open(button);
        app.Turn();
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        Assert.IsTrue(app.Reload());
        app.Turn();
        app.Turn();
        Assert.IsFalse(layer.IsOpen);
        Assert.AreEqual("Create Test, Create Test, Close Test", string.Join(", ", app.Platform.Log));
    }

    [TestMethod]
    public void TheOldWindow_IsNotKept()
    {
        using var app = new Reloaded(static () => new Window("Test") { Content = new Button("One") });
        var old = Exchange(app);
        for (var i = 0; i < 4; i++)
        {
            // The buffers of the scenes are used again one after the other.
            app.Window.Title = $"{i}";
            app.Window.InvalidateScene();
            app.Turn();
            app.Turn();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.IsFalse(old.IsAlive);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Exchange(Reloaded app)
        {
            var window = new WeakReference(app.Window);
            Assert.IsTrue(app.Reload());
            return window;
        }
    }

    [TestMethod]
    public void NewCode_ReachesEachAppThatIsWatched()
    {
        // Only this test puts apps into the list of the process.
        using var app = new Reloaded(static () => new Window("Before"));
        HotReload.Watch(app.Application);
        app.Create = static () => new Window("After");
        HotReload.UpdateApplication(null);
        Assert.AreEqual("Before", app.Window.Title, "It waits for the UI thread.");
        app.Turn();
        Assert.AreEqual("After", app.Window.Title);
        app.Dispose();
        HotReload.UpdateApplication(null);
    }

    [TestMethod]
    public void AfterTheFirstWindow_NothingIsCreated()
    {
        using var app = new Reloaded(static () => new Window("First"));
        app.Application.Show(new Window("Second"));
        app.Window.Close();
        app.Turn();
        app.Create = static () => throw new InvalidOperationException("Nobody asks.");
        Assert.IsFalse(app.Reload());
    }

    /// <summary>An app whose first window can be created again.</summary>
    /// <summary>Listeners of the application belong to it, and not to the window that goes.</summary>
    [TestMethod]
    public void ListenersOfTheApplication_AreNotThereTwice()
    {
        var heard = new List<string>();
        Window Create(string name)
        {
            Application.Current.Opened += _ => heard.Add($"opened {name}");
            Application.Current.Failed += _ => heard.Add($"failed {name}");
            return new Window(name);
        }

        using var app = new Reloaded(() => Create("1"));

        // The application does it by itself where code can change.
        HotReload.Watch(app.Application);
        app.Application.Opened += _ => heard.Add("opened plugin");
        CollectionAssert.AreEqual(new[] { "opened 1", "opened plugin", "failed 1" }, Tell());

        app.Create = () => Create("2");
        Assert.IsTrue(app.Reload());
        CollectionAssert.AreEqual(new[] { "opened plugin", "opened 2", "failed 2" }, Tell());

        app.Create = () =>
        {
            _ = Create("3");
            throw new InvalidOperationException("Not ready");
        };
        Assert.IsFalse(app.Reload());
        CollectionAssert.AreEqual(new[] { "opened plugin", "opened 2", "failed 2" }, Tell(), "The old window stays, with its listeners.");

        app.Create = () => Create("4");
        Assert.IsTrue(app.Reload());
        CollectionAssert.AreEqual(new[] { "opened plugin", "opened 4", "failed 4" }, Tell());

        string[] Tell()
        {
            heard.Clear();
            app.Application.Open(new ActivationRequest());
            app.Application.Report(new InvalidOperationException("Test"));
            return [.. heard];
        }
    }

    internal sealed class Reloaded : IDisposable
    {
        private readonly ApplicationRunner _runner;

        public Reloaded(Func<Window> create, TimeProvider? clock = null, PlatformFeatures features = PlatformFeatures.SeveralWindows, ScriptedPlatform? platform = null)
        {
            Platform = platform ?? new ScriptedPlatform { Features = features };
            Create = create;
            _runner = new ApplicationRunner(Platform, new ApplicationInfo { TimeProvider = clock ?? new TestClock() }, () => Create());
            Turn();
            Turn();
            Application = Application.Current;
        }

        public ScriptedPlatform Platform { get; }

        public Func<Window> Create { get; set; }

        public Application Application { get; }

        public Window Window => Application.Windows[0];

        public ScriptedWindow Screen => Platform.Windows[0];

        public bool IsRunning => _runner.IsRunning;

        public bool Reload() => HotReload.Reload(Application);

        public void Turn() => _runner.Turn();

        public void Click(PointF64 place)
        {
            foreach (var kind in new[] { InputEventKind.PointerMoved, InputEventKind.PointerPressed, InputEventKind.PointerReleased })
            {
                Screen.Sink.Input(new InputEvent { Kind = kind, Position = place, Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left });
                Turn();
                Turn();
            }
        }

        public void Dispose() => _runner.Dispose();
    }

    private sealed class Failing(string failure) : Visual
    {
        protected override void OnAttached()
        {
            if (failure == "attach")
            {
                throw new InvalidOperationException(failure);
            }
        }

        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => failure == "measure" ? throw new InvalidOperationException(failure) : default;
    }
}
