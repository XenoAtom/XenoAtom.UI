// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers.Binary;
using Gallery.Looks;

namespace Shots;

/// <summary>The icons of the samples: a white sign on a tile with a color of its own. The gallery has the logo.</summary>
/// <remarks>Each sample gets <c>icon.ico</c> for Windows and <c>icon.png</c> for its windows and its package, and the website a smaller one.</remarks>
internal static class SampleIcons
{
    // The side of the square in which the signs are drawn
    private const double Side = 256;
    private const int PngSize = 256;
    private const int WebSize = 128;

    private static readonly int[] s_sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];

    private static readonly Color s_signal = Color.FromOklch(.82, .16, 72);

    /// <summary>Gets what writes a file of an icon, by its path below the root of the repository.</summary>
    public static IEnumerable<(string Path, Func<byte[]> Create)> GetFiles()
        => SampleList.All.SelectMany(static sample => new (string, Func<byte[]>)[]
        {
            (Path.Join(sample.Folder, "icon.png"), () => Encode(Draw(sample, PngSize))),
            (Path.Join(sample.Folder, "icon.ico"), () => CreateIco(sample)),
            (Path.Join("site", "img", "samples", $"{sample.Slug}.png"), () => Encode(Draw(sample, WebSize))),
        });

    /// <summary>Writes all files.</summary>
    public static void Write(string site)
    {
        foreach (var (path, create) in GetFiles())
        {
            var file = Path.Join(site, "..", path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, create());
        }
    }

    /// <summary>Draws an icon.</summary>
    public static Bitmap Draw(SampleEntry sample, int size)
    {
        var (frame, scale) = (new PictureRecorder(), Matrix3x2F64.CreateScale(size / Side, size / Side));
        if (sample.Sign is not { } sign)
        {
            Logo.Draw(frame, new PointF64(size * .03, size * .03), size * .94, Matrix3x2F64.Identity);
            return frame.ToBitmap(new Size32(size, size), new RenderOptions());
        }

        // A small one has no room beside it
        var edge = size <= 32 ? 4 : 14;
        var tile = new RoundedRectF64(RectF64.FromSize(edge, edge, Side - (2 * edge), Side - (2 * edge)), 54);
        frame.FillRoundedRect(tile, new LinearGradient(new PointF64(70, 0), new PointF64(186, Side), [new(0, Shade(.74, .15)), new(.5, Shade(.60, .19)), new(1, Shade(.43, .17))]), scale);
        frame.StrokeRoundedRect(new RoundedRectF64(RectF64.FromSize(edge + 2, edge + 2, Side - (2 * edge) - 4, Side - (2 * edge) - 4), 52), new Stroke(4), new LinearGradient(new PointF64(0, edge), new PointF64(0, 130), Color.FromSrgb(255, 255, 255, 110), Color.FromSrgb(255, 255, 255, 0)), scale);
        if (size > 32)
        {
            using (frame.Layer(new LayerOptions { Blur = 9 * size / Side, Opacity = .32 }))
            {
                sign(new Pen(frame, Matrix3x2F64.CreateTranslation(0, 7) * scale, isShadow: true));
            }
        }

        sign(new Pen(frame, scale, isShadow: false));
        return frame.ToBitmap(new Size32(size, size), new RenderOptions());

        Color Shade(double lightness, double chroma) => Color.FromOklch(lightness, chroma, sample.Hue);
    }

    public static void DrawFiles(Pen pen)
    {
        pen.Fill("M54 78a14 14 0 0 1 14-14h38a14 14 0 0 1 10 4l14 15h58a14 14 0 0 1 14 14v22H54z", .62);
        pen.Fill("M54 108h148a12 12 0 0 1 12 14l-9 58a14 14 0 0 1-14 12H65a14 14 0 0 1-14-12l-9-58a12 12 0 0 1 12-14z");
    }

    public static void DrawEditor(Pen pen)
    {
        pen.Line("M96 82L50 128l46 46M160 82l46 46-46 46", 22);
        pen.Line("M142 64L114 192", 20, isSignal: true);
    }

    public static void DrawSheets(Pen pen)
    {
        pen.Fill("M50 72a16 16 0 0 1 16-16h124a16 16 0 0 1 16 16v22H50z");
        pen.Fill("M50 104h44v38H50zM104 104h46v38h-46zM160 104h46v38h-46zM50 152h44v48H66a16 16 0 0 1-16-16z", .78);
        pen.Fill("M104 152h46v48h-46z", 1, isSignal: true);
        pen.Fill("M160 152h46v32a16 16 0 0 1-16 16h-30z", .78);
    }

    public static void DrawSystem(Pen pen)
    {
        pen.Line("M42 138h34l22-62 34 112 26-76 14 26h42", 20);
        pen.Dot(214, 138, 15, isSignal: true);
    }

    public static void DrawSettings(Pen pen)
    {
        pen.Line("M52 82h152M52 128h152M52 174h152", 16, .62);
        pen.Dot(160, 82, 22);
        pen.Dot(92, 128, 22, isSignal: true);
        pen.Dot(146, 174, 22);
    }

    public static void DrawLooks(Pen pen)
    {
        pen.Fill("M128 50a78 78 0 0 0 0 156z");
        pen.Fill("M128 50a78 78 0 0 1 0 156z", .42);
        pen.Fill("M128 88a40 40 0 0 1 0 80z");
        pen.Fill("M128 88a40 40 0 0 0 0 80z", 1, isSignal: true);
    }

    public static void DrawMotion(Pen pen)
    {
        pen.Dot(66, 172, 16, .34);
        pen.Dot(98, 128, 21, .56);
        pen.Dot(160, 100, 42);
        pen.Line("M60 206h136", 14, .62);
    }

    public static void DrawWindows(Pen pen)
    {
        pen.Fill("M48 74a16 16 0 0 1 16-16h92a16 16 0 0 1 16 16v20H110a24 24 0 0 0-24 24v44H64a16 16 0 0 1-16-16z", .6);
        pen.Fill("M98 122a16 16 0 0 1 16-16h80a16 16 0 0 1 16 16v10H98zM98 142h112v42a16 16 0 0 1-16 16h-80a16 16 0 0 1-16-16z");
    }

    public static void DrawPacking(Pen pen)
    {
        pen.Line("M52 82l16 16 28-32", 18);
        pen.Line("M52 142l16 16 28-32", 18, isSignal: true);
        pen.Line("M124 84h78M124 144h78M124 196h48", 18, .72);
        pen.Dot(70, 196, 12, .72);
    }

    public static void DrawCounter(Pen pen)
    {
        pen.Line("M104 74v108M50 128h108", 26);
        pen.Line("M178 98l22-16v92", 20, isSignal: true);
    }

    public static void DrawFaults(Pen pen)
    {
        pen.Line("M62 104l30 16M58 148h32M66 194l28-20M194 104l-30 16M198 148h-32M190 194l-28-20M104 66l12 18M152 66l-12 18", 14, .8);
        pen.Fill("M128 76c22 0 36 12 38 30H90c2-18 16-30 38-30z", 1, isSignal: true);
        pen.Fill("M86 116h36v88c-24-3-38-24-38-52 0-14 0-26 2-36zM134 116h36c2 10 2 22 2 36 0 28-14 49-38 52z");
    }

    private static byte[] Encode(Bitmap icon) => icon.Encode(PngEncodeOptions.Default);

    /// <summary>Puts the sizes into one file. Each is a PNG, which Windows reads since Vista.</summary>
    private static byte[] CreateIco(SampleEntry sample)
    {
        const int HeadSize = 6;
        const int EntrySize = 16;
        var pictures = s_sizes.Select(size => Encode(Draw(sample, size))).ToArray();
        var offset = HeadSize + (EntrySize * pictures.Length);
        var file = new byte[offset + pictures.Sum(static picture => picture.Length)];
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(4), (ushort)pictures.Length);
        foreach (var (i, picture) in pictures.Index())
        {
            var entry = file.AsSpan(HeadSize + (EntrySize * i), EntrySize);
            entry[0] = entry[1] = (byte)s_sizes[i]; // 0 stands for 256
            BinaryPrimitives.WriteUInt16LittleEndian(entry[4..], 1);
            BinaryPrimitives.WriteUInt16LittleEndian(entry[6..], 32);
            BinaryPrimitives.WriteInt32LittleEndian(entry[8..], picture.Length);
            BinaryPrimitives.WriteInt32LittleEndian(entry[12..], offset);
            picture.CopyTo(file, offset);
            offset += picture.Length;
        }

        return file;
    }

    /// <summary>Draws the parts of a sign, or their shadow.</summary>
    internal sealed class Pen(PictureRecorder frame, Matrix3x2F64 transform, bool isShadow)
    {
        public void Fill(string path, double opacity = 1, bool isSignal = false) => frame.Fill(GeometryPath.Parse(path), GetColor(opacity, isSignal), transform);

        public void Line(string path, double width, double opacity = 1, bool isSignal = false)
            => frame.Stroke(GeometryPath.Parse(path), new Stroke(width) { Cap = LineCap.Round, Join = LineJoin.Round }, GetColor(opacity, isSignal), transform);

        public void Dot(double x, double y, double radius, double opacity = 1, bool isSignal = false)
            => frame.FillEllipse(RectF64.FromSize(x - radius, y - radius, 2 * radius, 2 * radius), GetColor(opacity, isSignal), transform);

        private Color GetColor(double opacity, bool isSignal) => isShadow ? Color.FromSrgb(0, 0, 0) : isSignal ? s_signal : Color.FromSrgb(255, 255, 255, (byte)Math.Round(opacity * 255));
    }
}
