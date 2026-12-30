// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace Files.Sources;

/// <summary>The pictures of the played disk. All of them are drawn here, so none comes from somewhere else, and they are the same on each computer.</summary>
internal static class SamplePictures
{
    private static readonly Scene[] s_scenes =
    [
        new("First light", 1500, 1000, static s => Mountains(s, 0x2B3A67, 0xE8788A, 0xFFD6A5, 0x6B4C7A, 0x1E1B3A, sun: .62, 11)),
        new("Lake in the morning", 1500, 1000, static s => Lake(s, 0x7FB7E6, 0xFDE8D0, 0x4F7C9E, 0x17324A, 21)),
        new("Red dunes", 1600, 1000, static s => Dunes(s, 0xF7B267, 0xF4845F, 0xC8553D, 0x6E2A22, 31)),
        new("City at ten", 1500, 1000, static s => City(s, 0x0B1033, 0x4B2A6B, 0xE86A92, 41)),
        new("Fog in the forest", 1000, 1400, static s => Forest(s, 0xDCE9E4, 0x9BBFB4, 0x123A33, 51)),
        new("Northern light", 1600, 1000, static s => Aurora(s, 0x06102A, 0x2BE3A0, 0x8A5CF6, 61)),
        new("Balloons", 1500, 1000, static s => Balloons(s, 0x4AA8E0, 0xFCE6C4, 71)),
        new("Poppy", 1200, 1200, static s => Flower(s, 0x1E5B45, 0x0D2F26, 0xFF5A4E, 0xB3172E, 0x2A1020, 81)),
        new("Sails at noon", 1500, 1000, static s => Sea(s, 0x3FA7E8, 0xD9F2FF, 0x0F78B8, 0x064A7A, 0xFFFFFF, 91)),
        new("Night over the hut", 1400, 1000, static s => Hut(s, 0x0A1238, 0x36508F, 0x0A0F24, 101)),
        new("Rain on the window", 1400, 1000, static s => Lights(s, 0x101A33, 111, 0xFF9F43, 0xFF5E7E, 0x4CC9F0, 0xFFD166)),
        new("Oranges", 1200, 1200, static s => Fruit(s, 0x127475, 0xFF9F1C, 0xFFD08A, 121)),
        new("Winter pass", 1500, 1000, static s => Mountains(s, 0x5B8FC7, 0xBFD9EE, 0xF6FBFF, 0x9DB8D3, 0x2C4A6B, sun: .25, 131)),
        new("Tulips", 1500, 1000, static s => Field(s, 0x79C7F2, 0xFFF1D0, 141)),
        new("Evening swim", 1500, 1000, static s => Sea(s, 0xF25F5C, 0xFFE066, 0x9A3B6A, 0x2A1A4A, 0xFFD9A0, 151)),
        new("Green valley", 1600, 1000, static s => Mountains(s, 0x68B5E8, 0xDDF3F5, 0xFFF7D6, 0x6FAF72, 0x1F5B3E, sun: .8, 161)),
        new("Blue hour", 1500, 1000, static s => City(s, 0x13274F, 0x3D6FB0, 0xF7C59F, 171)),
        new("Sand and wind", 1000, 1400, static s => Dunes(s, 0x9AD1D4, 0xF3D9A4, 0xD99A5B, 0x7A4A2A, 181)),
        new("Lemons", 1200, 1200, static s => Fruit(s, 0x3D348B, 0xF7D002, 0xFFF3A0, 191)),
        new("Pines", 1500, 1000, static s => Forest(s, 0xF9D7B0, 0xD98E73, 0x33203A, 201)),
        new("Daisy", 1200, 1200, static s => Flower(s, 0x2E6F95, 0x133B52, 0xFFFFFF, 0xC9D8E8, 0xF6B01E, 211)),
        new("Quiet bay", 1500, 1000, static s => Lake(s, 0xF6A6B2, 0xFFE9D6, 0x7A6C9D, 0x2C2A4A, 221)),
        new("Violet sky", 1600, 1000, static s => Aurora(s, 0x120A2E, 0xE056FD, 0x4CC9F0, 231)),
        new("Festival", 1400, 1000, static s => Lights(s, 0x24102F, 241, 0xF72585, 0x7209B7, 0xFFB703, 0x3A86FF)),
        new("Over the hills", 1500, 1000, static s => Balloons(s, 0xF08A8E, 0xFFE7C2, 251)),
        new("Cabin", 1400, 1000, static s => Hut(s, 0x3B1E54, 0xD7788A, 0x160B22, 261)),
    ];

    /// <summary>Gets how many pictures there are.</summary>
    public static int Count => s_scenes.Length;

    /// <summary>Gets the name of a picture, without an ending.</summary>
    public static string GetName(int index) => s_scenes[index].Name;

    /// <summary>Gets the size of a picture in pixels.</summary>
    public static Size32 GetSize(int index) => new(s_scenes[index].Width, s_scenes[index].Height);

