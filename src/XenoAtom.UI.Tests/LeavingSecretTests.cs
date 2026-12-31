// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// What has left fades out with its last picture, and then nobody can ask it any more whether there was a secret in it. A picture for a tool never shows one.
/// </summary>
[TestClass]
public sealed class LeavingSecretTests
{
    private static readonly SizeF64 s_size = new(200, 150);

    public enum Kind
    {
        If,
        ForEach,
        Layer,
        InField,
        AtField,
    }

    [TestMethod]
    [DataRow(Kind.If, false)]
    [DataRow(Kind.If, true)]
    [DataRow(Kind.ForEach, false)]
    [DataRow(Kind.ForEach, true)]
    [DataRow(Kind.Layer, false)]
    [DataRow(Kind.Layer, true)]
    [DataRow(Kind.InField, false)]
    [DataRow(Kind.AtField, false)]
    public void ASecretThatFadesOut_IsInNoPicture(Kind kind, bool leavesFirst) => AssertHidden(kind, scenario =>
    {
        scenario.Render();
        if (leavesFirst)
        {
            scenario.RemoveSecret();
        }

        scenario.Close();
    });

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ATurnWithoutAScene_ChangesNothing(bool isFirstPicture)
    {
        // A window that nobody can see makes no scene, so the last one still has the secret when the panel closes in a later turn.
        var (one, other) = (Play(isLight: true), Play(isLight: false));
        for (var i = 0; i < one.Length; i++)
        {
            Assert.IsTrue(BitmapComparison.Compare(one[i], other[i]).IsEqual, $"{i}");
        }

        Bitmap[] Play(bool isLight)
        {
            using var scenario = new Scenario(Kind.If, isLight);
            if (!isFirstPicture)
            {
                scenario.Render();
            }

            var view = scenario.App.Window.View!;
            var scene = scenario.App.Window.SceneNumber;
            view.StateChanged(WindowState.Hidden);
            scenario.App.Turn();
            scenario.RemoveSecret();
            scenario.App.Turn();
            Assert.AreEqual(scene, scenario.App.Window.SceneNumber);
            var removed = scenario.Render();
            scenario.Close();
            var closed = scenario.Render();
            view.StateChanged(WindowState.None);
            scenario.App.Turn();
            return [removed, closed, scenario.Render()];
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheFirstPicture_DoesNotShowIt(bool isBetweenBoth) => AssertHidden(Kind.If, scenario =>
    {
        scenario.RemoveSecret();
        if (isBetweenBoth)
        {
            // The tree has no secret any more, but the last scene does.
            scenario.Render();
        }

        scenario.Close();
    });

    [TestMethod]
    public void AVisualThatIsNoSecretAnyMore_WasOneInItsLastPicture() => AssertHidden(Kind.If, static scenario =>
    {
        scenario.Render();
        scenario.Secret.IsSecret = false;
        scenario.Close();
    });

    [TestMethod]
    public void WhatHasNoSecret_IsSeenWhileItFades()
    {
        var isOpen = new State<bool>(true);
        using var app = new TestApplication(
            () => new Window("Test")
            {
                Width = s_size.Width,
                Height = s_size.Height,
                Content = new VStack(new Field(new Probe(20, 20)), new If(isOpen, static () => new Probe(60, 40) { Fill = ThemeColor.Ink }).Transition(Transition.Fade, Motion.Quarter)),
            },
            Moving.Options);
        _ = app.Inspector.Render(default);

        // The first picture does not know what was in the scene. The next one does.
        app.Window.InvalidateScene();
        app.Turn();
        isOpen.Value = false;
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(40));
        var fading = app.Inspector.Render(default).Bitmap!;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsFalse(BitmapComparison.Compare(fading, app.Inspector.Render(default).Bitmap!).IsEqual);
    }

    [TestMethod]
    public void APopupWithAWindow_IsGoneAtOnce()
    {
        var button = new Button("Go");
        using var app = new TestApplication(() => new Window("Test") { Width = 100, Height = 100, Content = button }, new TestOptions { Features = PlatformFeatures.Popups, Scale = 1, HasMotion = true });
        var field = new Field(new Probe(80, 300) { Fill = ThemeColor.Ink });
        var panel = new Box(field);
        var layer = new Layer { Content = panel, Anchor = button };
        layer.SetTransition(Transition.Fade, Motion.Quarter, Motion.Quarter);
        layer.Open(button);
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(layer.HasWindow);
        _ = app.Inspector.Render(default);
        app.Run(() =>
        {
            panel.Clear();
            layer.Close();
        });
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(40));
        var fading = app.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(BitmapComparison.Compare(fading, app.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!).IsEqual);
    }

