// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>An image of a file, and one in memory.</summary>
[TestClass]
public sealed class ImageTests
{
    private static readonly string s_missing = Path.Combine(Path.GetTempPath(), "xaui-no-such-folder", "nothing.png");
    private string _folder = null!;

    [TestInitialize]
    public void Start() => _folder = Directory.CreateTempSubdirectory("xaui-image-").FullName;

    [TestCleanup]
    public void End() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void Image_KeepsTheContract()
    {
        var (first, second) = (CreateBitmap(40, 30), CreateBitmap(30, 40));
        ControlContract.Verify(() => new Image(first) { Name = "Alps" }, new ContractOptions { Change = image => ((Image)image).Source = ReferenceEquals(((Image)image).Source, first) ? second : first });
        ControlContract.Verify(static () => new Image { Name = "Nothing", Width = 40, Height = 30 });
    }

    [TestMethod]
    public void Image_LooksLikeTimbre()
    {
        var bitmap = CreateBitmap(60, 40);
        StateSheet.Capture(
            () => new WrapStack(
                new Image(bitmap),
                new Image(bitmap) { Width = 90, Height = 90 },
                new Image(bitmap) { Width = 90, Height = 90, Fit = ImageFit.Cover },
                new Image(bitmap) { Width = 90, Height = 90, Fit = ImageFit.Fill },
                new Image(s_missing) { Width = 60, Height = 40 }) { Spacing = 8, LineSpacing = 8, Width = 220 },
            new StateSheetOptions
            {
                Scale = 1,
                Densities = [Density.Regular],
                Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
                Skins = [Skin.Default, new DraftSkin()],
                States =
                [
                    new("The file is missing", static (app, _) =>
                    {
                        var image = Images(app.Window).Last();
                        app.WaitUntil(() => image.Error is not null);
                    }),
                ],
            }).Verify();
    }

    [TestMethod]
    public void AFile_IsLoadedForItsPlace()
    {
        var path = Save("large.png", 800, 400);
        var image = new Image(path) { Name = "Alps", Width = 90, Height = 45 };
        using var app = TestApplication.Show(image);
        Assert.IsTrue(app.Find(Role.Image, "Alps").States.HasFlag(SemanticStates.Busy) || image.Shown is not null);
        app.WaitUntil(() => image.Shown is not null);
        Assert.AreEqual(new Size32(100, 50), image.Shown!.Size);
        Assert.AreEqual(new SizeF64(800, 400), image.NaturalSize);
        Assert.IsFalse(app.Find(Role.Image, "Alps").States.HasFlag(SemanticStates.Busy));

        // A larger place needs more pixels, and has the old ones until then. A smaller one needs nothing.
        (image.Width, image.Height) = (300, 150);
        app.Turn();
        Assert.IsNotNull(image.Shown);
        app.WaitUntil(() => image.Shown.Size == new Size32(400, 200));
        (image.Width, image.Height) = (20, 10);
        app.Turn();
        app.SetScale(2);
        Assert.AreEqual(new Size32(400, 200), image.Shown.Size);
        (image.Width, image.Height) = (300, 150);
        app.WaitUntil(() => image.Shown.Size == new Size32(800, 400));
    }

    [TestMethod]
    [DataRow(".jpg")]
    [DataRow(".png")]
    public void SmallerPixels_HaveTheSameColors(string extension)
    {
        var path = Save($"half{extension}", 640, 320);
        var image = new Image(path) { Width = 80, Height = 40 };
        using var app = TestApplication.Show(image);
        app.WaitUntil(() => image.Shown is not null);
        var pixels = MemoryMarshal.Cast<byte, uint>(((Bitmap)image.Shown!).Pixels);
        Assert.AreEqual(80 * 40, pixels.Length);
        AssertColor(0xFF2040E0, pixels[(20 * 80) + 10]);
        AssertColor(0xFF40C040, pixels[(20 * 80) + 70]);

        static void AssertColor(uint expected, uint actual)
        {
            for (var shift = 0; shift < 32; shift += 8)
            {
                Assert.AreEqual((double)((expected >> shift) & 0xFF), (actual >> shift) & 0xFF, 6, $"{actual:X8}");
            }
        }
    }

    [TestMethod]
    public void TwoSizesOfAFile_GetTheSamePixels_InAPictureOfATest()
    {
        var path = Save("photo.png", 1600, 800);
        for (var i = 0; i < 8; i++)
        {
            var (large, small) = (new Image(path) { Name = "Large", Width = 800, Height = 400 }, new Image(path) { Name = "Small", Width = 40, Height = 20 });
            using var app = new TestApplication(() => new Window("Photo") { Content = new VStack(large, small) }, new TestOptions { WaitsForImages = true });
            Assert.AreSame(large.Shown, small.Shown, "The small one comes later, and takes what is there.");
        }
    }