    /// <summary>Draws a picture.</summary>
    public static Picture Draw(int index)
    {
        var scene = s_scenes[index];
        var sketch = new Sketch(new PictureRecorder(), scene.Width, scene.Height);
        scene.Draw(sketch);
        return sketch.Recorder.Finish();
    }

    /// <summary>Gets the number of bytes of the file with a picture. It is a little more than what each encoder needs, so nobody has to draw it to know it.</summary>
    public static long GetFileSize(int index) => (long)(s_scenes[index].Width * s_scenes[index].Height * (1.6 + (index * 7 % 9 * .11)));

    /// <summary>Gets what makes the file with a picture. It is drawn when somebody reads the file for the first time, and what is behind the end of the PNG in it is empty.</summary>
    public static SampleContent CreateFile(int index)
    {
        var file = new Lazy<byte[]>(() => Draw(index).ToBitmap(GetSize(index)).Encode(new PngEncodeOptions()));
        return (position, part) =>
        {
            if (position < file.Value.Length)
            {
                file.Value.AsSpan((int)position, (int)Math.Min(part.Length, file.Value.Length - position)).CopyTo(part);
            }
        };
    }

    private static void Mountains(Sketch s, int top, int middle, int low, int far, int near, double sun, int seed)
    {
        s.Sky(top, middle, low, .72);
        s.Sun(sun, .47, .055, 0xFFF4DC);
        for (var i = 0; i < 6; i++)
        {
            var depth = i / 5.0;
            var color = Mix(far, near, depth);
            s.Ridge(.44 + (depth * .42), .2 - (depth * .07), color, Mix(color, low, .34 * (1 - depth)), seed + i, rough: .58);
            if (i < 4)
            {
                s.Mist(.6 + (depth * .3), .13, Get(low), .34 * (1 - (depth * .5)));
            }
        }
    }

    private static void Lake(Sketch s, int top, int low, int far, int near, int seed)
    {
        s.Sky(top, Blend(top, low, .6), low, .56);
        s.Sun(.7, .34, .045, 0xFFFDF0);
        s.Ridge(.44, .2, Get(far), Mix(far, low, .4), seed, .6);
        s.Ridge(.52, .1, Mix(far, near, .55), Mix(far, near, .3), seed + 1, .55);

        // The water is the sky once more, turned over and darker, with lines of light on it.
        var line = s.Height * .58;
        s.Recorder.FillRect(new RectF64(0, line, s.Width, s.Height), new LinearGradient(new PointF64(0, line), new PointF64(0, s.Height), Mix(low, far, .35), Mix(top, near, .78)));
        s.Mirror(line, .17, Mix(far, near, .35).WithAlpha(.6), seed);
        s.Glints(line, .7, Get(low), seed + 2, 90);
        s.Ridge(.95, .1, Get(near), Get(near), seed + 3, .5);
        s.Reeds(.97, 46, .2, Mix(near, 0, .4), seed + 4);
    }

    private static void Dunes(Sketch s, int sky, int light, int middle, int dark, int seed)
    {
        s.Sky(sky, Blend(sky, 0xFFFFFF, .35), Blend(light, 0xFFFFFF, .5), .5);
        s.Sun(.24, .2, .05, 0xFFF8E7);
        for (var i = 0; i < 5; i++)
        {
            var depth = i / 4.0;
            s.Dune(.36 + (depth * .42), .2, Mix(Blend(light, 0xFFFFFF, .25), middle, depth), Mix(Blend(middle, sky, .4), dark, depth), seed + i);
        }
    }

    private static void City(Sketch s, int top, int middle, int low, int seed)
    {
        s.Sky(top, middle, low, .82);
        s.Stars(60, .4, seed);
        s.Sun(.78, .2, .038, 0xFFF3D6);
        for (var i = 0; i < 3; i++)
        {
            var depth = i / 2.0;
            s.Houses(.5 + (depth * .1), .34 + (depth * .02), Mix(Blend(middle, low, .3), Blend(top, 0, .45), .35 + (depth * .65)), 26 - (i * 7), i > 0, seed + i);
        }
    }

    private static void Forest(Sketch s, int top, int low, int near, int seed)
    {
        s.Sky(top, Blend(top, low, .4), low, 1);
        s.Sun(.66, .24, .06, Blend(top, 0xFFFFFF, .7));
        for (var i = 0; i < 5; i++)
        {
            var depth = i / 4.0;
            s.Trees(.52 + (depth * .5), 30 - (i * 4), .2 + (depth * .32), Mix(low, near, .14 + (depth * .86)), seed + i);
            if (i < 4)
            {
                s.Mist(.56 + (depth * .42), .17, Get(top), .55);
            }
        }
    }

    private static void Aurora(Sketch s, int night, int first, int second, int seed)
    {
        s.Sky(night, Blend(night, first, .12), Blend(night, second, .3), .85);
        s.Stars(170, .75, seed);
        s.Curtain(.5, .46, Get(first), Get(second), seed + 1);
        s.Curtain(.38, .34, Get(second), Get(first), seed + 2);
        s.Ridge(.8, .16, Mix(night, second, .1), Mix(night, first, .2), seed + 3, .6);
        s.Trees(1.02, 26, .24, Mix(night, 0, .5), seed + 4);
    }

