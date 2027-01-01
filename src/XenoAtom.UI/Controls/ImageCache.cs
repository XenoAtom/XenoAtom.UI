// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>Loads the image files of an application, and keeps the last ones. All threads can use it.</summary>
internal sealed class ImageCache
{
    // About eight images as large as a window. Those that are shown now stay in memory without it.
    private const long MaxCacheBytes = 64L << 20;

    // An entry without pixels, or with a few of them, takes memory too.
    private const int MaxImages = 1024;

    // A photo with 64 million pixels.
    private const long MaxImageBytes = 256L << 20;

    // The formats pack an area of one color about a thousand times. A file that promises much more than that lies, and its memory would be for nothing.
    private const long LargeImageBytes = 16L << 20;
    private const long MaxPacking = 4096;

    private readonly Dictionary<string, LinkedListNode<Entry>> _images = new(StringComparer.Ordinal);

    // The one that was used last is the first.
    private readonly LinkedList<Entry> _order = new();
    private readonly SemaphoreSlim _gate;

    // What was read before this look is too old: the app has read the file again, or the file has gone. It counts as long as something loads.
    private readonly Dictionary<string, long> _tooOld = new(StringComparer.Ordinal);
    private int _loading;
    private long _byteCount;
    private long _lastLook;

    /// <summary>Creates a cache that is empty.</summary>
    /// <param name="isInOrder">
    /// Whether one file loads after the other, for a test that compares pictures. Otherwise two images of one file load at the same time, and it depends on the
    /// computer whether the small one gets the pixels of the large one.
    /// </param>
    public ImageCache(bool isInOrder = false) => _gate = new SemaphoreSlim(isInOrder ? 1 : Math.Clamp(Environment.ProcessorCount / 2, 1, 4));

    /// <summary>For a test: holds each answer until this task has ended, just before the image gets it. So the test decides what happens first.</summary>
    internal Func<string, Task>? Answering { get; set; }

    /// <summary>Gets the memory of all pixels in it.</summary>
    public long ByteCount
    {
        get
        {
            lock (_images)
            {
                return _byteCount;
            }
        }
    }

    /// <summary>Gets how many files it knows.</summary>
    public int Count
    {
        get
        {
            lock (_images)
            {
                return _images.Count;
            }
        }
    }

    /// <summary>Gets what is known of a file, without a look at the file.</summary>
    /// <param name="path">The path as the app has written it.</param>
    public LoadedImage? Find(string path)
    {
        // A path with a wrong character finds nothing here, and the load says what is wrong.
        return path.Contains('\0') ? null : FindComplete(GetCompletePath(path));
    }

    /// <summary>Loads a file, or takes it from the cache when it is still the same.</summary>
    /// <param name="path">The path as the app has written it.</param>
    /// <param name="fit">How the image fills the room.</param>
    /// <param name="room">The room in pixels of the display. For an empty one, only the size is read.</param>
    /// <param name="isAgain">Whether the file is read in any case. It can be another one with the same length and time.</param>
    /// <param name="cancellationToken">Ends the work.</param>
    public async Task<LoadedImage> LoadAsync(string path, ImageFit fit, SizeF64 room, bool isAgain, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        lock (_images)
        {
            _loading++;
        }

        try
        {
            var complete = GetCompletePath(path);
            for (var attempt = 1; ; attempt++)
            {
                var look = Interlocked.Increment(ref _lastLook);
                LoadedImage image;
                try
                {
                    image = await Task.Run(() => Read(complete, isAgain), cancellationToken).ConfigureAwait(false);
                    if (!image.IsEnoughFor(fit, room))
                    {
                        var divisor = LoadedImage.GetDivisor(image.PixelSize, fit, room);
                        var size = new Size32(DivideUp(image.PixelSize.Width, divisor), DivideUp(image.PixelSize.Height, divisor));

                        // Colors that are nearly right are better than no image.
                        var options = new BitmapDecodeOptions { MinSize = size, MaxBytes = MaxImageBytes, IgnoreUnsupportedProfile = true };
                        var bitmap = await Bitmap.LoadAsync(complete, options, cancellationToken).ConfigureAwait(false);
                        if (GetStamp(new FileInfo(complete)) != image.Stamp)
                        {
                            // Somebody has written the file meanwhile, so the size and the pixels can be of two images.
                            if (attempt < 3)
                            {
                                continue;
                            }

                            throw new IOException($"The file \"{complete}\" changes all the time.");
                        }

                        image = image with { Divisor = divisor, Bitmap = Shrink(bitmap, size) };
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    Remove(complete, look);
                    throw;
                }

                Add(image, look, isAgain);
                return image;
            }
        }
        finally
        {
            lock (_images)
            {
                if (--_loading == 0)
                {
                    _tooOld.Clear();
                }
            }

            _gate.Release();
        }
    }

    /// <summary>Keeps an image.</summary>
    /// <param name="image">The image.</param>
    /// <param name="look">The number of the look at the file that has found it. A large file can come after a newer one that has taken its place.</param>
    /// <param name="isAgain">Whether its pixels are newer in any case.</param>
    internal void Add(LoadedImage image, long look, bool isAgain)
    {
        lock (_images)
        {
            if (_tooOld.GetValueOrDefault(image.Path) > look)
            {
                return;
            }

            if (isAgain)
            {
                _tooOld[image.Path] = look;
            }

            if (_images.TryGetValue(image.Path, out var node))
            {
                var (old, oldLook) = node.Value;
                if (oldLook > look && (isAgain || old.Stamp != image.Stamp))
                {
                    return;
                }

                if (!isAgain && old.Stamp == image.Stamp && old.Bitmap is not null && (image.Bitmap is null || old.Divisor <= image.Divisor))
                {
                    // Another load has brought as many pixels. They are as old as before.
                    return;
                }

                Remove(node);
            }

            if (image.ByteCount > MaxCacheBytes / 2)
            {
                // It would push out all others.
                return;
            }

            _images.Add(image.Path, _order.AddFirst(new Entry(image, look)));
            _byteCount += image.ByteCount;
            while (_byteCount > MaxCacheBytes || _images.Count > MaxImages)
            {
                Remove(_order.Last!);
            }
        }
    }

    /// <summary>Lets go of all images. Those that are shown stay with who shows them.</summary>
    public void Clear()
    {
        lock (_images)
        {
            _images.Clear();
            _order.Clear();
            _byteCount = 0;
        }
    }

    /// <summary>Makes a bitmap smaller by a whole number, for the formats that only give all pixels.</summary>
    internal static Bitmap Shrink(Bitmap bitmap, Size32 size)
    {
        var step = Math.Min(bitmap.Width / size.Width, bitmap.Height / size.Height);
        if (step < 2 || bitmap.Format != BitmapFormat.Rgba8Srgb)
        {
            return bitmap;
        }

        // The mean of colors is only right when they count as much as they are seen.
        var pixels = bitmap.Alpha == BitmapAlpha.Straight ? bitmap.ConvertTo(bitmap.Format, BitmapAlpha.PremultipliedEncoded) : bitmap;
        var small = new Size32(DivideUp(pixels.Width, step), DivideUp(pixels.Height, step));
        return Bitmap.Create(small, pixels.Format, pixels.Alpha, (pixels, step), static (target, state) =>
        {
            var (source, step) = state;
            var width = DivideUp(source.Width, step);
            var into = MemoryMarshal.Cast<byte, uint>(target);
            for (var y = 0; y * step < source.Height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    into[(y * width) + x] = GetMean(source, x * step, y * step, step);
                }
            }
        });
    }

