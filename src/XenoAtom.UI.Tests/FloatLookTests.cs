// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the recipes of a toast and of a dialog say about their place, their content and their motion.</summary>
[TestClass]
public sealed class FloatLookTests
{
    private readonly Button _button = new("Delete");

    [TestMethod]
    [DataRow("Nocturne", false)]
    [DataRow("Aubade", true)]
    [DataRow("Marcato", false)]
    public void Toasts_LookLikeTheRecipe(string name, bool isRightToLeft)
    {
        using var app = Show();
        app.Window.Use(new[] { Theme.Nocturne, Theme.Aubade, Theme.Marcato }.Single(theme => theme.Name == name));
        app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        app.Run(() =>
        {
            Toast.Show(_button, new Lamp("Update 1.8.2 is installed", LampState.Ok));
            Toast.Show(_button, new HStack(new Icon(Icons.Trash), "3 files are in the trash") { Spacing = 8 }, new Command("Undo", static () => { }) { Gesture = KeyGesture.Primary(Key.Z) });
            Toast.Show(_button, new HStack(new Lamp("Copying 1,204 files", LampState.Busy), new TextBlock("64 %") { Kind = TextKind.Numeric }) { Spacing = 12 });
        });
        app.Turn();
        app.FinishMotion();
        app.Capture().Verify(name);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Toast_StandsInTheLowerCorner(bool isRightToLeft)
    {
        using var app = Show();
        app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        app.Run(() => Toast.Show(_button, "A longer text than the other one"));
        app.Run(() => Toast.Show(_button, "Short"));
        app.Turn();
        app.FinishMotion();
        foreach (var name in new[] { "A longer text than the other one", "Short" })
        {
            var bounds = app.Find(Role.Status, name).Bounds;
            Assert.AreEqual(16, isRightToLeft ? bounds.Left : 400 - bounds.Right, .01);
        }

        Assert.AreEqual(220 - 40, app.Find(Role.Status, "Short").Bounds.Bottom, .01);
    }

    [TestMethod]
    public void Button_ShowsItsKeys_AndHasNoHintThatSaysThemAgain()
    {
        using var app = Show();
        var undo = new Command("Undo", static () => { }) { Gesture = KeyGesture.Primary(Key.Z) };
        app.Run(() => Toast.Show(_button, "In the trash", undo));
        app.Turn();
        Assert.IsNull(app.Find(Role.Button, "Undo").Help);
        undo.Description = "Brings the files back";
        app.Run(() => Toast.Show(_button, "Again", undo));
        app.Turn();
        Assert.AreEqual("Brings the files back", app.Find(Role.Status, "Again").Find(Role.Button).Help);
    }

    [TestMethod]
    public void Toast_StaysWhileTheWorkGoesOn()
    {
        using var app = Show();
        var done = new State<int>(0);
        Toast toast = null!;
        app.Run(() => toast = Toast.Show(_button, new TextBlock(() => $"Copying, {done.Value} %")));
        app.Run(() => toast.StaysOpen = true);
        app.Advance(TimeSpan.FromMinutes(1));
        Assert.IsTrue(toast.IsOpen);
        app.Run(() => (done.Value, toast.StaysOpen) = (100, false));
        app.Advance(TimeSpan.FromSeconds(3.9));
        Assert.IsTrue(toast.IsOpen && app.Exists(Role.Status, "Copying, 100 %"));
        app.Advance(TimeSpan.FromSeconds(.2));
        Assert.IsFalse(toast.IsOpen);

        // Nothing starts again when it is closed.
        app.Run(() => (toast.StaysOpen, toast.StaysOpen) = (true, false));
        app.Turn();
        Assert.IsFalse(toast.IsOpen);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Dialog_GrowsFromWhatHasAsked_BehindAScrimWithoutAnEdge(bool isReduced)
    {
        using var app = Show();
        app.Window.WithAnimatedControls();
        app.Application.ReducesMotion = isReduced;
        app.FinishMotion();
        app.Run(() => _ = Dialog.AskAsync(_button, "Sure?"));
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(100));
        var middle = app.Capture();
        app.FinishMotion();
        var end = app.Capture();

        // The four corners are dimmed alike in each picture, and the dialog has another place in the first one only when it moves.
        foreach (var picture in new[] { middle, end })
        {
            // The shadow of the dialog changes the lowest digit of a color there.
            var (right, bottom) = (picture.Size.Width - 1, picture.Size.Height - 1);
            var corner = GetLight(picture, right, 0);
            Assert.AreEqual(corner, GetLight(picture, right, bottom), 6);
            Assert.AreEqual(corner, GetLight(picture, 0, bottom), 6);
        }

        middle.Verify(isReduced ? "reduced" : "grows");
    }

    private static int GetLight(Bitmap picture, int x, int y)
    {
        var pixel = MemoryMarshal.Cast<byte, ColorRgba8>(picture.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight).GetRow(y))[x];
        return pixel.R + pixel.G + pixel.B;
    }

    private TestApplication Show() => new(() => new Window("Test") { Width = 400, Height = 220, Content = new VStack(_button) });
}
