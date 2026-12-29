// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.InteropServices;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Inspection;

/// <summary>Says which pixels of two pictures differ, and where they are.</summary>
/// <remarks>
/// <code>
/// var comparison = BitmapComparison.Compare(expected, actual);
/// if (!comparison.IsEqual)
/// {
///     Console.WriteLine(comparison);                      // 12 of 46,800 pixels differ, in 1 region: ...
///     comparison.CreateMarkedBitmap()?.Save("diff.png");
/// }
/// </code>
/// <para>
/// Both pictures are compared as <see cref="BitmapFormat.Rgba8Srgb"/> with <see cref="BitmapAlpha.Straight"/>, whatever format they have. So a color that
/// sRGB does not have is compared as the nearest one that this format has. The color of a pixel with an alpha of 0 is not seen, and does not count.
/// </para>
/// </remarks>
public sealed class BitmapComparison
{
    // Changes are put together by tiles of this size. Tiles with a change that touch each other, also at a corner, are one region.
    private const int TileSize = 8;

    // How far the frame of a region is from its pixels in the marked picture.
    private const int FrameDistance = 2;

    private static readonly ColorRgba8 s_different = new(230, 0, 60);
    private static readonly ColorRgba8 s_frame = new(255, 140, 0);

    // Both have the format and the alpha in which they are compared. They are null when the sizes differ.
    private readonly Bitmap? _expected;
    private readonly Bitmap? _actual;
    private readonly Rect32[] _mask;
    private readonly byte _tolerance;
    private readonly Rect32[] _regions = [];