    [TestMethod]
    public void Transparent_StaysTransparent()
    {
        // Red beside nothing. The mean is half as much red, and not a dark one.
        var bitmap = new Bitmap(new Size32(2, 2), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, [255, 0, 0, 255, 0, 0, 0, 0, 255, 0, 0, 255, 0, 0, 0, 0]);
        var small = ImageCache.Shrink(bitmap, new Size32(1, 1));
        CollectionAssert.AreEqual(new byte[] { 128, 0, 0, 128 }, small.Pixels.ToArray());
        Assert.AreEqual(new Size32(2, 1), ImageCache.Shrink(CreateBitmap(5, 3), new Size32(1, 1)).Size);
    }

    [TestMethod]
    public void WithoutASize_ItHasThatOfTheImage()
    {
        var path = Save("alps.png", 120, 60);
        var (free, wide, high, narrow) = (new Image(path), new Image(path) { Width = 60 }, new Image(path) { Height = 90 }, new Image(path));
        using var app = TestApplication.Show(new VStack(free, wide, high, new VStack(narrow) { Width = 40 }));
        app.WaitUntil(() => Images(app.Window).All(static image => image.Shown is not null));
        Assert.AreEqual(new SizeF64(120, 60), free.Size);
        Assert.AreEqual(new SizeF64(60, 30), wide.Size);
        Assert.AreEqual(new SizeF64(180, 90), high.Size);
        Assert.AreEqual(new SizeF64(40, 20), narrow.Size);
    }

    [TestMethod]
    public void WhatWasLoaded_IsThereInTheSameFrame()
    {
        var path = Save("alps.png", 64, 64);
        var first = new Image(path);
        var stack = new VStack(first);
        using var app = TestApplication.Show(stack);
        app.WaitUntil(() => first.Shown is not null);
        var second = new Image(path);
        stack.Add(second);
        app.Turn();
        Assert.AreSame(first.Shown, second.Shown);
        Assert.AreEqual(first.Size, second.Size);
    }

    [TestMethod]
    public void TheCache_HasALimit()
    {
        var images = Enumerable.Range(0, 12).Select(index => new Image(Save($"{index}.png", 1500, 1500)) { Width = 1500, Height = 1500 }).ToArray();
        using var app = TestApplication.Show(new ZStack(images));
        app.WaitUntil(() => images.All(static image => image.Shown is not null));
        Assert.IsGreaterThan(40L << 20, app.Application.Images.ByteCount);
        Assert.IsLessThanOrEqualTo(64L << 20, app.Application.Images.ByteCount);
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow("missing.png")]
    [DataRow("")]
    [DataRow("a\0b.png")]
    [DataRow(".")]
    [DataRow("empty.png")]
    [DataRow("text.png")]
    [DataRow("short.png")]
    [DataRow("liar.png")]
    [DataRow("larger.png")]
    [DataRow("photo.gif")]
    public void AFileThatCannotBeShown_CostsNothing(string name)
    {
        File.WriteAllBytes(Path.Combine(_folder, "empty.png"), []);
        File.WriteAllText(Path.Combine(_folder, "text.png"), new string('x', 100_000));
        File.WriteAllBytes(Path.Combine(_folder, "short.png"), File.ReadAllBytes(Save("whole.png", 300, 300))[..200]);
        File.WriteAllBytes(Path.Combine(_folder, "liar.png"), CreatePng(7000, 7000));
        File.WriteAllBytes(Path.Combine(_folder, "larger.png"), CreatePng(int.MaxValue, int.MaxValue));
        File.WriteAllBytes(Path.Combine(_folder, "photo.gif"), [.. "GIF89a"u8, 0xFF, 0xFF, 0xFF, 0xFF, 0x80, 0, 0]);
        var image = new Image(name is "" or "a\0b.png" ? name : Path.Combine(_folder, name)) { Name = "Alps", Width = 7000, Height = 7000 };
        using var app = TestApplication.Show(image);
        app.WaitUntil(() => image.Error is not null);
        Assert.IsNull(image.Shown);
        Assert.IsFalse(image.IsLoading);
        Assert.AreEqual("This image cannot be shown.", app.Find(Role.Image, "Alps").Error);

        // The second time nothing is warm any more that the test itself needs.
        var watch = Stopwatch.StartNew();
        var before = GC.GetTotalAllocatedBytes();
        image.Reload();
        app.Turn();
        app.WaitUntil(() => image.Error is not null);
        Assert.IsLessThan(16 << 20, GC.GetTotalAllocatedBytes() - before);
        Assert.IsLessThan(5, watch.Elapsed.TotalSeconds);
    }

