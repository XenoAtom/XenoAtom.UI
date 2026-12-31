// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>A look in which a picture is taken.</summary>
/// <param name="Ending">The end of the names of its files.</param>
/// <param name="Theme">The theme.</param>
/// <param name="Skin">The skin, or <see langword="null"/> for the usual one.</param>
internal sealed record ShotLook(string Ending, Theme Theme, Skin? Skin = null);

/// <summary>A picture of the website: an app, what somebody does in it, and the part that is shown. It is taken in each of its themes.</summary>
/// <param name="name">The name of its files, such as <c>files</c> for <c>files-dark.webp</c>.</param>
internal abstract class Shot(string name)
{
    // The window draws its title, as on each desktop. The day is a Thursday in summer, so that dates and times say something.
    private static readonly TestOptions s_desktop = new()
    {
        Features = new TestOptions().Features | PlatformFeatures.WindowParts,
        Start = new DateTimeOffset(2026, 7, 9, 16, 20, 0, TimeSpan.Zero),
        WaitsForImages = true,
    };

    public string Name { get; } = name;

    /// <summary>Gets the size of the window, in units.</summary>
    public SizeF64 Size { get; init; } = new(1500, 900);

    /// <summary>Gets the looks. A page has the first one in the dark mode and the second one in the light mode, unless it asks for one of them by its name.</summary>
    public ShotLook[] Looks { get; init; } = [new("dark", Theme.Nocturne), new("light", Theme.Aubade)];

    /// <summary>Gets the widths of the files in pixels, the smallest first. The app is drawn again for each, so its texts are as sharp as in a window.</summary>
    public int[] Widths { get; init; } = [800, 1500, 2400];

    /// <summary>Gets the pixels of the only file for each unit, or 0 to use <see cref="Widths"/>. It is for a picture whose size depends on what is in it.</summary>
    public double Scale { get; init; }

    /// <summary>Gets how good the files are, from 0 to 100. A photo needs less than a thin line.</summary>
    public int Quality { get; init; } = 82;

    /// <summary>Gets the part of the window that is shown, or <see langword="null"/> for all of it.</summary>
    public Func<TestApplication, RectF64>? Part { get; init; }

    /// <summary>Gets the title of the window in the picture, or <see langword="null"/> when the app has only one.</summary>
    public string? Title { get; init; }

    /// <summary>Gets what happens in the moving picture, which begins with the still one, or <see langword="null"/> when there is only the still one.</summary>
    public Action<Film>? Moves { get; init; }

    /// <summary>Gets the pixels of the moving picture for each unit. It has many frames, so it can have fewer than the still one.</summary>
    public double MovingScale { get; init; } = 1.5;

    /// <summary>Gets how good the frames of the moving picture are, from 0 to 100.</summary>
    public int MovingQuality { get; init; } = 50;

    /// <summary>Gets whether there is a moving picture in a look: in the two that follow the mode of the page.</summary>
    public bool MovesIn(ShotLook look) => Moves is not null && look.Ending is ("dark" or "light");

    /// <summary>Takes the frames of the moving picture.</summary>
    /// <param name="app">The app, as the still picture shows it.</param>
    /// <param name="options">The part and the scale.</param>
    /// <param name="take">Gets each frame.</param>
    public void TakeFrames(TestApplication app, CaptureOptions options, Action<Bitmap> take)
    {
        var film = new Film(app, over => take(Draw(over)));
        Moves!(film);

        Bitmap Draw(FilmOver? over)
        {
            var picture = Capture(app, options);
            if (over is null)
            {
                return picture;
            }

            var part = options.Region ?? RectF64.FromSize(0, 0, Size.Width, Size.Height);
            var frame = new PictureRecorder();
            frame.DrawImage(picture, RectF64.FromSize(0, 0, picture.Width, picture.Height));
            over(frame, Matrix3x2F64.CreateTranslation(-part.Left, -part.Top) * Matrix3x2F64.CreateScale(options.Scale));
            return frame.ToBitmap(new Size32(picture.Width, picture.Height), new RenderOptions());
        }
    }

    /// <summary>Gets the computer on which the app runs.</summary>
    public TestOptions Options { get; init; } = s_desktop;

    /// <summary>Gets whether the picture shows a motion as the steps leave it.</summary>
    public bool IsMoving { get; init; }

    /// <summary>Gets whether the picture has what is drawn above the app, such as the pointer of an agent. It is then the last frame of the only window, in the scale of its display.</summary>
    public bool HasTools { get; init; }

    /// <summary>Draws the app.</summary>
    public Bitmap Capture(TestApplication app, CaptureOptions options) => HasTools ? app.Capture() : Title is { } title ? app.FindWindow(title).Capture(options) : app.Capture(options);

    /// <summary>Writes what a screen reader gets of the app.</summary>
    public string ReadTree(ShotLook look)
    {
        using var app = Open(look);
        return Title is { } title ? app.FindWindow(title).GetTree() : app.GetTree();
    }

    /// <summary>Opens the app and does the steps.</summary>
    public abstract TestApplication Open(ShotLook look);

    /// <summary>Gets the computer of most pictures.</summary>
    public static TestOptions Desktop => s_desktop;
}

/// <summary>A picture of an app whose steps need more than its window.</summary>
/// <typeparam name="T">What the steps work with, such as the model of the app.</typeparam>
/// <param name="name">The name of its files.</param>
/// <param name="create">Creates the window, on the thread of the app.</param>
/// <param name="steps">What somebody does before the picture is taken.</param>
internal sealed class Shot<T>(string name, Func<(Window Window, T App)> create, Action<TestApplication, T> steps) : Shot(name)
{
    /// <inheritdoc/>
    public override TestApplication Open(ShotLook look)
    {
        T model = default!;
        var app = new TestApplication(() =>
        {
            Application.Current.Use(look.Theme);
            if (look.Skin is { } skin)
            {
                Application.Current.Use(skin);
            }

            (var window, model) = create();
            (window.Width, window.Height) = (Size.Width, Size.Height);
            return window;
        }, Options);
        try
        {
            app.Activate();
            app.FinishMotion();
            steps(app, model);
            if (!IsMoving)
            {
                app.FinishMotion();
            }

            return app;
        }
        catch
        {
            app.Dispose();
            throw;
        }
    }
}
