// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using XenoAtom.Drawing;
using XenoAtom.UI.Mcp.Server;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>Pictures that follow each other are one file, which is read here as a browser reads it.</summary>
[TestClass]
public sealed class AnimatedPngTests
{
    private static readonly Size32 s_size = new(40, 30);

    [TestMethod]
    public void EachPictureIsAsItWas()
    {
        Bitmap[] pictures = [Create(0, 0), Create(3, 5), Create(39, 29), Create(12, 0)];
        var animation = new AnimatedPng(s_size);
        foreach (var picture in pictures)
        {
            animation.Add(picture, TimeSpan.FromMilliseconds(40));
        }

        var file = Write(animation);
        var read = Read(file);
        Assert.HasCount(4, read);
        for (var i = 0; i < pictures.Length; i++)
        {
            CollectionAssert.AreEqual(GetPixels(pictures[i]), read[i].Pixels, $"Picture {i}");
            Assert.AreEqual(40, read[i].Milliseconds);
        }

        // A program that knows no such files shows the first picture.
        CollectionAssert.AreEqual(GetPixels(pictures[0]), GetPixels(Bitmap.Decode(file)));
    }

    [TestMethod]
    public void WhatStaysTheSameOnlyTakesTime()
    {
        var animation = new AnimatedPng(s_size);
        for (var i = 0; i < 10; i++)
        {
            animation.Add(Create(2, 2), TimeSpan.FromMilliseconds(100));
        }

        Assert.AreEqual(1, animation.Count);
        Assert.AreEqual(TimeSpan.FromSeconds(1), animation.Duration);
        Assert.AreEqual(1000, Read(Write(animation)).Single().Milliseconds);
    }

    [TestMethod]
    public void AnotherSizeIsCutOrFilled()
    {
        var animation = new AnimatedPng(s_size);
        animation.Add(Create(1, 1), TimeSpan.FromMilliseconds(40));
        animation.Add(Fill(new Size32(80, 10)), TimeSpan.FromMilliseconds(40));
        var last = Read(Write(animation))[^1].Pixels;
        Assert.AreEqual(200, last[0]);
        Assert.AreEqual(200, last[((9 * s_size.Width) + 39) * 3]);
        Assert.AreEqual(0, last[10 * s_size.Width * 3]);
    }

    [TestMethod]
    public void TheFileIsNeverLongerThanItMayBe()
    {
        var animation = new AnimatedPng(s_size);
        animation.Add(Create(0, 0), TimeSpan.FromMilliseconds(40));
        Assert.HasCount((int)animation.Length, Write(animation));
        animation.Add(Create(3, 5), TimeSpan.FromMilliseconds(40));
        Assert.HasCount((int)animation.Length, Write(animation));

        // One byte less, and the second picture has no room.
        var small = new AnimatedPng(s_size, animation.Length - 1);
        Assert.IsTrue(small.Add(Create(0, 0), TimeSpan.FromMilliseconds(40)));
        Assert.IsFalse(small.Add(Create(3, 5), TimeSpan.FromMilliseconds(40)));
        Assert.AreEqual(1, small.Count);
        Assert.AreEqual(TimeSpan.FromMilliseconds(40), small.Duration);
        Assert.HasCount((int)small.Length, Write(small));
    }

    [TestMethod]
    public void WithoutAPictureThereIsNoFile() => Assert.ThrowsExactly<InvalidOperationException>(() => Write(new AnimatedPng(s_size)));

    /// <summary>A gray picture with one other pixel.</summary>
    private static Bitmap Create(int x, int y)
    {
        var pixels = Enumerable.Repeat((byte)90, s_size.Width * s_size.Height * 4).ToArray();
        for (var i = 3; i < pixels.Length; i += 4)
        {
            pixels[i] = 255;
        }

        pixels[((y * s_size.Width) + x) * 4] = 250;
        return new Bitmap(s_size, BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, pixels);
    }

    private static Bitmap Fill(Size32 size) => new(size, BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, Enumerable.Range(0, size.Width * size.Height * 4).Select(static i => i % 4 == 3 ? (byte)255 : (byte)200).ToArray());

    private static byte[] GetPixels(Bitmap bitmap)
    {
        var source = bitmap.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque);
        return [.. Enumerable.Range(0, source.Height).SelectMany(y => source.GetRow(y).ToArray().Chunk(4).SelectMany(static pixel => pixel[..3]))];
    }

    private static byte[] Write(AnimatedPng animation)
    {
        using var stream = new MemoryStream();
        animation.Write(stream);
        return stream.ToArray();
    }

    private static List<(byte[] Pixels, int Milliseconds)> Read(byte[] file)
    {
        var pictures = new List<(byte[] Pixels, int Milliseconds)>();
        var canvas = new byte[s_size.Width * s_size.Height * 3];
        var (left, top, width, height, time, number) = (0, 0, 0, 0, 0, 0);
        for (var at = 8; at < file.Length;)
        {
            var length = ReadNumber(file, at);
            var name = Encoding.ASCII.GetString(file, at + 4, 4);
            var data = file[(at + 8)..(at + 8 + length)];
            Assert.AreEqual(Check(file.AsSpan(at + 4, length + 4)), (uint)ReadNumber(file, at + 8 + length), name);
            at += length + 12;
            switch (name)
            {
                case "fcTL":
                    Assert.AreEqual(number++, ReadNumber(data, 0));
                    (width, height, left, top) = (ReadNumber(data, 4), ReadNumber(data, 8), ReadNumber(data, 12), ReadNumber(data, 16));
                    time = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(20)) * 1000 / BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(22));
                    break;
                case "fdAT":
                    Assert.AreEqual(number++, ReadNumber(data, 0));
                    Draw(data[4..]);
                    break;
                case "IDAT":
                    Draw(data);
                    break;
            }
        }

        return pictures;

        void Draw(byte[] packed)
        {
            using var zip = new ZLibStream(new MemoryStream(packed), CompressionMode.Decompress);
            var above = new byte[width * 3];
            for (var y = 0; y < height; y++)
            {
                Assert.AreEqual(2, zip.ReadByte());
                var row = new byte[width * 3];
                zip.ReadExactly(row);
                for (var x = 0; x < row.Length; x++)
                {
                    row[x] += above[x];
                }

                row.CopyTo(canvas, (((top + y) * s_size.Width) + left) * 3);
                above = row;
            }

            Assert.AreEqual(-1, zip.ReadByte());
            pictures.Add(([.. canvas], time));
        }

        static uint Check(ReadOnlySpan<byte> bytes)
        {
            var check = uint.MaxValue;
            foreach (var value in bytes)
            {
                check ^= value;
                for (var bit = 0; bit < 8; bit++)
                {
                    check = (check & 1) != 0 ? 0xEDB88320 ^ (check >> 1) : check >> 1;
                }
            }

            return ~check;
        }

        static int ReadNumber(byte[] bytes, int start) => BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(start));
    }
}