    [TestMethod]
    public void AnImageThatLeaves_GetsNothingAnyMore()
    {
        var path = Save("alps.png", 900, 900);
        var image = new Image(path) { Width = 90, Height = 90 };
        var stack = new VStack(image);
        var held = new HeldAnswer(path);
        using var app = held.Show(stack);
        app.WaitUntil(() => held.HasCome);
        stack.Remove(image);
        app.Turn();
        held.LetGo();
        app.Turn();
        Assert.IsNull(image.Shown);

        // The one that comes later takes what it has found.
        var next = new Image(path) { Width = 90, Height = 90 };
        stack.Add(next);
        app.WaitUntil(() => next.Shown is not null);
        Assert.IsNull(image.Shown);
        Assert.IsNull(image.Error);

        stack.Add(image);
        app.Turn();
        Assert.AreSame(next.Shown, image.Shown);
    }

    [TestMethod]
    public void ANewPath_WinsOverTheOldOne()
    {
        var (first, second) = (Save("first.png", 1200, 1200), Save("second.png", 10, 20));
        var image = new Image(first);
        using var app = TestApplication.Show(image);
        for (var i = 0; i < 20; i++)
        {
            image.Path = i % 2 == 0 ? second : first;
            app.Turn();
        }

        image.Path = second;
        app.WaitUntil(() => image.Shown is not null);
        Assert.AreEqual(new Size32(10, 20), image.Shown!.Size);
        image.Path = null;
        app.Turn();
        Assert.IsNull(image.Shown);
        Assert.IsFalse(image.IsLoading);
        Assert.AreEqual(default, image.Size);
    }

    [TestMethod]
    public void AFileThatChanges_IsSeenAfterReload_AndWhenItComesAgain()
    {
        var path = Path.Combine(_folder, "late.png");
        var image = new Image(path);
        var stack = new VStack(image);
        using var app = TestApplication.Show(stack);
        app.WaitUntil(() => image.Error is not null);
        Save("late.png", 10, 10);
        image.Reload();
        app.WaitUntil(() => image.Shown is { Size.Width: 10 });
        Save("late.png", 30, 10);
        stack.Remove(image);
        app.Turn();
        stack.Add(image);
        app.WaitUntil(() => image.Shown is { Size.Width: 30 });
        File.Delete(path);
        image.Reload();
        app.WaitUntil(() => image.Error is FileNotFoundException);
        Assert.IsNull(image.Shown);
    }

    [TestMethod]
    public void Reload_SeesAFileWithTheSameLengthAndTime_AndADeletedOneIsForgotten()
    {
        var path = Save("same.png", 10, 10);
        var image = new Image(path);
        var stack = new VStack(image);
        using var app = TestApplication.Show(stack);
        app.WaitUntil(() => image.Shown is not null);
        var time = File.GetLastWriteTimeUtc(path);
        File.WriteAllBytes(path, new byte[new FileInfo(path).Length]);
        File.SetLastWriteTimeUtc(path, time);
        image.Reload();
        app.WaitUntil(() => image.Error is BitmapDecodeException);

        // What cannot be shown any more is not shown for a moment by the next one.
        var next = new Image(path);
        stack.Add(next);
        app.Turn();
        Assert.IsNull(next.Shown);
    }

    [TestMethod]
    public void TheCache_KeepsTheNewestLook_AndForgetsFilesWithoutPixels()
    {
        var cache = new ImageCache();
        var (old, now) = (Create("a", 1), Create("a", 2));
        cache.Add(now, 2, isAgain: false);
        cache.Add(old, 1, isAgain: false);
        Assert.AreSame(now, cache.Find(now.Path));
        cache.Add(old, 3, isAgain: false);
        Assert.AreSame(old, cache.Find(now.Path));
        for (var i = 0; i < 5000; i++)
        {
            cache.Add(Create($"{i}", 1), i, isAgain: false);
        }

        Assert.AreEqual(1024, cache.Count);

        static LoadedImage Create(string name, int length) => new(Path.GetFullPath(name, AppContext.BaseDirectory), (length, default), new Size32(10, 10), new SizeF64(10, 10), 1, null);
    }