    private static uint GetMean(Bitmap bitmap, int left, int top, int step)
    {
        var (right, bottom) = (Math.Min(left + step, bitmap.Width), Math.Min(top + step, bitmap.Height));
        uint r = 0, g = 0, b = 0, a = 0;
        for (var y = top; y < bottom; y++)
        {
            foreach (var pixel in MemoryMarshal.Cast<byte, uint>(bitmap.GetRow(y))[left..right])
            {
                r += pixel & 0xFF;
                g += (pixel >> 8) & 0xFF;
                b += (pixel >> 16) & 0xFF;
                a += pixel >> 24;
            }
        }

        var count = (uint)((right - left) * (bottom - top));
        var half = count / 2;
        return ((r + half) / count) | (((g + half) / count) << 8) | (((b + half) / count) << 16) | (((a + half) / count) << 24);
    }

    private static int DivideUp(int value, int divisor) => value <= 0 ? 0 : ((value - 1) / divisor) + 1;

    private static string GetCompletePath(string path) => Path.GetFullPath(path, AppContext.BaseDirectory);

    // Looks at the file. A pipe or a device has no length, and to open it could take forever.
    private LoadedImage Read(string path, bool isAgain)
    {
        var file = new FileInfo(path);
        if (!file.Exists)
        {
            throw new FileNotFoundException($"There is no file \"{path}\".", path);
        }

        var stamp = GetStamp(file);
        if (!isAgain && FindComplete(path) is { } known && known.Stamp == stamp)
        {
            return known;
        }

        if (file.Length == 0)
        {
            throw new BitmapDecodeException(BitmapDecodeError.UnknownFormat, $"The file \"{path}\" is empty.");
        }

        var info = BitmapInfo.Read(path);
        var (size, natural) = (info.Size, info.NaturalSize);
        var bytes = 4.0 * size.Width * size.Height;
        return bytes > LargeImageBytes && bytes / MaxPacking > file.Length
            ? throw new BitmapDecodeException(BitmapDecodeError.LimitExceeded, $"The file \"{path}\" promises {size.Width} × {size.Height} pixels, and has only {file.Length} bytes.")
            : new LoadedImage(path, stamp, size, new SizeF64(natural.Width, natural.Height), 1, null);
    }

    private static (long Length, DateTime WrittenAt) GetStamp(FileInfo file) => file.Exists ? (file.Length, file.LastWriteTimeUtc) : default;

    private LoadedImage? FindComplete(string path)
    {
        lock (_images)
        {
            if (!_images.TryGetValue(path, out var node))
            {
                return null;
            }

            _order.Remove(node);
            _order.AddFirst(node);
            return node.Value.Image;
        }
    }

    // The file cannot be shown any more, so the next image does not begin with what it was.
    internal void Remove(string path, long look)
    {
        lock (_images)
        {
            _tooOld[path] = Math.Max(look, _tooOld.GetValueOrDefault(path));
            if (_images.TryGetValue(path, out var node) && node.Value.Look <= look)
            {
                Remove(node);
            }
        }
    }

    private void Remove(LinkedListNode<Entry> node)
    {
        _order.Remove(node);
        _images.Remove(node.Value.Image.Path);
        _byteCount -= node.Value.Image.ByteCount;
    }

    private readonly record struct Entry(LoadedImage Image, long Look);
}