    private static void Balloons(Sketch s, int top, int low, int seed)
    {
        s.Sky(top, Blend(top, low, .55), low, .8);
        s.Clouds(7, seed);
        s.Ridge(.78, .12, Mix(0x7A8F6A, low, .35), Mix(low, 0x7A8F6A, .3), seed, .55);
        s.Ridge(.9, .12, Get(0x3F6A57), Get(0x5B8A6A), seed + 1, .5);
        (double X, double Y, double Size, int A, int B)[] balloons = [(.3, .34, .15, 0xE63946, 0xFFF1D6), (.63, .24, .1, 0xF4A261, 0x2A6F97), (.82, .47, .075, 0x7B2CBF, 0xFFC857), (.5, .56, .055, 0x2A9D8F, 0xF1FAEE), (.13, .56, .05, 0x3A86FF, 0xFFBE0B)];
        foreach (var (x, y, size, a, b) in balloons)
        {
            s.Balloon(x, y, size, Get(a), Get(b));
        }
    }

    private static void Flower(Sketch s, int light, int dark, int petal, int shade, int heart, int seed)
    {
        s.Recorder.FillRect(s.Bounds, new RadialGradient(new PointF64(s.Width * .35, s.Height * .3), s.Width * .95, Get(light), Get(dark)));
        s.Bokeh(16, .1, [Blend(light, 0xFFFFFF, .35), light], .2, seed);
        s.Petals(.52, .5, .43, petal == 0xFFFFFF ? 17 : 6, petal == 0xFFFFFF ? .17 : .62, Get(petal), Get(shade), seed);
        s.Heart(.52, .5, petal == 0xFFFFFF ? .125 : .1, Get(heart), seed);
    }

    private static void Sea(Sketch s, int top, int low, int light, int deep, int sun, int seed)
    {
        s.Sky(top, Blend(top, low, .5), low, .52);
        s.Clouds(5, seed);
        s.Sun(.3, .4, .05, sun);
        var line = s.Height * .52;
        s.Recorder.FillRect(new RectF64(0, line, s.Width, s.Height), new LinearGradient(new PointF64(0, line), new PointF64(0, s.Height), Mix(light, low, .25), Get(deep)));
        s.Glints(line, .3, Get(sun), seed, 130);
        s.Boat(.68, .56, .2, Get(0xFFFFFF), Get(0xF25F5C), Mix(deep, 0, .3));
        s.Boat(.46, .53, .075, Get(0xFFFFFF), Get(0xFFFFFF), Mix(deep, 0, .3));
        for (var i = 0; i < 3; i++)
        {
            s.Dune(.8 + (i * .09), .05, Mix(light, deep, .4 + (i * .2)), Mix(light, deep, .6 + (i * .2)), seed + i);
        }
    }

    private static void Hut(Sketch s, int top, int low, int near, int seed)
    {
        s.Sky(top, Blend(top, low, .5), low, .8);
        s.Stars(190, .7, seed);
        s.Sun(.22, .2, .035, 0xF8F4E3);
        s.Ridge(.62, .26, Mix(top, low, .45), Mix(top, low, .7), seed, .62);
        s.Ridge(.82, .1, Mix(near, low, .16), Mix(near, low, .24), seed + 1, .5);
        s.Trees(.9, 24, .22, Mix(near, low, .07), seed + 2);
        s.House(.6, .87, .17, Get(near), Get(0xFFC46B));
        s.Ridge(.97, .07, Get(near), Get(near), seed + 3, .45);
    }

    private static void Lights(Sketch s, int dark, int seed, params ReadOnlySpan<int> colors)
    {
        s.Recorder.FillRect(s.Bounds, new LinearGradient(new PointF64(0, 0), new PointF64(s.Width, s.Height), Get(dark), Mix(dark, colors[0], .22)));
        s.Bokeh(54, .085, colors, .5, seed);
        s.Bokeh(26, .035, colors, .8, seed + 1);
        s.Drops(130, seed + 2);
    }

    private static void Fruit(Sketch s, int table, int skin, int flesh, int seed)
    {
        s.Recorder.FillRect(s.Bounds, new RadialGradient(new PointF64(s.Width * .3, s.Height * .2), s.Width * 1.2, Blend2(table, .16), Mix(table, 0, .25)));
        (double X, double Y, double R, bool IsCut)[] places = [(.33, .34, .23, true), (.76, .3, .17, false), (.68, .72, .25, true), (.2, .8, .16, false), (.98, .62, .14, true), (.02, .1, .15, true), (.45, 1.02, .15, false)];
        foreach (var (x, y, r, isCut) in places)
        {
            s.Slice(x, y, r, Get(skin), Get(flesh), isCut, seed++);
        }
    }

