// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace WindowsSample;

/// <summary>Opens each kind of window, and shows what the system says about this one.</summary>
internal static class MainWindow
{
    public static Window Create()
    {
        var window = new Window("Windows") { Width = 460, Height = 680, MinWidth = 420, MinHeight = 640, PlacementKey = "main", Background = ThemeColor.Chassis };
        var isMoving = new State<bool>(false);
        var isRight = new State<bool>(false);
        window.Content = new VStack(
            new Plate(
                new VStack(
                    new TextBlock("This window").Kind(TextKind.Title),
                    new TextBlock(() => $"{window.Size.Width:0.##} × {window.Size.Height:0.##} units with the scale {window.Scale:0.##}"),
                    new TextBlock(() => $"State: {window.State}"),
                    new HStack(
                        new Button("Large").Click(() => Toggle(window, WindowState.Maximized)),
                        new Button("Whole display").Click(() => Toggle(window, WindowState.FullScreen)),
                        new Button("Hide for 3 seconds").Click(() => _ = HideAsync(window))).Spacing(8)).Spacing(12)).Padding(16).HorizontalAlignment(HorizontalAlignment.Stretch),
            new Plate(
                new VStack(
                    new TextBlock("Others").Kind(TextKind.Title),
                    new HStack(
                        new Button("On its own").Click(() => Show(new Window("On its own") { Width = 300, Height = 160, PlacementKey = "other", Content = Text("It opens where it was closed.") })),
                        new Button("Above this one").Click(() => Show(new Window("Above") { Width = 300, Height = 160, Owner = window, Content = Text("It stays above its owner.") }))).Spacing(8),
                    new HStack(
                        new Button("A question").Click(() => _ = Question.AskAsync(window)),
                        new Button("That asks").Click(() => Show(CreateAsking()))).Spacing(8),
                    new HStack(
                        new Button("With a menu").Click(() => Show(OwnTitle.CreateWindow())),
                        new Button("Title of the system").Click(() => Show(new Window("Title of the system") { Width = 300, Height = 160, FrameKind = WindowFrameKind.System, Content = Text("The system draws the title.") }))).Spacing(8)).Spacing(12)).Padding(16).HorizontalAlignment(HorizontalAlignment.Stretch),
            new Plate(Popups.Create()).Padding(16).HorizontalAlignment(HorizontalAlignment.Stretch),
            new Plate(
                new VStack(
                    new Button(new TextBlock(() => isMoving.Value ? "Stop" : "Move")).Click(() =>
                    {
                        isMoving.Value = !isMoving.Value;
                        _ = MoveAsync(isMoving, isRight);
                    }),
                    new Plate(new TextBlock("A note")).IsQuiet(true).Padding(8).HorizontalAlignment(() => isRight.Value ? HorizontalAlignment.End : HorizontalAlignment.Start).Animate(Motion.Quarter))
                    .Spacing(12).HorizontalAlignment(HorizontalAlignment.Stretch)).Padding(16).HorizontalAlignment(HorizontalAlignment.Stretch)).Spacing(3).Padding(3).HorizontalAlignment(HorizontalAlignment.Stretch);
        return window;
    }

    private static void Show(Window window) => Application.Current.Show(window);

    private static Visual Text(string text) => new Plate(new TextBlock(text)).Padding(16);

    private static void Toggle(Window window, WindowState state) => window.State = (window.State & state) != 0 ? WindowState.None : state;

    private static async Task HideAsync(Window window)
    {
        window.State = WindowState.Hidden;
        await Task.Delay(TimeSpan.FromSeconds(3));
        window.State = WindowState.None;
        window.Activate();
    }

    // While the window is hidden, the value goes on to change and nothing is drawn.
    private static async Task MoveAsync(State<bool> isMoving, State<bool> isRight)
    {
        while (isMoving.Value)
        {
            isRight.Value = !isRight.Value;
            await Task.Delay(TimeSpan.FromSeconds(1));
        }
    }

    /// <summary>Creates a window that closes only after a question.</summary>
    private static Window CreateAsking()
    {
        var window = new Window("That asks") { Width = 300, Height = 160, Content = Text("Close it with the button on its title.") };
        window.Closing += async e => e.IsCanceled = !await Question.AskAsync(window);
        return window;
    }
}
