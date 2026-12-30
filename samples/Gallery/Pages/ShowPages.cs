// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Pages;

/// <summary>What only shows something.</summary>
internal static class ShowPages
{
    private const string Group = "Show";
    private const string Doc = "doc/display.md";

    public static GalleryPage[] All { get; } =
    [
        new("Image", Group, Icons.Image, "A photo or another image, from a file or from memory. It loads for the size in which it is shown, and the app never waits.")
        {
            Stage = static () =>
            {
                var image = new Image(ImageSample.CreateEvening()) { Name = "An evening", Width = 160, Height = 100 };
                return new Stage(image, Knob.Choice("Fit", image.Bind.Fit), Knob.Number("Width", image.Bind.Width, 20, 300), Knob.Number("Height", image.Bind.Height, 20, 300));
            },
            Sample = ("ImageSample.cs", ImageSample.Create),
            Doc = Doc,
        },
        new("Lamp", Group, Icons.Power, "A small light with a word that says the state. The color is never alone.")
        {
            Stage = static () =>
            {
                var lamp = new Lamp("Running", LampState.Ok);
                return new Stage(lamp, Knob.Choice("State", lamp.Bind.State));
            },
            Examples =
            [
                new("All states", "Only a lamp for work that goes on shines.", static () => new WrapStack(
                    new Lamp("Stopped", LampState.Off),
                    new Lamp("Running", LampState.Ok),
                    new Lamp("Starting", LampState.Busy),
                    new Lamp("Almost full", LampState.Caution),
                    new Lamp("Failed", LampState.Fault)) { Spacing = 16, LineSpacing = 8 }),
            ],
            Sample = ("LampSample.cs", LampSample.Create),
            Doc = Doc,
        },
        new("Key cap", Group, Icons.Keyboard, "Keys as a person finds them on the keyboard. A Mac shows signs, and the others words.")
        {
            Stage = static () => new Stage(new KeyCap(KeyGesture.Primary(Key.F, KeyModifiers.Alt))),
            Examples = [new("One after the other", null, static () => new KeyCap(KeyGesture.Primary(Key.K).Then(KeyGesture.Primary(Key.S))))],
            Sample = ("KeyCapSample.cs", KeyCapSample.Create),
            Doc = "doc/around.md",
        },
        new("Progress bar", Group, Icons.Download, "How far something is. A light runs over it when nobody knows.")
        {
            Stage = static () =>
            {
                var bar = new ProgressBar { Name = "Copying files", Value = .64, Width = 200 };
                return new Stage(
                    bar,
                    Knob.Choice("Value", bar.Bind.Value, ("null", null), ("0", 0), ("0.3", .3), ("0.64", .64), ("1", 1)),
                    Knob.Switch("IsFailed", bar.Bind.IsFailed));
            },
            Examples =
            [
                new("Nobody knows how long", "A piece runs through the bar. With reduced motion it stands still in the middle.", static () => new ProgressBar { Name = "Looking for updates" }),
                new("It has stopped", "The bar stays where it was, and a text says why.", static () => new VStack(
                    new ProgressBar { Name = "Copying files", Value = .4, IsFailed = true },
                    new TextBlock("The disk is full.")) { Spacing = 4, Width = 200 }),
            ],
            Sample = ("ProgressBarSample.cs", ProgressBarSample.Create),
            Doc = Doc,
        },
        new("Spinner", Group, Icons.Sync, "Something goes on, and it will not take long.")
        {
            Stage = static () => new Stage(new Spinner { Name = "Reading the packages" }),
            Examples = [new("With a text", "It comes only when an answer takes longer than an eighth, so quick work does not flash.", static () => new HStack(new Spinner(), "Reading 214 packages") { Spacing = 8 })],
            Sample = ("SpinnerSample.cs", SpinnerSample.Create),
            Doc = Doc,
        },
    ];
}