    private static void Field(Sketch s, int top, int low, int seed)
    {
        s.Sky(top, Blend(top, low, .6), low, .42);
        s.Clouds(6, seed);
        s.Ridge(.4, .05, Get(0x6D9F71), Get(0x8DBF8B), seed, .5);
        s.Rows(.42, [0xE63946, 0xFFB703, 0xF72585, 0xFFF3E0, 0x9D4EDD, 0xFB5607], seed);
    }

    private static Color Get(int rgb) => Color.FromSrgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static Color Mix(int from, int to, double amount) => Color.Lerp(Get(from), Get(to), Math.Clamp(amount, 0, 1), ColorSpace.Oklab);

    private static Color Mix(Color from, int to, double amount) => Color.Lerp(from, Get(to), Math.Clamp(amount, 0, 1), ColorSpace.Oklab);

    private static Color Blend2(int color, double white) => Mix(color, 0xFFFFFF, white);

    private static int Blend(int from, int to, double amount)
    {
        int Channel(int shift) => (int)Math.Round(((from >> shift) & 255) + ((((to >> shift) & 255) - ((from >> shift) & 255)) * amount));
        return (Channel(16) << 16) | (Channel(8) << 8) | Channel(0);
    }

    private sealed record Scene(string Name, int Width, int Height, Action<Sketch> Draw);

    /// <summary>Draws the parts of a picture. All places and sizes are parts of its width or height.</summary>
    private sealed class Sketch(PictureRecorder recorder, double width, double height)
    {
        public PictureRecorder Recorder => recorder;

        public double Width => width;

        public double Height => height;

        public RectF64 Bounds => new(0, 0, width, height);

        public void Sky(int top, int middle, int low, double end)
            => recorder.FillRect(Bounds, new LinearGradient(default, new PointF64(0, height * end), [new GradientStop(0, Get(top)), new GradientStop(.55, Get(middle)), new GradientStop(1, Get(low))]) { Interpolation = ColorSpace.Oklab });

        public void Sun(double x, double y, double radius, int color)
        {
            var (center, r, light) = (new PointF64(x * width, y * height), radius * width, Get(color));
            Circle(center, r * 7, new RadialGradient(center, r * 7, [new GradientStop(0, light.WithAlpha(.55)), new GradientStop(.35, light.WithAlpha(.16)), new GradientStop(1, light.WithAlpha(0))]));
            Circle(center, r, light);
        }

        /// <summary>Draws hills, one after the other halved with a smaller step.</summary>
        public void Ridge(double y, double rise, Color low, Color top, int seed, double rough)
        {
            const int Count = 256;
            var random = new Random(seed);
            var tops = new double[Count + 1];
            (tops[0], tops[Count]) = (random.NextDouble() - .5, random.NextDouble() - .5);
            var size = 1.0;
            for (var step = Count; step > 1; step /= 2, size *= rough)
            {
                for (var i = step / 2; i < Count; i += step)
                {
                    tops[i] = ((tops[i - (step / 2)] + tops[i + (step / 2)]) / 2) + ((random.NextDouble() - .5) * size);
                }
            }

            var path = new PathBuilder().MoveTo(new PointF64(0, height));
            for (var i = 0; i <= Count; i++)
            {
                path.LineTo(new PointF64(width * i / Count, height * (y - (tops[i] * rise))));
            }

            path.LineTo(new PointF64(width, height)).Close();
            recorder.Fill(path.Build(), new LinearGradient(new PointF64(0, height * (y - (rise * .7))), new PointF64(0, height * (y + (rise * .9))), top, low));
        }

        public void Mist(double y, double size, Color color, double strength)
            => recorder.FillRect(new RectF64(0, height * (y - size), width, height * (y + size)),
                new LinearGradient(new PointF64(0, height * (y - size)), new PointF64(0, height * (y + size)), [new GradientStop(0, color.WithAlpha(0)), new GradientStop(.55, color.WithAlpha(strength)), new GradientStop(1, color.WithAlpha(0))]));

        /// <summary>Draws a wave of sand: the side to the sun is light, and the other one is in the shade.</summary>
        public void Dune(double y, double rise, Color light, Color dark, int seed)
        {
            var random = new Random(seed);
            var (a, b, c) = (y + ((random.NextDouble() - .5) * rise), y + ((random.NextDouble() - .2) * rise), y + ((random.NextDouble() - .5) * rise));
            var peak = .3 + (random.NextDouble() * .4);
            var top = new PointF64(width * peak, height * (y - (rise * .8)));
            var side = new PathBuilder().MoveTo(new PointF64(0, height)).LineTo(new PointF64(0, height * a))
                .CubicTo(new PointF64(width * peak * .5, height * a), new PointF64(width * peak * .75, top.Y), top)
                .CubicTo(new PointF64(width * (peak + .16), top.Y), new PointF64(width * (peak + .3), height * c), new PointF64(width, height * c))
                .LineTo(new PointF64(width, height)).Close().Build();
            recorder.Fill(side, new LinearGradient(new PointF64(0, top.Y), new PointF64(width * .6, height), light, Color.Lerp(light, dark, .45)));
            var shade = new PathBuilder().MoveTo(top)
                .CubicTo(new PointF64(width * (peak + .16), top.Y), new PointF64(width * (peak + .3), height * c), new PointF64(width, height * c))
                .LineTo(new PointF64(width, height)).LineTo(new PointF64(width * (peak - .12), height))
                .CubicTo(new PointF64(width * (peak + .16), height * b), new PointF64(width * (peak - .08), height * (y + (rise * .2))), top).Close().Build();
            recorder.Fill(shade, new LinearGradient(top, new PointF64(width, height), dark, Color.Lerp(dark, light, .3)));
        }

