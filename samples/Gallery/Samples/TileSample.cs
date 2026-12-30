// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Pictures as tiles of one size, or as a wall where each one keeps its shape.</summary>
internal static class TileSample
{
    internal sealed record Photo(int Number, double Shape, ImageSource Picture)
    {
        public string Name => $"Evening {Number}";
    }

    public static Visual Create()
    {
        var isWall = new State<bool>(false);
        var size = new State<double>(120);
        var tiles = CreateTiles(CreatePhotos(60));
        tiles.Height = 260;
        tiles.Bind.TileWidth.BindTo(size);
        tiles.ShapeBy(() => isWall.Value ? static photo => photo.Shape : null)
            .RowHeight(() => isWall.Value ? size.Value * .75 : double.NaN)
            .Spacing(() => isWall.Value ? 3 : 8)
            .TilePadding(() => new InsetsF64(isWall.Value ? 0 : 6));
        return new VStack(
            new Plate(tiles) { Padding = new InsetsF64(4) },
            new WrapStack(
                new Switch("As a wall").IsOn(isWall),
                new Slider(size) { Minimum = 80, Maximum = 220, Name = "Size of the tiles", Width = 160 }) { Spacing = 16 }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };

        // The name is below the picture, and there is none on a wall.
        TileView<Photo, int> CreateTiles(BindableList<Photo> photos) => new(photos, static photo => photo.Number, photo => new VStack(
            new Image { Fit = ImageFit.Cover, HorizontalAlignment = HorizontalAlignment.Stretch }.Source(() => photo.Value.Picture).Grow(1).Height(() => isWall.Value ? double.NaN : size.Value * .6),
            new If(() => !isWall.Value, () => new TextBlock(() => photo.Value.Name).Trimming(TextTrimming.End))) { Spacing = 4 })
        {
            Name = "Evenings",
            ItemText = static photo => photo.Name,
            SelectionMode = SelectionMode.Several,
        };
    }

    internal static BindableList<Photo> CreatePhotos(int count) => new(Enumerable.Range(1, count).Select(static i =>
    {
        ReadOnlySpan<double> shapes = [1.5, 1.33, .75, 1.78, 1, 1.5, .67, 1.4];
        var shape = shapes[i % shapes.Length];
        return new Photo(i, shape, Draw(i, shape));
    }));

    /// <summary>A sun above hills, in the colors of another evening each time.</summary>
    private static Bitmap Draw(int number, double shape) => Bitmap.Create(new Size32((int)(96 * shape), 96), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, (Number: number, Width: (int)(96 * shape)), static (pixels, evening) =>
    {
        var (width, warm, high) = (evening.Width, evening.Number * 53 % 100 / 100d, 24 + (evening.Number * 31 % 30));
        for (var i = 0; i < width * 96; i++)
        {
            var (x, y) = (i % width, i / width);
            var hill = 66 + (9 * Math.Sin((x + (evening.Number * 9)) / 15d)) + (4 * Math.Sin(x / 5d));
            var sun = Math.Sqrt(Math.Pow(x - (width * .65), 2) + Math.Pow(y - high, 2));
            (double R, double G, double B) color = y > hill ? (.1, .14 + (warm * .1), .22)
                : sun < 11 ? (1, .82, .5)
                : (.3 + (warm * .5) + (y / 240d), .35 + (y / 260d), .75 - (warm * .35) - (y / 400d));
            (pixels[4 * i], pixels[(4 * i) + 1], pixels[(4 * i) + 2], pixels[(4 * i) + 3]) = (ToByte(color.R), ToByte(color.G), ToByte(color.B), 255);
        }

        static byte ToByte(double value) => (byte)Math.Clamp(value * 255, 0, 255);
    });
}