    [TestMethod]
    public void TheCache_CanBeEmptied()
    {
        var cache = new ImageCache();
        var image = new LoadedImage(Path.GetFullPath("a", AppContext.BaseDirectory), (1, default), new Size32(10, 10), new SizeF64(10, 10), 1, CreateBitmap(10, 10));
        cache.Add(image, 1, isAgain: false);
        Assert.AreEqual(400, cache.ByteCount);
        cache.Clear();
        Assert.IsNull(cache.Find(image.Path));
        Assert.AreEqual((0, 0L), (cache.Count, cache.ByteCount));
        cache.Add(image, 2, isAgain: false);
        Assert.AreSame(image, cache.Find(image.Path));
        Assert.AreEqual(400, cache.ByteCount);
    }

    [TestMethod]
    public void TheCache_KeepsWhatTheAppHasReadAgain()
    {
        var path = Path.GetFullPath("a", AppContext.BaseDirectory);
        var cache = new ImageCache();
        var (old, now, small) = (Create(1), Create(2), Create(4));
        cache.Add(old, 1, isAgain: false);

        // While the file is read again, others get the old one from the cache.
        cache.Add(old, 3, isAgain: false);
        cache.Add(now, 2, isAgain: true);
        Assert.AreSame(now, cache.Find(path));

        // One that has begun before comes later, with more pixels.
        cache.Add(small, 6, isAgain: true);
        cache.Add(old, 5, isAgain: false);
        Assert.AreSame(small, cache.Find(path));
        cache.Add(now, 7, isAgain: false);
        Assert.AreSame(now, cache.Find(path));

        static LoadedImage Create(int divisor) => new(Path.GetFullPath("a", AppContext.BaseDirectory), (1, default), new Size32(10, 10), new SizeF64(10, 10), divisor, new Bitmap(new Size32(1, 1), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, new byte[4]));
    }

    [TestMethod]
    public void AFileThatHasGone_DoesNotComeBack_WithAnOlderAnswer()
    {
        var path = Save("gone.png", 40, 40);
        var cache = new ImageCache();
        var first = cache.LoadAsync(path, ImageFit.Contain, new SizeF64(40, 40), isAgain: false, CancellationToken.None).Result;
        cache.Remove(path, 7);
        cache.Add(first, 6, isAgain: false);
        Assert.IsNull(cache.Find(path));
        cache.Add(first, 8, isAgain: false);
        Assert.AreSame(first, cache.Find(path));
    }

    [TestMethod]
    public void Reload_IsForThePathOfThisMoment()
    {
        var path = Save("alps.png", 60, 60);
        var written = File.GetLastWriteTimeUtc(path);
        var image = new Image(path) { Width = 60, Height = 60 };
        var other = new Image { Width = 60, Height = 60 };
        using var app = TestApplication.Show(new VStack(image, other));
        app.WaitUntil(() => image.Shown is not null);
        File.WriteAllBytes(path, new byte[new FileInfo(path).Length]);
        File.SetLastWriteTimeUtc(path, written);
        app.Run(() =>
        {
            other.Path = path;
            other.Reload();
        });
        app.WaitUntil(() => other.Error is not null);
        Assert.IsNull(other.Shown);
    }

    [TestMethod]
    public void FewerPixels_KeepTheShape()
    {
        // The 9 rows become 3 of 200 columns, which alone would say that the image is a third higher.
        var image = new Image(Save("line.png", 800, 9)) { Name = "Line", Width = 100, Height = 50 };
        using var app = TestApplication.Show(image);
        app.WaitUntil(() => image.Shown is not null);
        Assert.AreEqual(new Size32(200, 3), image.Shown!.Size);
        app.SetScale(8);
        var picture = app.Find(Role.Image, "Line").Capture();
        var (width, column) = (picture.Size.Width * 4, picture.Size.Width * 2 / 4 * 4);
        var ground = picture.Pixels.Slice(column, 4).ToArray();
        var rows = Enumerable.Range(0, picture.Size.Height).Count(y => !picture.Pixels.Slice((y * width) + column, 4).SequenceEqual(ground));
        Assert.IsTrue(rows is 9 or 10, $"{rows} rows of {picture.Size}");
    }

    [TestMethod]
    public void AnImageThatIsHiddenWhileItLoads_GetsNothing_UntilItIsSeen()
    {
        var path = Save("alps.png", 60, 60);
        var image = new Image(path) { Width = 60, Height = 60 };
        var held = new HeldAnswer(path);
        using var app = held.Show(new ZStack(image));
        app.WaitUntil(() => held.HasCome);
        image.IsVisible = false;
        app.Turn();
        held.LetGo();
        app.Turn();
        Assert.IsNull(image.Shown);
        image.IsVisible = true;
        app.WaitUntil(() => image.Shown is not null);
    }