        public void Stars(int count, double end, int seed)
        {
            var random = new Random(seed);
            for (var i = 0; i < count; i++)
            {
                Circle(new PointF64(random.NextDouble() * width, random.NextDouble() * height * end), .6 + (Math.Pow(random.NextDouble(), 4) * 2.6), Colors.White.WithAlpha(.3 + (random.NextDouble() * .7)));
            }
        }

        public void Houses(double y, double rise, Color color, int count, bool hasLights, int seed)
        {
            var random = new Random(seed);
            var x = -.02;
            while (x < 1)
            {
                var w = (.6 + (random.NextDouble() * .8)) / count;
                var top = y - ((random.NextDouble() - .35) * rise * .8);
                var house = new RectF64(x * width, top * height, (x + w) * width, height);
                recorder.FillRect(house, new LinearGradient(house.TopLeft, new PointF64(house.Left, house.Bottom), color, Color.Lerp(color, Colors.Black, .35)));
                if (random.Next(4) == 0)
                {
                    recorder.FillRect(new RectF64(house.Left + (house.Width * .46), house.Top - (rise * height * .16), house.Left + (house.Width * .54), house.Top), color);
                }

                if (hasLights)
                {
                    const double Step = 17;
                    for (var wy = house.Top + 14; wy < height - 10; wy += Step * 1.4)
                    {
                        for (var wx = house.Left + 9; wx < house.Right - 12; wx += Step)
                        {
                            if (random.NextDouble() < .36)
                            {
                                recorder.FillRect(RectF64.FromSize(wx, wy, 7, 10), Get(random.Next(5) == 0 ? 0x9BE7FF : 0xFFD27D).WithAlpha(.45 + (random.NextDouble() * .55)));
                            }
                        }
                    }
                }

                x += w + (random.NextDouble() * .004);
            }
        }

        public void Trees(double y, int count, double size, Color color, int seed)
        {
            var random = new Random(seed);
            var path = new PathBuilder();
            for (var i = 0; i < count; i++)
            {
                var x = (i + random.NextDouble()) / count * width;
                var h = size * height * (.55 + (random.NextDouble() * .6));
                var foot = height * (y + (random.NextDouble() * .02));
                var w = h * .23;
                path.AddPolygon(new PointF64(x - (w * .07), foot + height), new PointF64(x - (w * .07), foot - (h * .5)), new PointF64(x + (w * .07), foot - (h * .5)), new PointF64(x + (w * .07), foot + height));
                const int Layers = 7;
                for (var k = 0; k < Layers; k++)
                {
                    var from = foot - h + (h * .82 * k / Layers);
                    var reach = w * (.22 + (.78 * (k + 1) / Layers));
                    path.AddPolygon(new PointF64(x, from), new PointF64(x + reach, from + (h * .26)), new PointF64(x + (reach * .3), from + (h * .22)), new PointF64(x - (reach * .3), from + (h * .22)), new PointF64(x - reach, from + (h * .26)));
                }
            }

            recorder.Fill(path.Build(), color);
            recorder.FillRect(new RectF64(0, height * (y + .01), width, height), color);
        }

        public void Curtain(double y, double size, Color low, Color top, int seed)
        {
            var random = new Random(seed);
            var (a, b, c) = (random.NextDouble() * 6, random.NextDouble() * 6, .08 + (random.NextDouble() * .05));
            const int Count = 150;
            for (var i = 0; i < Count; i++)
            {
                var t = i / (double)Count;
                var foot = y + (Math.Sin((t * 7) + a) * c) + (Math.Sin((t * 17) + b) * c * .3);
                var strength = .16 + (.3 * Math.Pow(Math.Abs(Math.Sin((t * 11) + b)), 2));
                var rise = size * (.6 + (.4 * Math.Sin((t * 5) + a)));
                var rect = new RectF64(width * t, height * (foot - rise), width * (t + (2.2 / Count)), height * (foot + .04));
                recorder.FillRect(rect, new LinearGradient(rect.TopLeft, new PointF64(rect.Left, rect.Bottom), [new GradientStop(0, top.WithAlpha(0)), new GradientStop(.55, top.WithAlpha(strength * .6)), new GradientStop(.88, low.WithAlpha(strength)), new GradientStop(1, low.WithAlpha(0))]));
            }
        }