    private BitmapComparison(Bitmap expected, Bitmap actual, byte tolerance, ReadOnlySpan<Rect32> mask)
    {
        (ExpectedSize, ActualSize, _tolerance, _mask) = (expected.Size, actual.Size, tolerance, []);
        if (!HasSameSize)
        {
            return;
        }

        var all = new Rect32(Point32.Zero, ActualSize);
        var parts = new List<Rect32>(mask.Length);
        foreach (var part in mask)
        {
            if (Rect32.Intersect(part, all) is { IsEmpty: false } inside)
            {
                parts.Add(inside);
            }
        }

        _mask = [.. parts];
        _expected = expected.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight);
        _actual = actual.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight);

        Tiles? tiles = null;
        using var rowBuffer = new PooledBuffer<PixelState>(ActualSize.Width);
        var row = rowBuffer.Span;
        for (var y = 0; y < ActualSize.Height; y++)
        {
            if (_mask.Length == 0 && _expected.GetRow(y).SequenceEqual(_actual.GetRow(y)))
            {
                ComparedPixels += row.Length;
                continue;
            }

            CompareRow(_expected, _actual, y, row);
            for (var x = 0; x < row.Length; x++)
            {
                ComparedPixels += row[x] == PixelState.Masked ? 0 : 1;
                if (row[x] == PixelState.Different)
                {
                    DifferentPixels++;
                    (tiles ??= new Tiles(ActualSize)).Add(x, y);
                }
            }
        }

        if (tiles is not null)
        {
            _regions = tiles.GetRegions();
            tiles.Dispose();
            foreach (var region in _regions)
            {
                Bounds = Rect32.Union(Bounds, region);
            }
        }
    }

    private enum PixelState : byte
    {
        Same,
        Different,
        Masked,
    }

    /// <summary>Gets whether the pictures have the same size, and no pixel that counts differs.</summary>
    public bool IsEqual => HasSameSize && DifferentPixels == 0;

    /// <summary>Gets whether the pictures have the same size. When they have not, no pixel is compared.</summary>
    public bool HasSameSize => ExpectedSize == ActualSize;

    /// <summary>Gets the size of the first picture.</summary>
    public Size32 ExpectedSize { get; }

    /// <summary>Gets the size of the second picture.</summary>
    public Size32 ActualSize { get; }

    /// <summary>Gets the number of pixels that were compared: all but those under the mask. It is 0 when the sizes differ.</summary>
    public int ComparedPixels { get; }

    /// <summary>Gets the number of pixels that differ by more than the tolerance.</summary>
    public int DifferentPixels { get; }

    /// <summary>Gets the smallest rectangle with all pixels that differ. It is empty when there are none.</summary>
    public Rect32 Bounds { get; }

    /// <summary>Gets the places where pixels differ, the top one first.</summary>
    /// <remarks>
    /// Each one is the smallest rectangle around changes that are close to each other. Changes that are at most 8 pixels apart are always in one region,
    /// and those with 16 or more unchanged pixels between them are in different ones, unless other changes connect them. The rectangles can overlap.
    /// </remarks>
    public IReadOnlyList<Rect32> Regions => _regions;

    /// <summary>Compares two pictures. Each difference counts.</summary>
    /// <param name="expected">The first picture.</param>
    /// <param name="actual">The second picture.</param>
    /// <returns>What differs.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A picture has too many pixels for a bitmap with four bytes for each pixel.</exception>
    public static BitmapComparison Compare(Bitmap expected, Bitmap actual) => Compare(expected, actual, tolerance: 0);

    /// <summary>Compares two pictures, but not each difference counts.</summary>
    /// <param name="expected">The first picture.</param>
    /// <param name="actual">The second picture.</param>
    /// <param name="tolerance">The largest difference of the red, green, blue or alpha of a pixel, from 0 to 255, that does not count.</param>
    /// <param name="mask">The places that do not count, in pixels. What is outside of the pictures has no effect.</param>
    /// <returns>What differs.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="expected"/> or <paramref name="actual"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A picture has too many pixels for a bitmap with four bytes for each pixel.</exception>
    public static BitmapComparison Compare(Bitmap expected, Bitmap actual, byte tolerance, params ReadOnlySpan<Rect32> mask)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        return new BitmapComparison(expected, actual, tolerance, mask);
    }

    /// <summary>Draws where the pictures differ.</summary>
    /// <returns>
    /// The second picture in pale gray. The pixels that differ are red, each region has an orange frame, and what is under the mask is blue. It is
    /// <see langword="null"/> when the sizes differ.
    /// </returns>
    public Bitmap? CreateMarkedBitmap()
        => _actual is null ? null : Bitmap.Create(ActualSize, BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, this, static (bytes, comparison) => comparison.Mark(bytes));

    /// <summary>Describes the result in one line.</summary>
    /// <returns>The description. It does not depend on the culture.</returns>
    public override string ToString()
    {
        var culture = CultureInfo.InvariantCulture;
        if (!HasSameSize)
        {
            return string.Create(culture, $"The sizes differ: {ExpectedSize.Width} × {ExpectedSize.Height} and {ActualSize.Width} × {ActualSize.Height} pixels.");
        }

        if (DifferentPixels == 0)
        {
            return string.Create(culture, $"None of {ComparedPixels:N0} pixels differs.");
        }

        var regions = _regions.Length == 1 ? "1 region" : string.Create(culture, $"{_regions.Length:N0} regions");
        return string.Create(culture, $"{DifferentPixels:N0} of {ComparedPixels:N0} pixels differ, in {regions}: {Bounds.Width} × {Bounds.Height} pixels at ({Bounds.Left}, {Bounds.Top}).");
    }

    private void CompareRow(Bitmap expected, Bitmap actual, int y, Span<PixelState> result)
    {
        var first = expected.GetRow(y);
        var second = actual.GetRow(y);
        for (var x = 0; x < result.Length; x++)
        {
            result[x] = IsSame(first.Slice(x * 4, 4), second.Slice(x * 4, 4), _tolerance) ? PixelState.Same : PixelState.Different;
        }

        foreach (var part in _mask)
        {
            if (y >= part.Top && y < part.Bottom)
            {
                result[part.Left..part.Right].Fill(PixelState.Masked);
            }
        }

        static bool IsSame(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, int tolerance)
        {
            if (Math.Abs(first[3] - second[3]) > tolerance)
            {
                return false;
            }

            // Nobody sees the color of a pixel that is not there.
            return first[3] == 0 || second[3] == 0
                || Math.Abs(first[0] - second[0]) <= tolerance && Math.Abs(first[1] - second[1]) <= tolerance && Math.Abs(first[2] - second[2]) <= tolerance;
        }
    }

    private void Mark(Span<byte> bytes)
    {
        var pixels = MemoryMarshal.Cast<byte, ColorRgba8>(bytes);
        var (width, height) = (ActualSize.Width, ActualSize.Height);
        using var rowBuffer = new PooledBuffer<PixelState>(width);
        var row = rowBuffer.Span;
        for (var y = 0; y < height; y++)
        {
            CompareRow(_expected!, _actual!, y, row);
            var source = MemoryMarshal.Cast<byte, ColorRgba8>(_actual!.GetRow(y));
            for (var x = 0; x < width; x++)
            {
                // Dark is what is dark and not transparent. A quarter of it is left, so that the marks are easy to see.
                var color = source[x];
                var dark = (255 - (color.R * 54 + color.G * 183 + color.B * 19) / 256) * color.A / 255;
                var light = (byte)(255 - dark / 4);
                pixels[y * width + x] = row[x] switch
                {
                    PixelState.Different => s_different,
                    PixelState.Masked => new ColorRgba8((byte)(light - 60), (byte)(light - 30), light),
                    _ => new ColorRgba8(light, light, light),
                };
            }
        }

        foreach (var region in _regions)
        {
            var (left, top, right, bottom) = (region.Left - FrameDistance, region.Top - FrameDistance, region.Right + FrameDistance - 1, region.Bottom + FrameDistance - 1);
            for (var x = left; x <= right; x++)
            {
                Frame(pixels, x, top);
                Frame(pixels, x, bottom);
            }

            for (var y = top; y <= bottom; y++)
            {
                Frame(pixels, left, y);
                Frame(pixels, right, y);
            }
        }

        void Frame(Span<ColorRgba8> pixels, int x, int y)
        {
            if ((uint)x < (uint)width && (uint)y < (uint)height && pixels[y * width + x] != s_different)
            {
                pixels[y * width + x] = s_frame;
            }
        }
    }

    /// <summary>Finds the changes that are close to each other.</summary>
    private sealed class Tiles : IDisposable
    {
        private readonly int _columns;
        private PooledBuffer<Rect32> _tiles;

        public Tiles(Size32 size)
        {
            _columns = (size.Width + TileSize - 1) / TileSize;
            _tiles.Rent(_columns * ((size.Height + TileSize - 1) / TileSize));
            _tiles.Span.Clear();
        }

        public void Dispose() => _tiles.Dispose();

        public void Add(int x, int y)
        {
            ref var tile = ref _tiles.Span[y / TileSize * _columns + x / TileSize];
            tile = Rect32.Union(tile, Rect32.FromSize(x, y, 1, 1));
        }

        /// <summary>Gets the regions. After this no tile is left.</summary>
        public Rect32[] GetRegions()
        {
            var regions = new List<Rect32>();
            var next = new Stack<int>();
            for (var i = 0; i < _tiles.Length; i++)
            {
                var region = Rect32.Empty;
                Take(i, ref region, next);
                while (next.TryPop(out var tile))
                {
                    var (column, row) = (tile % _columns, tile / _columns);
                    for (var y = Math.Max(row - 1, 0); y <= Math.Min(row + 1, _tiles.Length / _columns - 1); y++)
                    {
                        for (var x = Math.Max(column - 1, 0); x <= Math.Min(column + 1, _columns - 1); x++)
                        {
                            Take(y * _columns + x, ref region, next);
                        }
                    }
                }

                if (!region.IsEmpty)
                {
                    regions.Add(region);
                }
            }

            regions.Sort(static (left, right) => (left.Top, left.Left).CompareTo((right.Top, right.Left)));
            return [.. regions];
        }

        private void Take(int index, ref Rect32 region, Stack<int> next)
        {
            ref var tile = ref _tiles.Span[index];
            if (!tile.IsEmpty)
            {
                region = Rect32.Union(region, tile);
                tile = Rect32.Empty;
                next.Push(index);
            }
        }
    }
}