    /// <summary>The answer is among the work of the application when the image is hidden. Its work is done, so the image keeps it, and loads nothing when it is seen again.</summary>
    [TestMethod]
    public void AnAnswerThatIsThereBeforeTheImageIsHidden_IsKept()
    {
        var path = Save("alps.png", 60, 60);
        var image = new Image(path) { Width = 60, Height = 60 };
        var held = new HeldAnswer(path);
        using var app = held.Show(new ZStack(image));
        app.WaitUntil(() => held.HasCome);
        image.IsVisible = false;
        held.LetGo();
        app.Turn();
        var shown = image.Shown;
        Assert.IsNotNull(shown);
        image.IsVisible = true;
        app.Turn();
        Assert.AreSame(shown, image.Shown);
        Assert.IsFalse(image.IsLoading);
    }

    [TestMethod]
    public void ASizeThatNobodyCanHave_IsRefused_AlsoWithoutARoom()
    {
        var path = Path.Combine(_folder, "larger.png");
        File.WriteAllBytes(path, CreatePng(int.MaxValue, int.MaxValue));
        var image = new Image(path) { Width = 0, Height = 0 };
        using var app = TestApplication.Show(image);
        app.WaitUntil(() => !image.IsLoading || image.NaturalSize != default);
        Assert.IsInstanceOfType<BitmapDecodeException>(image.Error);
        Assert.AreEqual(default, image.NaturalSize);
    }

    [TestMethod]
    public void AHiddenImage_ReadsNothing()
    {
        var image = new Image(s_missing) { IsVisible = false };
        using var app = TestApplication.Show(new VStack(image));
        app.Turn();
        Assert.IsTrue(image.IsLoading);
        image.IsVisible = true;
        app.WaitUntil(() => image.Error is not null);
    }

    /// <summary>Holds the first answer for a file, so that it cannot come before the test wants it. The image needs a size: without one, the first answer has only the size of the file.</summary>
    private sealed class HeldAnswer(string path)
    {
        private readonly TaskCompletionSource _answer = new();

        /// <summary>Gets whether the file was loaded, and its answer waits.</summary>
        public bool HasCome { get; private set; }

        public TestApplication Show(Visual content) => new(() =>
        {
            Application.Current.Images.Answering = Hold;
            return new Window("Test") { Content = content };
        });

        /// <summary>Lets it go. When this returns, it is among the work of the application, and the next turn does it.</summary>
        public void LetGo() => Task.Run(_answer.SetResult).Wait();

        private Task Hold(string loaded)
        {
            if (HasCome || loaded != path)
            {
                return Task.CompletedTask;
            }

            HasCome = true;
            return _answer.Task;
        }
    }

    private static IEnumerable<Image> Images(Visual visual)
    {
        if (visual is Image image)
        {
            yield return image;
        }

        foreach (var child in visual.Children.ToArray())
        {
            foreach (var found in Images(child))
            {
                yield return found;
            }
        }
    }

    private string Save(string name, int width, int height)
    {
        var path = Path.Combine(_folder, name);
        CreateBitmap(width, height).ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque).Save(path);
        return path;
    }

    // Red at the left, green at the right, with a thin diagonal.
    private static Bitmap CreateBitmap(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < width * height; i++)
        {
            var (x, y) = (i % width, i / width);
            var color = width <= 100 && x * height / width == y ? 0xFFFFFFFF : x < width / 2 ? 0xFF2040E0 : 0xFF40C040;
            BinaryPrimitives.WriteUInt32LittleEndian(pixels.AsSpan(i * 4), color);
        }

        return new Bitmap(new Size32(width, height), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, pixels);
    }

    /// <summary>Creates a file that promises an image of a size, and has none.</summary>
    private static byte[] CreatePng(int width, int height)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        (header[8], header[9]) = (8, 6);
        return [0x89, .. "PNG\r\n\x1A\n"u8, .. Chunk("IHDR"u8, header), .. Chunk("IDAT"u8, [0x78, 0x9C, 0x63, 0, 0, 0, 1, 0, 1]), .. Chunk("IEND"u8, [])];

        static byte[] Chunk(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        {
            byte[] chunk = [0, 0, 0, 0, .. type, .. data, 0, 0, 0, 0];
            BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
            var crc = uint.MaxValue;
            foreach (var value in chunk.AsSpan(4, 4 + data.Length))
            {
                crc ^= value;
                for (var bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
                }
            }

            BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(chunk.Length - 4), ~crc);
            return chunk;
        }
    }
}