        public void Clouds(int count, int seed)
        {
            var random = new Random(seed);
            for (var i = 0; i < count; i++)
            {
                var (x, y, w) = (random.NextDouble() * width, height * (.07 + (random.NextDouble() * .27)), width * (.07 + (random.NextDouble() * .1)));
                for (var k = 0; k < 9; k++)
                {
                    var r = w * (.12 + (random.NextDouble() * .16));
                    var center = new PointF64(x + ((random.NextDouble() - .5) * w * 1.7), y - (r * .4));
                    Circle(center, r, new RadialGradient(center, r, [new GradientStop(0, Colors.White.WithAlpha(.42)), new GradientStop(.6, Colors.White.WithAlpha(.26)), new GradientStop(1, Colors.White.WithAlpha(0))]));
                }
            }
        }

        public void Balloon(double x, double y, double size, Color a, Color b)
        {
            var (cx, cy, r) = (x * width, y * height, size * width * .72);
            var path = new PathBuilder().MoveTo(new PointF64(cx, cy - r))
                .CubicTo(new PointF64(cx + (r * 1.15), cy - r), new PointF64(cx + (r * 1.1), cy + (r * .35)), new PointF64(cx + (r * .22), cy + (r * 1.2)))
                .LineTo(new PointF64(cx - (r * .22), cy + (r * 1.2)))
                .CubicTo(new PointF64(cx - (r * 1.1), cy + (r * .35)), new PointF64(cx - (r * 1.15), cy - r), new PointF64(cx, cy - r)).Close().Build();
            using (recorder.Clip(path))
            {
                recorder.FillRect(path.Bounds, a);
                for (var i = -2; i <= 2; i += 2)
                {
                    var reach = r * (i == 0 ? .2 : .32);
                    var middle = cx + (i * r * .36);
                    recorder.Fill(new PathBuilder().MoveTo(new PointF64(cx, cy - r)).QuadraticTo(new PointF64(middle + (reach * 1.5), cy), new PointF64(cx + ((middle - cx) * .3) + (r * .05), cy + (r * 1.2)))
                        .LineTo(new PointF64(cx + ((middle - cx) * .3) - (r * .05), cy + (r * 1.2))).QuadraticTo(new PointF64(middle - (reach * 1.5), cy), new PointF64(cx, cy - r)).Close().Build(), b);
                }

                recorder.FillRect(path.Bounds, new LinearGradient(new PointF64(cx - r, cy), new PointF64(cx + r, cy), [new GradientStop(0, Colors.White.WithAlpha(.22)), new GradientStop(.4, Colors.White.WithAlpha(0)), new GradientStop(1, Colors.Black.WithAlpha(.34))]));
            }

            var line = new Stroke(Math.Max(1, r * .018));
            recorder.StrokeLine(new PointF64(cx - (r * .2), cy + (r * 1.2)), new PointF64(cx - (r * .13), cy + (r * 1.5)), line, Get(0x4A3728));
            recorder.StrokeLine(new PointF64(cx + (r * .2), cy + (r * 1.2)), new PointF64(cx + (r * .13), cy + (r * 1.5)), line, Get(0x4A3728));
            recorder.FillRoundedRect(new RoundedRectF64(new RectF64(cx - (r * .15), cy + (r * 1.5), cx + (r * .15), cy + (r * 1.72)), r * .04), Get(0x7A5230));
        }

        public void Petals(double x, double y, double size, int count, double wide, Color light, Color shade, int seed)
        {
            var random = new Random(seed);
            var (center, r) = (new PointF64(x * width, y * height), size * width);
            for (var ring = 0; ring < 2; ring++)
            {
                for (var i = 0; i < count; i++)
                {
                    var angle = ((i + (ring * .5)) * 2 * Math.PI / count) + ((random.NextDouble() - .5) * .12);
                    var length = r * (ring == 0 ? 1 : .84) * (.93 + (random.NextDouble() * .1));
                    var half = length * wide * .62;
                    var petal = new PathBuilder().MoveTo(default).CubicTo(new PointF64(length * .35, -half), new PointF64(length * .95, -half), new PointF64(length, 0)).CubicTo(new PointF64(length * .95, half), new PointF64(length * .35, half), default).Close().Build();
                    var turn = Matrix3x2F64.CreateRotation(angle) * Matrix3x2F64.CreateTranslation(center.X, center.Y);
                    recorder.Fill(petal, new LinearGradient(default, new PointF64(length, half * .5), [new GradientStop(0, shade), new GradientStop(.5, light), new GradientStop(1, Color.Lerp(light, shade, ring == 0 ? .45 : .2))]), turn);
                    recorder.Stroke(petal, new Stroke(1.5), shade.WithAlpha(.35), turn);
                }
            }
        }