    [TestMethod]
    public void ManyRows_AreNotAskedWhenTheyGo()
    {
        var asked = 0;
        var isOpen = new State<bool>(true);
        var rows = Enumerable.Range(0, 1000).Select(_ => (Visual)new Field(new Probe(1, 1)) { Asked = () => asked++ }).ToArray();
        using var app = new TestApplication(() => new Window("Test") { Content = new If(isOpen, () => new VStack(rows)).Transition(Transition.Fade, Motion.Quarter) }, Moving.Options);
        app.Turn();
        asked = 0;
        isOpen.Value = false;
        app.Turn();
        Assert.IsTrue(app.Window.View!.IsMoving);
        Assert.AreEqual(0, asked);
    }

    /// <summary>Plays the same with two texts. When a picture shows something of them, it is not the same in both.</summary>
    private static void AssertHidden(Kind kind, Action<Scenario> play)
    {
        var (one, other) = (Play(isLight: true), Play(isLight: false));
        for (var i = 0; i < one.Length; i++)
        {
            Assert.IsFalse(BitmapComparison.Compare(one[i].Open, other[i].Open).IsEqual, "The user sees how it fades.");
            Assert.IsTrue(BitmapComparison.Compare(one[i].Covered, other[i].Covered).IsEqual);
        }

        (Bitmap Open, Bitmap Covered)[] Play(bool isLight)
        {
            using var scenario = new Scenario(kind, isLight);
            play(scenario);
            var pictures = new (Bitmap Open, Bitmap Covered)[3];
            foreach (ref var picture in pictures.AsSpan())
            {
                scenario.App.Advance(TimeSpan.FromMilliseconds(40));
                Assert.IsTrue(scenario.App.Window.View!.IsMoving);
                picture = (scenario.Render(showSecrets: true), scenario.Render());
            }

            return pictures;
        }
    }

    private sealed class Scenario : IDisposable
    {
        private readonly Box _panel;
        private readonly Layer? _layer;
        private readonly BindableList<int> _rows = new([1]);

        public Scenario(Kind kind, bool isLight)
        {
            var text = new Probe(60, 40) { Fill = isLight ? ThemeColor.Ink : ThemeColor.Signal };
            var isAround = kind is Kind.InField or Kind.AtField;
            Secret = new Field(isAround ? new Probe(5, 5) : text);
            _panel = new Box(isAround ? text : Secret);
            Visual content = kind switch
            {
                Kind.If or Kind.InField => new If(IsOpen, () => _panel).Transition(Transition.Fade, Motion.Quarter),
                Kind.ForEach => new ForEach<int, int>(_rows, static row => row, _ => _panel).Transition(Transition.Fade, Motion.Quarter),
                _ => new Probe(10, 10),
            };
            content = kind switch
            {
                // The panel leaves, and the secret around it stays.
                Kind.InField => Secret = new Field(content),
                Kind.AtField => Secret,
                _ => content,
            };
            App = new TestApplication(() => new Window("Test") { Width = s_size.Width, Height = s_size.Height, Content = new VStack(content) }, Moving.Options);
            if (kind is Kind.Layer or Kind.AtField)
            {
                _layer = new Layer { Content = _panel, Anchor = kind == Kind.AtField ? Secret : null };
                _layer.SetTransition(Transition.Fade, Motion.Quarter, Motion.Quarter);
                _layer.Open(App.Window.Content!);
            }

            App.Turn();
            App.Advance(TimeSpan.FromSeconds(1));
        }

        public State<bool> IsOpen { get; } = new(true);

        public Field Secret { get; }

        public TestApplication App { get; }

        public Bitmap Render(bool showSecrets = false) => App.Inspector.Render(new PictureRequest { ShowSecrets = showSecrets }).Bitmap!;

        // Not with Run, which ends with a turn.
        public void RemoveSecret() => _panel.Clear();

        /// <summary>Closes the panel.</summary>
        public void Close()
        {
            IsOpen.Value = false;
            _rows.Clear();
            _layer?.Close();
            App.Turn();
        }

        public void Dispose() => App.Dispose();
    }

    private sealed class Box : Visual
    {
        private readonly Visual _content;

        public Box(Visual content) => AddChild(_content = content);

        public void Clear() => RemoveChild(_content);
    }

    private sealed class Field : Visual
    {
        public Field(Visual content) => AddChild(content);

        public bool IsSecret { get; set; } = true;

        public Action? Asked { get; init; }

        protected internal override void Describe(ref Semantics semantics)
        {
            Asked?.Invoke();
            (semantics.Role, semantics.IsSecret) = (Role.TextBox, IsSecret);
        }
    }
}
