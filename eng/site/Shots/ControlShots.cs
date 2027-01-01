// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Pages;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>The pictures of the pages about the controls: a card for the overview, the sample in four looks, and each example of the gallery.</summary>
internal static class ControlShots
{
    // Around the control in its window. A picture that is cut from it has room on each side.
    private const double Margin = 120;

    private const double CardWidth = 360;
    private const double CardHeight = 260;

    // Two for each unit of a card in a row of three
    private const int CardPixels = 780;

    // A small control is drawn larger, so that it does not look lost in its card
    private const double LargestCardScale = 1.7;

    private static readonly ShotLook[] s_modes = [new("dark", Theme.Nocturne), new("light", Theme.Aubade)];
    private static readonly ShotLook[] s_looks = [.. s_modes, new("marcato", Theme.Marcato), new("draft", Theme.Aubade, new DraftSkin())];

    // The words are the ones on the page
    private static readonly (string Name, ControlState State)[] s_states =
        [("Normal", ControlState.Normal), ("Hovered", ControlState.Hovered), ("Pressed", ControlState.Pressed), ("Focused", ControlState.Focused), ("Off", ControlState.Disabled)];

    public static IEnumerable<Shot> All => ControlList.All.SelectMany(Create);

    public static string GetExampleName(ControlPage page, int index) => $"control-{page.Slug}-{index + 1}";

    /// <summary>Gets the states of a control on its page, and the names of their pictures.</summary>
    public static IEnumerable<(string State, string Shot)> GetStates(ControlPage page)
        => page.One is null ? [] : s_states.Select(state => (state.Name, $"control-{page.Slug}-{state.Name.ToLowerInvariant()}"));

    private static IEnumerable<Shot> Create(ControlPage page)
    {
        var sample = page.Gallery.Sample?.Create ?? (() => page.Gallery.Stage!().Control);
        yield return new Shot<bool>($"control-{page.Slug}-card", () => (CreateWindow(page.Card ?? sample, isCard: true), true), OpenCard)
        {
            Size = new SizeF64(page.CardPart is null ? CardWidth - 40 + (2 * Margin) : page.Room.Width, CardHeight + (2 * Margin)), Widths = [CardPixels], Quality = 80,
            Part = app => GetCard(page.Card is null && page.CardPart is { } part ? part(app) : FindContent(app), page.SmallestCardScale),
        };
        yield return new Shot<bool>($"control-{page.Slug}", () => (CreateWindow(page.Main ?? sample, isCard: false), true), Open)
        {
            Size = GetSize(page), Scale = 2, Quality = 80, Looks = s_looks, Title = page.Opens, Moves = page.Moves, MovingQuality = 40,
            Part = app => page.Opens is { } title ? RectF64.FromSize(0, 0, app.FindWindow(title).Size.Width, app.FindWindow(title).Size.Height) : Inflate(FindContent(app), 24),
        };
        for (var i = 0; page.HasExamples && i < page.Gallery.Examples.Length; i++)
        {
            var example = page.Gallery.Examples[i];
            Func<Visual> create = example.Create == DiskFolders.Create ? static () => DiskFolders.Create("/home/ada", drives: null) : example.Create;
            yield return new Shot<bool>(GetExampleName(page, i), () => (CreateWindow(create, isCard: false), true), (app, _) => page.ExampleSteps?.Invoke(app))
            {
                Size = GetSize(page), Scale = 2, Quality = 80, Looks = s_modes, Part = static app => Inflate(FindContent(app), 24),
            };
        }

        foreach (var ((_, name), (_, state)) in GetStates(page).Zip(s_states))
        {
            // All states of a control have one size, so that they stand in a line
            yield return new Shot<bool>(name, () => (CreateWindow(() => page.One!().Id("one"), isCard: true), true), (app, _) => { state.Set(app, app.Find("one")); app.FinishMotion(); })
            {
                Size = new SizeF64(220 + (2 * Margin), 120 + (2 * Margin)), Scale = 2, Quality = 80, Looks = s_modes, Part = static app => Inflate(app.Find("one").Bounds, 14),
            };
        }

        void Open(TestApplication app, bool _) => page.Steps?.Invoke(app);

        void OpenCard(TestApplication app, bool _)
        {
            if (page.Card is null)
            {
                page.Steps?.Invoke(app);
            }

            page.CardSteps?.Invoke(app);
            if (page.Card is not null)
            {
                app.Advance(TimeSpan.FromMilliseconds(700)); // A spinner waits before it shows itself
            }
        }
    }

    private static SizeF64 GetSize(ControlPage page) => new(page.Room.Width + (2 * Margin), page.Room.Height + (2 * Margin));

    private static Window CreateWindow(Func<Visual> create, bool isCard)
    {
        var window = new Window("Control")
        {
            FrameKind = WindowFrameKind.None,
            Content = new VStack(create()) { Padding = new InsetsF64(Margin), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Top },
        };
        if (isCard)
        {
            // The ground of a card on the page (--card in ui.scss)
            window.Background = new ThemeColor(Color.Parse(Application.Current.Theme.Mode == ThemeMode.Dark ? "#0D121B" : "#FFFFFF"));
        }

        return window;
    }

    /// <summary>Finds the part of the window in which there is anything, also a menu or a shadow.</summary>
    /// <param name="app">The app.</param>
    /// <param name="tolerance">How far a pixel can be from the ground and still counts as ground, from 0 to 255. A few leave out the end of a large shadow.</param>
    public static RectF64 FindContent(TestApplication app, int tolerance = 0)
    {
        var bitmap = app.Capture(new CaptureOptions { Scale = 1, ShowSecrets = true });
        var (width, height) = (bitmap.Size.Width, bitmap.Size.Height);
        var pixels = bitmap.Pixels;
        var size = pixels.Length / (width * height);
        var ground = pixels[..size];
        var (left, top, right, bottom) = (width, height, 0, 0);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (IsOther(pixels.Slice(((y * width) + x) * size, size), ground, tolerance))
                {
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(bottom, y + 1));
                }
            }
        }

        return right == 0 ? throw new InvalidOperationException("The window shows nothing.") : new RectF64(left, top, right, bottom);
    }

    private static bool IsOther(ReadOnlySpan<byte> pixel, ReadOnlySpan<byte> ground, int tolerance)
    {
        for (var i = 0; i < pixel.Length; i++)
        {
            if (Math.Abs(pixel[i] - ground[i]) > tolerance)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the part for a card. What fits stands in the middle. Something larger begins in the card and leaves it at the right or below.</summary>
    private static RectF64 GetCard(RectF64 content, double smallestScale)
    {
        const double Space = 28;
        var scale = Math.Clamp(Math.Min((CardWidth - (2 * Space)) / content.Width, (CardHeight - (2 * Space)) / content.Height), smallestScale, LargestCardScale);
        var (width, height, space) = (CardWidth / scale, CardHeight / scale, Space / scale);
        var x = content.Width > width - space ? content.Left - space : content.Left - ((width - content.Width) / 2);
        var y = content.Height > height - space ? content.Top - space : content.Top - ((height - content.Height) / 2);
        return RectF64.FromSize(Math.Max(0, x), Math.Max(0, y), width, height);
    }

    public static RectF64 Inflate(RectF64 content, double distance)
        => new(Math.Max(0, content.Left - distance), Math.Max(0, content.Top - distance), content.Right + distance, content.Bottom + distance);
}