        public void Heart(double x, double y, double size, Color color, int seed)
        {
            var random = new Random(seed);
            var (center, r) = (new PointF64(x * width, y * height), size * width);
            Circle(center, r * 1.35, new RadialGradient(center, r * 1.35, Colors.Black.WithAlpha(.35), Colors.Black.WithAlpha(0)));
            Circle(center, r, new RadialGradient(new PointF64(center.X - (r * .3), center.Y - (r * .3)), r * 1.4, Color.Lerp(color, Colors.White, .2), Color.Lerp(color, Colors.Black, .35)));
            for (var i = 0; i < 260; i++)
            {
                // The seeds of a sunflower: each one a golden angle further.
                var (angle, far) = (i * 2.39996, r * Math.Sqrt(i / 260.0));
                Circle(new PointF64(center.X + (Math.Cos(angle) * far), center.Y + (Math.Sin(angle) * far)), r * .035, Color.Lerp(color, random.Next(2) == 0 ? Colors.White : Colors.Black, .28));
            }
        }

        public void Glints(double top, double x, Color color, int seed, int count)
        {
            var random = new Random(seed);
            for (var i = 0; i < count; i++)
            {
                var depth = Math.Pow(random.NextDouble(), 1.6);
                var y = top + ((height - top) * depth);
                var w = width * (.01 + (depth * .09)) * (.4 + random.NextDouble());
                var middle = (x * width) + ((random.NextDouble() - .5) * width * (.05 + (depth * .5)));
                recorder.FillRoundedRect(new RoundedRectF64(new RectF64(middle - (w / 2), y, middle + (w / 2), y + 1.5 + (depth * 4)), 2), color.WithAlpha(.12 + (random.NextDouble() * .5)));
            }
        }

        public void Mirror(double line, double size, Color color, int seed)
            => recorder.FillRect(new RectF64(0, line, width, line + (size * height)), new LinearGradient(new PointF64(0, line), new PointF64(0, line + (size * height * (1 + ((seed % 3) * .1)))), color, color.WithAlpha(0)));

        public void Reeds(double y, int count, double size, Color color, int seed)
        {
            var random = new Random(seed);
            for (var i = 0; i < count; i++)
            {
                var x = Math.Pow(random.NextDouble(), 1.7) * width * .42;
                var (h, lean) = (height * size * (.5 + (random.NextDouble() * .7)), (random.NextDouble() - .4) * width * .04);
                var reed = new PathBuilder().MoveTo(new PointF64(x, y * height)).QuadraticTo(new PointF64(x, (y * height) - (h * .6)), new PointF64(x + lean, (y * height) - h)).Build();
                recorder.Stroke(reed, new Stroke(3), color);
            }
        }

        public void Boat(double x, double y, double size, Color sail, Color second, Color hull)
        {
            var (cx, foot, h) = (x * width, y * height, size * height * 1.5);
            recorder.Fill(new PathBuilder().AddPolygon(new PointF64(cx - (h * .02), foot - h), new PointF64(cx - (h * .02), foot - (h * .06)), new PointF64(cx - (h * .4), foot - (h * .06))).Build(), new LinearGradient(new PointF64(cx - (h * .4), 0), new PointF64(cx, 0), Color.Lerp(sail, hull, .25), sail));
            recorder.Fill(new PathBuilder().AddPolygon(new PointF64(cx + (h * .02), foot - (h * .92)), new PointF64(cx + (h * .02), foot - (h * .06)), new PointF64(cx + (h * .3), foot - (h * .06))).Build(), second);
            recorder.Fill(new PathBuilder().MoveTo(new PointF64(cx - (h * .42), foot - (h * .02))).LineTo(new PointF64(cx + (h * .4), foot - (h * .02))).QuadraticTo(new PointF64(cx + (h * .3), foot + (h * .1)), new PointF64(cx + (h * .16), foot + (h * .1))).LineTo(new PointF64(cx - (h * .26), foot + (h * .1))).Close().Build(), hull);
            recorder.FillRect(new RectF64(cx - (h * .4), foot + (h * .11), cx + (h * .36), foot + (h * .5)), new LinearGradient(new PointF64(0, foot + (h * .11)), new PointF64(0, foot + (h * .5)), sail.WithAlpha(.28), sail.WithAlpha(0)));
        }

        public void House(double x, double y, double size, Color wall, Color light)
        {
            var (cx, foot, w) = (x * width, y * height, size * width);
            var glow = new PointF64(cx, foot - (w * .2));
            Circle(glow, w * 1.3, new RadialGradient(glow, w * 1.3, light.WithAlpha(.38), light.WithAlpha(0)));
            recorder.FillRect(new RectF64(cx - (w * .4), foot - (w * .38), cx + (w * .4), foot + (w * .1)), wall);
            recorder.Fill(new PathBuilder().AddPolygon(new PointF64(cx - (w * .52), foot - (w * .34)), new PointF64(cx, foot - (w * .72)), new PointF64(cx + (w * .52), foot - (w * .34))).Build(), Color.Lerp(wall, Colors.White, .06));
            foreach (var place in (double[])[-.26, .1])
            {
                recorder.FillRect(new RectF64(cx + (w * place), foot - (w * .27), cx + (w * (place + .16)), foot - (w * .1)), light);
            }
        }

