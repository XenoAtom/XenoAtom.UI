// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>No picture of a test has a secret, also not the last one of what has left.</summary>
[TestClass]
public sealed class TestingSecretTests
{
    /// <summary>What comes before the picture, from the open panel on.</summary>
    public enum Way
    {
        Closes,
        ClosesAfterItsSecretHasLeft,
        ClosesAfterItIsNoSecretAnyMore,
        IsHiddenBefore,
    }

    [TestMethod]
    [DataRow(Way.Closes)]
    [DataRow(Way.ClosesAfterItsSecretHasLeft)]
    [DataRow(Way.ClosesAfterItIsNoSecretAnyMore)]
    [DataRow(Way.IsHiddenBefore)]
    public void ASecretThatFades_IsInNoPicture(Way way)
    {
        // The same with two secrets. A picture that tells something of them is not the same.
        var (one, other) = (Play(ThemeColor.Ink), Play(ThemeColor.Signal));
        for (var i = 0; i < one.Count; i++)
        {
            Assert.IsTrue(BitmapComparison.Compare(one[i], other[i]).IsEqual, $"Picture {i}");
        }

        List<Bitmap> Play(ThemeColor color)
        {
            var isOpen = new State<bool>(true);
            var field = new Field(new Probe(60, 40) { Fill = color });
            var panel = new VStack(field);
            using var app = new TestApplication(() => new Window("Test")
            {
                Width = 200,
                Height = 150,
                Content = new VStack(new If(() => isOpen.Value, () => panel).Transition(Transition.Fade, Motion.Quarter)),
            });
            app.FinishMotion();
            var pictures = new List<Bitmap> { app.Capture() };
            switch (way)
            {
                case Way.ClosesAfterItsSecretHasLeft:
                    panel.Remove(field);
                    break;
                case Way.ClosesAfterItIsNoSecretAnyMore:
                    field.IsSecret = false;
                    break;
                case Way.IsHiddenBefore:
                    app.ChangeState(WindowState.Hidden);
                    panel.Remove(field);
                    app.Turn();
                    pictures.Add(app.Capture());
                    app.ChangeState(WindowState.None);
                    break;
            }

            isOpen.Value = false;
            app.Turn();
            pictures.Add(app.Capture());
            for (var i = 0; i < 4; i++)
            {
                app.Advance(TimeSpan.FromMilliseconds(40));
                pictures.Add(app.Capture());
            }

            app.FinishMotion();
            pictures.Add(app.Capture());
            return pictures;
        }
    }

    [TestMethod]
    public void ASecretThatFades_IsInNoPictureOfAnOverlay()
    {
        var isOpen = new State<bool>(true);
        var (one, other) = (Play(ThemeColor.Ink), Play(ThemeColor.Signal));
        Assert.IsTrue(BitmapComparison.Compare(one, other).IsEqual);

        Bitmap Play(ThemeColor color)
        {
            isOpen = new State<bool>(true);
            using var app = TestApplication.Show(new VStack(
                new If(() => isOpen.Value, () => new Field(new Probe(60, 40) { Fill = color })).Transition(Transition.Fade, Motion.Quarter)));
            isOpen.Value = false;
            app.Turn();

            // It makes a scene of its own, which is the same one for the app.
            app.Inspector.ShowOverlay(app.Window, OverlayContent.Redraws);
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(40));
            return app.Capture();
        }
    }

    [TestMethod]
    public void WhatHasNoSecret_IsSeenWhileItFades()
    {
        var isOpen = new State<bool>(true);
        using var app = TestApplication.Show(new VStack(
            new Field(new Probe(20, 20)),
            new If(() => isOpen.Value, static () => new Probe(60, 40) { Fill = ThemeColor.Ink }).Transition(Transition.Fade, Motion.Quarter)), Moving.Options);
        app.Capture();
        app.Window.InvalidateScene();
        app.Turn();
        isOpen.Value = false;
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(40));
        var fading = app.Capture();
        app.FinishMotion();
        Assert.IsFalse(BitmapComparison.Compare(fading, app.Capture()).IsEqual);
    }

    [TestMethod]
    public void TheWatch_IsNoWorkOfTheApp()
    {
        // It has to remember the secret in each scene.
        var probe = new Probe(20, 20);
        using var app = TestApplication.Show(new Field(probe));
        var value = 0;

        // From a picture on, the inspector keeps each scene too.
        app.Capture();
        Assert.AreEqual(0, app.Allocations(() =>
        {
            probe.Fill = ++value % 2 == 0 ? ThemeColor.Ink : ThemeColor.Signal;
            app.Turn();
        }));
    }

    private sealed class Field : Visual
    {
        public Field(Visual content) => AddChild(content);

        public bool IsSecret { get; set; } = true;

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.TextBox, IsSecret);
    }
}
