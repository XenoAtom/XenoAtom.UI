// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>Takes a picture of an example of the guide.</summary>
internal static class GuideShot
{
    /// <summary>The first window of the app. The code of a page gets it with a change, in the place of <c>null!</c>.</summary>
    public const string MainWindow = "Application.Current.Windows[0]";

    // Around the example in its window, with room for a menu or a shadow
    private const double Margin = 40;

    /// <summary>Takes the visual of an example, cut to its size.</summary>
    /// <param name="name">The name of the picture.</param>
    /// <param name="example">The example.</param>
    /// <param name="width">The width that it has.</param>
    /// <param name="height">The height that it has, or 0 for the one that it wants.</param>
    /// <param name="steps">What somebody does before the picture is taken.</param>
    /// <param name="culture">The culture of the user.</param>
    /// <param name="hasPlates">Whether the example has plates, which are seen on the lower ground of a window.</param>
    /// <param name="isMoving">Whether the picture shows a motion as the steps leave it.</param>
    public static Shot Part(string name, Example example, double width = 480, double height = 0, Action<TestApplication>? steps = null, string culture = "", bool hasPlates = false, bool isMoving = false)
        => View(name, example.Create, width, height, steps, culture, hasPlates, isMoving);

    /// <summary>Takes a visual, cut to its size.</summary>
    public static Shot View(string name, Func<Visual> create, double width = 480, double height = 0, Action<TestApplication>? steps = null, string culture = "", bool hasPlates = false, bool isMoving = false)
        => new Shot<bool>(name, () => (new Window("Example") { FrameKind = WindowFrameKind.None, Background = hasPlates ? ThemeColor.Chassis : ThemeColor.Plate, Content = Place(create(), width, height) }, true), (app, _) => steps?.Invoke(app))
        {
            Size = new SizeF64(width + (2 * Margin), (height > 0 ? height : 700) + (2 * Margin)), Scale = 2, Part = static app => ControlShots.Inflate(ControlShots.FindContent(app, tolerance: 6), 24),
            Options = Shot.Desktop with { Culture = CultureInfo.GetCultureInfo(culture), HasMotion = isMoving }, IsMoving = isMoving,
        };

    /// <summary>Takes a whole window.</summary>
    /// <param name="name">The name of the picture.</param>
    /// <param name="create">Creates the first window of the app.</param>
    /// <param name="width">The width of the window.</param>
    /// <param name="height">The height of the window.</param>
    /// <param name="steps">What somebody does before the picture is taken.</param>
    /// <param name="showsFailedParts">Whether a part that fails shows its error, as in an app. Otherwise the program ends with it.</param>
    /// <param name="culture">The culture of the user.</param>
    /// <param name="hasTools">Whether the picture has what is drawn above the app, such as the pointer of an agent.</param>
    public static Shot App(string name, Func<Window> create, double width, double height, Action<TestApplication>? steps = null, bool showsFailedParts = false, string culture = "", bool hasTools = false)
        => new Shot<bool>(name, () => (create(), true), (app, _) => steps?.Invoke(app)) { Size = new SizeF64(width, height), Scale = 2, HasTools = hasTools, Options = Shot.Desktop with { ShowsFailedParts = showsFailedParts, Culture = CultureInfo.GetCultureInfo(culture), Scale = hasTools ? 2 : 1 } };

    /// <summary>Takes the window that an example creates.</summary>
    public static Shot App(string name, Example example, double width, double height, Action<TestApplication>? steps = null, bool showsFailedParts = false)
        => App(name, () => example.Run().OfType<Window>().First(), width, height, steps, showsFailedParts);

    /// <summary>Takes a window in which an example runs when it is open, such as one that shows a dialog.</summary>
    /// <param name="name">The name of the picture.</param>
    /// <param name="create">Creates the window.</param>
    /// <param name="example">The example.</param>
    /// <param name="width">The width of the window.</param>
    /// <param name="height">The height of the window.</param>
    /// <param name="steps">What somebody does after it, before the picture is taken.</param>
    /// <param name="culture">The culture of the user.</param>
    /// <param name="hasTools">Whether the picture has what is drawn above the app, such as the pointer of an agent.</param>
    public static Shot After(string name, Func<Window> create, Example example, double width, double height, Action<TestApplication>? steps = null, string culture = "", bool hasTools = false)
        => App(name, create, width, height, app =>
        {
            app.System.IsDark = app.Application.Theme.Mode == ThemeMode.Dark; // For an example that follows the system
            app.Run(() => example.Run());
            steps?.Invoke(app);
        }, culture: culture, hasTools: hasTools);

    /// <summary>Takes another window than the first one, which an example opens.</summary>
    /// <param name="name">The name of the picture.</param>
    /// <param name="title">The title of the window.</param>
    /// <param name="example">The example.</param>
    /// <param name="steps">What somebody does before the picture is taken.</param>
    public static Shot Other(string name, string title, Example example, Action<TestApplication>? steps = null)
        => new Shot<bool>(name, () => (new Window("Main") { Content = new VStack() }, true), (app, _) =>
        {
            app.Run(() => example.Run());
            steps?.Invoke(app);
        })
        {
            Size = new SizeF64(480, 320), Scale = 2, Title = title, Part = app => RectF64.FromSize(0, 0, app.FindWindow(title).Size.Width, app.FindWindow(title).Size.Height),
        };

    private static VStack Place(Visual visual, double width, double height) => new(new VStack(height > 0 ? visual.Grow(1) : visual) { Width = width, Height = height > 0 ? height : double.NaN, VerticalAlignment = VerticalAlignment.Top })
    {
        Padding = new InsetsF64(Margin),
    };
}