        public void Bokeh(int count, double size, ReadOnlySpan<int> colors, double strength, int seed)
        {
            var random = new Random(seed);
            for (var i = 0; i < count; i++)
            {
                var (center, r, color) = (new PointF64(random.NextDouble() * width, random.NextDouble() * height), width * size * (.35 + (random.NextDouble() * .75)), Get(colors[random.Next(colors.Length)]));
                Circle(center, r, new RadialGradient(center, r, [new GradientStop(0, color.WithAlpha(strength * .5)), new GradientStop(.86, color.WithAlpha(strength * .75)), new GradientStop(.93, color.WithAlpha(strength)), new GradientStop(1, color.WithAlpha(0))]));
            }
        }

        public void Drops(int count, int seed)
        {
            var random = new Random(seed);
            for (var i = 0; i < count; i++)
            {
                var (x, y, r) = (random.NextDouble() * width, random.NextDouble() * height, 2 + (Math.Pow(random.NextDouble(), 3) * 13));
                recorder.FillEllipse(new RectF64(x - r, y - (r * 1.15), x + r, y + (r * 1.15)), new LinearGradient(new PointF64(x, y - r), new PointF64(x, y + r), Colors.Black.WithAlpha(.28), Colors.White.WithAlpha(.42)));
                Circle(new PointF64(x - (r * .3), y - (r * .4)), r * .2, Colors.White.WithAlpha(.75));
            }
        }

        public void Slice(double x, double y, double size, Color skin, Color flesh, bool isCut, int seed)
        {
            var (center, r) = (new PointF64(x * width, y * height), size * width);
            var under = new PointF64(center.X + (r * .12), center.Y + (r * .18));
            Circle(under, r * 1.16, new RadialGradient(under, r * 1.16, [new GradientStop(0, Colors.Black.WithAlpha(.5)), new GradientStop(.8, Colors.Black.WithAlpha(.3)), new GradientStop(1, Colors.Black.WithAlpha(0))]));
            if (!isCut)
            {
                Circle(center, r, new RadialGradient(new PointF64(center.X - (r * .35), center.Y - (r * .4)), r * 1.6, Color.Lerp(skin, Colors.White, .4), Color.Lerp(skin, Colors.Black, .28)));
                return;
            }

            Circle(center, r, skin);
            Circle(center, r * .93, Color.Lerp(flesh, Colors.White, .72));
            const int Count = 10;
            var turn = seed * .37;
            for (var i = 0; i < Count; i++)
            {
                var piece = new PathBuilder().MoveTo(new PointF64(r * .08, 0)).LineTo(new PointF64(r * .8, -r * .2)).QuadraticTo(new PointF64(r * .92, 0), new PointF64(r * .8, r * .2)).Close().Build();
                recorder.Fill(piece, new LinearGradient(default, new PointF64(r * .85, 0), Color.Lerp(flesh, skin, .25), Color.Lerp(flesh, skin, .75)), Matrix3x2F64.CreateRotation(turn + (i * 2 * Math.PI / Count)) * Matrix3x2F64.CreateTranslation(center.X, center.Y));
            }
        }

        public void Rows(double top, ReadOnlySpan<int> colors, int seed)
        {
            var random = new Random(seed);
            var (line, vanish) = (top * height, new PointF64(width * .56, height * (top - .05)));
            recorder.FillRect(new RectF64(0, line, width, height), new LinearGradient(new PointF64(0, line), new PointF64(0, height), Get(0x7DB46C), Get(0x2F6B3A)));
            const int Count = 18;
            for (var i = 0; i < Count; i++)
            {
                var from = ((i - (Count / 2.0)) * width * .2) + vanish.X;
                var color = Get(colors[i % colors.Length]);
                for (var k = 0; k < 90; k++)
                {
                    var near = Math.Pow(k / 90.0, 2.1);
                    var y = line + ((height * 1.04 - line) * near);
                    var x = vanish.X + ((from - vanish.X) * (.12 + (near * .95))) + ((random.NextDouble() - .5) * near * width * .06);
                    var r = 1.6 + (near * width * .019);
                    recorder.FillRect(new RectF64(x - (r * .1), y, x + (r * .1), y + (r * 2.4)), Get(0x2C6E3F));
                    recorder.FillEllipse(new RectF64(x - r, y - (r * 1.25), x + r, y + r), new LinearGradient(new PointF64(0, y - r), new PointF64(0, y + r), Color.Lerp(color, Colors.White, .22), Color.Lerp(color, Colors.Black, .16)));
                }
            }
        }

        private void Circle(PointF64 center, double radius, Paint paint) => recorder.FillEllipse(new RectF64(center.X - radius, center.Y - radius, center.X + radius, center.Y + radius), paint);
    }
}
