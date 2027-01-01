// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Pages;
using Gallery.Shell;
using Studio;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The page of the gallery with a 3D scene. There is no GPU here, so these tests have all but its picture, which <c>XenoAtom.UI.Sdl.Tests</c> checks.</summary>
[TestClass]
public sealed class GallerySceneTests
{
    [TestMethod]
    public void WithoutAGpu_ThePageSaysIt()
    {
        using var app = Open();
        var view = app.Find<SceneView<StudioState>>();
        Assert.AreEqual(SceneStatus.NotSupported, view.Visual.Status);
        Assert.IsTrue(app.Exists(Role.Slider, "Roughness"), "What is beside it can be used.");
        Assert.IsFalse(app.Exists(Role.Button, "Turn the objects"), "Nothing is over a scene that is not there.");
    }

    [TestMethod]
    public void AClick_SelectsAnObject_AndADragTurnsTheCamera()
    {
        using var app = Open();
        var view = app.Find<SceneView<StudioState>>().Visual;
        var place = app.Find<SceneView<StudioState>>().Bounds;
        Assert.AreEqual(0, view.State.Selected);

        Click("Soft cube");
        Assert.AreEqual(2, view.State.Selected);
        Assert.Contains("Soft cube is selected", view.Description!);
        app.Find(Role.Slider, "Size").Fill("2");
        Assert.AreEqual(2, view.State.Objects[2].Size);

        // A drag changes the camera and not what is selected.
        var camera = view.State.Camera;
        app.MovePointer(new PointF64(place.Left + 60, place.Top + 60));
        app.PointerDown();
        app.MovePointer(new PointF64(place.Left + 160, place.Top + 60));
        app.PointerUp();
        Assert.AreEqual(2, view.State.Selected);
        Assert.AreNotEqual(camera.Yaw, view.State.Camera.Yaw);
        Assert.AreEqual(camera.Distance, view.State.Camera.Distance);

        // And the object is found where it is now.
        Click("Glazed ball");
        Assert.AreEqual(1, view.State.Selected);
        app.PressKey(Key.Plus);
        Assert.IsLessThan(camera.Distance, view.State.Camera.Distance);

        void Click(string name)
        {
            var state = view.State;
            var item = state.Objects.Single(item => item.Name == name);
            var (x, y) = state.Project(item.Center, place.Width / place.Height)!.Value;
            app.MovePointer(new PointF64(place.Left + (x * place.Width), place.Top + (y * place.Height)));
            app.PointerDown();
            app.PointerUp();
        }
    }

    [TestMethod]
    public void AfterAGlide_NothingRuns()
    {
        var (model, count) = (new StudioModel(), 0);
        using var app = TestApplication.Show(new TextBlock(() =>
        {
            count++;
            return $"{model.State.Camera.Yaw:0.000}";
        }));
        app.Run(() => model.Glide(StudioState.Start with { Yaw = 1 }));
        for (var i = 0; i < 60; i++)
        {
            app.Advance(TimeSpan.FromSeconds(1) / 60);
        }

        Assert.AreEqual($"{1:0.000}", app.Find<TextBlock>().Name!);
        var last = count;
        for (var i = 0; i < 60; i++)
        {
            app.Advance(TimeSpan.FromSeconds(1) / 60);
        }

        Assert.AreEqual(last, count);
    }

    [TestMethod]
    public void WithLessMotion_TheCameraIsThereAtOnce()
    {
        var model = new StudioModel();
        using var app = TestApplication.Show(new TextBlock(() => $"{model.State.Camera.Yaw:0.000}"));
        app.Run(() =>
        {
            app.Application.ReducesMotion = true;
            model.Glide(StudioState.Start with { Yaw = 1 });
        });
        Assert.AreEqual($"{1:0.000}", app.Find<TextBlock>().Name!);
    }

    [TestMethod]
    public void TheCamera_GlidesAfterAButton_AndStopsForTheHand()
    {
        var model = new StudioModel();
        using var app = TestApplication.Show(new TextBlock(() => $"{model.State.Camera.Yaw:0.000}"));
        app.Run(() => model.Glide(StudioState.Start with { Yaw = 1 }));
        app.Advance(TimeSpan.FromMilliseconds(200));
        var yaw = double.Parse(app.Find<TextBlock>().Name!, System.Globalization.CultureInfo.CurrentCulture);
        Assert.IsTrue(yaw > StudioState.Start.Yaw && yaw < 1, $"{yaw} is on the way.");
        app.Run(() => model.Hold(StudioState.Start with { Yaw = 2 }));
        Assert.AreEqual($"{2:0.000}", app.Find<TextBlock>().Name!);
        app.Run(() => model.Glide(StudioState.Start));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual($"{StudioState.Start.Yaw:0.000}", app.Find<TextBlock>().Name!);
    }

    private static TestApplication Open()
    {
        var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "3D scene" }));
        app.Resize(new SizeF64(1500, 900));
        return app;
    }
}
