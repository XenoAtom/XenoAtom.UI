// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Pictures of what has just left, or of a look from before: they never show a secret, and they do not outlive the scene that has them.</summary>
[TestClass]
public sealed partial class LeavingEdgeTests
{
    /// <summary>What happens to a secret in the turn in which its last picture begins to fade.</summary>
    public enum End
    {
        IsRemoved,
        IsNoSecretAnyMore,
        IsHidden,
    }

    [TestMethod]
    [DataRow(End.IsRemoved, true)]
    [DataRow(End.IsRemoved, false)]
    [DataRow(End.IsNoSecretAnyMore, true)]
    [DataRow(End.IsNoSecretAnyMore, false)]
    [DataRow(End.IsHidden, true)]
    [DataRow(End.IsHidden, false)]
    public void SecretInALeavingPicture_StaysCovered(End end, bool isInspectedBefore) => AssertSameWithEachColor(color =>
    {
        var isOpen = new State<bool>(true);
        var secret = new Secret(color);
        var panel = new VStack(new Probe(30, 10), secret);
        return (new VStack(new If(() => isOpen.Value, () => panel).Transition(Transition.Fade, Motion.Quarter)), app =>
        {
            Change(panel, secret, end);
            isOpen.Value = false;
            app.Turn();
        });
    }, isInspectedBefore);

    [TestMethod]
    [DataRow(End.IsRemoved, true)]
    [DataRow(End.IsRemoved, false)]
    [DataRow(End.IsNoSecretAnyMore, true)]
    [DataRow(End.IsNoSecretAnyMore, false)]
    [DataRow(End.IsHidden, true)]
    [DataRow(End.IsHidden, false)]
    public void SecretInAnOldLook_StaysCovered(End end, bool isInspectedBefore) => AssertSameWithEachColor(color =>
    {
        var secret = new Secret(color);
        var panel = new VStack(secret);

        // The handler runs in the turn in which the button is not pressed any more.
        return (new VStack(new Button(panel) { Width = 100, Height = 60 }.Click(() => Change(panel, secret, end))), app =>
        {
            var place = new PointF64(50, 30);
            app.MovePointer(place);
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left });
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
        });
    }, isInspectedBefore);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void StructureThatIsHiddenWhileItsContentLeaves_ForgetsThePicture(bool isInTheSameTurn)
    {
        var isOpen = new State<bool>(true);
        var structure = new If(() => isOpen.Value, () => new Probe(40, 20) { Fill = ThemeColor.Accent }).Transition(Transition.Fade, Motion.Quarter);
        var around = new VStack(structure).Animate(Motion.Quarter);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(around, new Probe(10, 10) { Fill = ThemeColor.Ink }) }, scale: 1);
        isOpen.Value = false;
        if (!isInTheSameTurn)
        {
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(10));
        }

        around.IsVisible = false;
        app.Turn();
        around.IsVisible = true;
        app.Turn();
        app.FinishMotion();
        Assert.IsFalse(app.Window.View!.Scenes.Front.Groups.ToArray().Any(static group => group.IsLeaving));
    }

    private static void Change(VStack panel, Secret secret, End end)
    {
        switch (end)
        {
            case End.IsRemoved:
                panel.Remove(secret);
                break;
            case End.IsNoSecretAnyMore:
                secret.IsOpen = true;
                secret.Fill = ThemeColor.Ink;
                break;
            case End.IsHidden:
                secret.IsVisible = false;
                break;
        }
    }

    /// <summary>Does the same with two secrets of another color. A picture without secrets does not tell them apart.</summary>
    private static void AssertSameWithEachColor(Func<ThemeColor, (Visual Content, Action<TestApplication> Change)> create, bool isInspectedBefore)
    {
        var (first, second) = (GetPictures(ThemeColor.Accent), GetPictures(ThemeColor.Signal));
        Assert.IsFalse(BitmapComparison.Compare(first[^1], second[^1]).IsEqual, "The user sees the fade.");
        for (var i = 0; i < first.Length - 1; i++)
        {
            Assert.IsTrue(BitmapComparison.Compare(first[i], second[i]).IsEqual, $"picture {i}");
        }

        Bitmap[] GetPictures(ThemeColor color)
        {
            var (content, change) = create(color);
            using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = content }.WithAnimatedControls(), scale: 1);
            var pictures = new List<Bitmap>();
            if (isInspectedBefore)
            {
                pictures.Add(app.Inspector.Render(default).Bitmap!);
            }

            change(app);
            pictures.Add(app.Inspector.Render(default).Bitmap!);
            app.Advance(TimeSpan.FromMilliseconds(40));
            pictures.Add(app.Inspector.Render(default).Bitmap!);

            // Another scene, in which the picture goes on.
            app.Window.Background = ThemeColor.Plate;
            app.Turn();
            pictures.Add(app.Inspector.Render(default).Bitmap!);
            pictures.Add(app.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!);
            return [.. pictures];
        }
    }

    private sealed partial class Secret : Visual
    {
        public Secret(ThemeColor fill) => (Fill, Width, Height) = (fill, 60, 20);

        [Bindable]
        public partial bool IsOpen { get; set; }

        [Bindable]
        public partial ThemeColor Fill { get; set; }

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, !IsOpen);

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(context.Bounds, Fill);
    }
}
