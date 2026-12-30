// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Testing;

/// <summary>Draws a control in all its states, themes and densities into one picture, for a person or for a comparison with a file.</summary>
/// <remarks><code>StateSheet.Capture(static () => new Button("Save")).Save("button.png");</code></remarks>
public static class StateSheet
{
    private const string ControlId = "xaui-sheet";

    // In units.
    private const int Gap = 10;

    /// <summary>Draws a control in each state that it can have, in the three themes and densities.</summary>
    /// <param name="create">Creates the control, a new one each time.</param>
    /// <returns>The picture.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    public static Bitmap Capture(Func<Visual> create) => Capture(create, new StateSheetOptions());

    /// <summary>Draws a control in some states, themes and densities.</summary>
    /// <param name="create">Creates the control, a new one each time. When it holds a secret, use a value that is none: the picture shows it.</param>
    /// <param name="options">What the picture has.</param>
    /// <returns>The picture.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">There is nothing to see of the control.</exception>
    public static Bitmap Capture(Func<Visual> create, StateSheetOptions options)
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(options);
        var states = options.States.IsDefaultOrEmpty ? GetStates(create) : options.States;
        var rows = new List<Bitmap[]>();
        foreach (var skin in options.Skins)
        {
            foreach (var theme in options.Themes)
            {
                foreach (var density in options.Densities)
                {
                    var look = theme with { Density = density };
                    rows.Add([DrawText($"{theme.Name}, {density}", look, options.Scale), .. states.Select(state => Draw(create, state, look, skin, options.Scale))]);
                }
            }
        }

        if (rows.Count == 0)
        {
            throw new ArgumentException("The sheet has no skin, no theme or no density.", nameof(options));
        }

        rows.Insert(0, [DrawText(" ", options.Themes[0], options.Scale), .. states.Select(state => DrawText(state.Name, options.Themes[0], options.Scale))]);
        return Arrange(rows, (int)Math.Round(Gap * options.Scale));
    }

    private static ImmutableArray<ControlState> GetStates(Func<Visual> create)
    {
        using var app = Show(create(), Theme.Nocturne, Skin.Default, scale: 1);
        return ControlState.GetFor(app.Inspector.GetVisual(app.Find(ControlId).Target) is Panel { Children: [var control] } ? control : throw new InvalidOperationException("The control is gone."));
    }

    private static Bitmap Draw(Func<Visual> create, ControlState state, Theme theme, Skin skin, double scale)
    {
        using var app = Show(create(), theme, skin, scale);
        var control = app.Find<Visual>(static visual => visual.Parent is { Id: ControlId });
        state.Set(app, control);
        app.Turn();
        app.FinishMotion();
        return control.Capture(new CaptureOptions { ShowSecrets = true });
    }

    private static Bitmap DrawText(string text, Theme theme, double scale)
    {
        using var app = Show(new TextBlock(text) { Kind = TextKind.Caption, MinWidth = 1 }, theme, Skin.Default, scale);
        return app.Capture(app.Find(ControlId).Bounds);
    }

    private static TestApplication Show(Visual control, Theme theme, Skin skin, double scale)
    {
        // A sheet is the same with one thread, and a failure of it needs no record.
        var app = new TestApplication(
            () => new Window("Sheet") { Width = 1000, Height = 800, Content = new HStack(new VStack(control) { Id = ControlId }) { Padding = new InsetsF64(40) } },
            new TestOptions { Scale = scale, Threads = TestThreads.One, RecordFolder = null });
        try
        {
            app.Application.Use(theme).Use(skin);
            app.Turn();
            return app;
        }
        catch
        {
            app.Dispose();
            throw;
        }
    }

    /// <summary>Puts pictures into columns and rows. The background of a row is the one of its text.</summary>
    private static Bitmap Arrange(List<Bitmap[]> rows, int gap)
    {
        var widths = Enumerable.Range(0, rows[0].Length).Select(column => rows.Max(row => row[column].Size.Width) + (2 * gap)).ToArray();
        var heights = rows.Select(row => row.Max(static cell => cell.Size.Height) + (2 * gap)).ToArray();
        var size = new Size32(widths.Sum(), heights.Sum());
        return Bitmap.Create(size, BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, (rows, widths, heights, gap), static (bytes, state) =>
        {
            var pixels = MemoryMarshal.Cast<byte, ColorRgba8>(bytes);
            var width = state.widths.Sum();
            var top = 0;
            for (var i = 0; i < state.rows.Count; i++)
            {
                var left = 0;

                // Not the one of a control, which can have a glow.
                var background = MemoryMarshal.Cast<byte, ColorRgba8>(state.rows[i][0].ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight).GetRow(0))[0];
                for (var j = 0; j < state.widths.Length; j++)
                {
                    var cell = state.rows[i][j].ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight);
                    for (var y = 0; y < state.heights[i]; y++)
                    {
                        var row = pixels.Slice(((top + y) * width) + left, state.widths[j]);
                        row.Fill(background);
                        var line = y - ((state.heights[i] - cell.Size.Height) / 2);
                        if (line >= 0 && line < cell.Size.Height)
                        {
                            MemoryMarshal.Cast<byte, ColorRgba8>(cell.GetRow(line))[..cell.Size.Width].CopyTo(row[state.gap..]);
                        }
                    }

                    left += state.widths[j];
                }

                top += state.heights[i];
            }
        });
    }
}
