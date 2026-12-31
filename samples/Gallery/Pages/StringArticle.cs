// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Gallery.Code;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Pages;

/// <summary>An article to read. All values in it are calculated by the code that it shows.</summary>
internal static class StringArticle
{
    private const int SampleRate = 48_000;
    private const double A2 = 110;

    private const string Code = """
        // One sample of a string that somebody has plucked.
        float Next()
        {
            var next = _place + 1 == _line.Length ? 0 : _place + 1;
            var sample = _line[_place];

            // The mean of two neighbors: high tones lose more with each turn.
            _line[_place] = 0.996f * 0.5f * (sample + _line[next]);
            _place = next;
            return sample;
        }
        """;

    public static DocumentFlow Create() => new()
    {
        Name = "How a string sounds in a computer",
        Parts =
        {
            new TextPart("How a string sounds in a computer") { Kind = TextKind.Headline },
            new TextPart("Take some noise, let it go around in a circle, and make it a little softer each time. This is all that it takes for a sound that people hear as a guitar.") { Color = ThemeColor.InkSoft },
            new VisualPart(static () => new Canvas { Name = "The first five ways in which a string moves", Height = 130, HorizontalAlignment = HorizontalAlignment.Stretch, Ground = DrawString })
            {
                Text = "[The first five ways in which a string moves]",
            },

            new TextPart("What a string does") { Kind = TextKind.Heading },
            new TextPart(
                "A finger pulls the string to the side and lets it go. The bend runs to both ends, comes back upside down, and runs again. How often it does so in a second is the ",
                new ParagraphRun("pitch") { IsStrong = true }, ": ", new ParagraphRun("110 times") { IsStrong = true }, " for the open A string of a guitar."),
            new TextPart("The string moves in many ways at once, and each one has a whole number of arcs:"),
            new TextPart("The whole string goes up and down. This is the tone that we name.") { Marker = "1." },
            new TextPart("Both halves move against each other, twice as fast. This is one octave higher.") { Marker = "2." },
            new TextPart("Thirds, quarters and fifths of the string follow. They give the sound its color, and they fade first.") { Marker = "3." },

            new TextPart("A circle of samples") { Kind = TextKind.Heading },
            new TextPart(
                "In 1983 Kevin Karplus and Alex Strong described ", new ParagraphRun("a way to do this") { Link = new Uri("https://en.wikipedia.org/wiki/Karplus%E2%80%93Strong_string_synthesis") },
                " with almost no work for the processor. The samples stand in a ring that is as long as one wave. For an A at ", new ParagraphRun("48000") { IsCode = true }, " samples in a second these are ",
                new ParagraphRun("436") { IsCode = true }, " places."),
            new CodePart(Code) { Title = "PluckedString.cs", Colorizer = CSharpColorizer.Default },
            new TextPart("The mean of two neighbors is the whole secret. It changes a slow wave very little, and nearly removes a fast one. So the sound begins bright and ends dark, as with a string of steel.") { IsQuote = true },

            new TextPart("How long it sounds") { Kind = TextKind.Heading },
            new TextPart("This is the loudness of the code above, measured every hundredth of a second. The first moment is noise, and it loses its high tones at once. Then the curve bends, because what is left fades slowly."),
            new VisualPart(static () => new LineChart
            {
                Name = "Loudness",
                XAxis = new NumberAxis { Unit = "s" },
                Height = 200,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Series = { new LineSeries("A, 110 Hz", GetLoudness(A2)) { IsFilled = true }, new LineSeries("A, 440 Hz", GetLoudness(4 * A2)) { Color = ThemeColor.Chart2 } },
            })
            {
                Text = "[Loudness of two tones in the first two seconds]",
            },
            new TextPart("The higher tone has a shorter ring, so its samples go around more often in the same time. That is why it is gone first, and a real string does the same."),

            new TextPart("The strings of a guitar") { Kind = TextKind.Heading },
            new TextPart("Each string has its own ring. Its length is a whole number, so high tones are a little wrong. A real instrument needs a filter that corrects the last part of a sample."),
            new VisualPart(CreateTable) { Text = GetTable() },

            new TextPart("What to try") { Kind = TextKind.Heading },
            new TextPart("The number ", new ParagraphRun("0.996") { IsCode = true }, " in the code says how much is left after each turn. With ", new ParagraphRun("0.9") { IsCode = true }, " the tone is as short as one of a string below a hand."),
        },
    };

    private static (string Name, double Tone)[] Strings { get; } = [("E", 82.41), ("A", 110), ("D", 146.83), ("G", 196), ("B", 246.94), ("E", 329.63)];

    private static int GetLength(double tone) => (int)Math.Round(SampleRate / tone);

    private static string GetTable()
        => "String\tTone\tPlaces\n" + string.Join('\n', Strings.Select(static s => string.Create(CultureInfo.CurrentCulture, $"{s.Name}\t{s.Tone:N2} Hz\t{GetLength(s.Tone)}")));

    private static Grid CreateTable()
    {
        var grid = new Grid { ColumnSpacing = 40, RowSpacing = 8 }.Columns(Track.Auto, Track.Auto, Track.Auto);
        foreach (var (column, title) in new[] { "String", "Tone", "Places" }.Index())
        {
            grid.Cell(0, column, new TextBlock(title) { Kind = TextKind.LabelStrong, HorizontalAlignment = column == 0 ? HorizontalAlignment.Start : HorizontalAlignment.End });
        }

        foreach (var (row, (name, tone)) in Strings.Index())
        {
            grid.Cell(row + 1, 0, new TextBlock(name));
            grid.Cell(row + 1, 1, new TextBlock(string.Create(CultureInfo.CurrentCulture, $"{tone:N2} Hz")) { Kind = TextKind.Numeric, HorizontalAlignment = HorizontalAlignment.End });
            grid.Cell(row + 1, 2, new TextBlock(GetLength(tone).ToString(CultureInfo.CurrentCulture)) { Kind = TextKind.Numeric, HorizontalAlignment = HorizontalAlignment.End });
        }

        return grid;
    }

    /// <summary>Plucks a string, and measures how loud each hundredth of a second is, compared with the first one.</summary>
    private static ChartData GetLoudness(double tone)
    {
        const int Part = SampleRate / 100;
        var random = new Random(3);
        var line = new float[GetLength(tone)];
        foreach (ref var sample in line.AsSpan())
        {
            sample = (random.NextSingle() * 2) - 1;
        }

        var data = new ChartData();
        var (place, first) = (0, 0d);
        for (var part = 0; part < 200; part++)
        {
            var sum = 0d;
            for (var i = 0; i < Part; i++)
            {
                var next = place + 1 == line.Length ? 0 : place + 1;
                var sample = line[place];
                line[place] = 0.996f * 0.5f * (sample + line[next]);
                place = next;
                sum += sample * sample;
            }

            first = part == 0 ? sum : first;
            data.Add(part / 100d, Math.Sqrt(sum / first));
        }

        return data;
    }

    private static void DrawString(CanvasContext context)
    {
        ReadOnlySpan<ThemeColor> colors = [ThemeColor.Chart1, ThemeColor.Chart2, ThemeColor.Chart5, ThemeColor.Chart6, ThemeColor.Chart3];
        var all = context.Bounds.Deflate(new InsetsF64(12, 8));

        // The string goes to the other side, and back.
        for (var way = colors.Length; way > 0; way--)
        {
            context.Line(GetWay(all, way, -1), 1, ThemeColor.LineStrong);
        }

        for (var way = colors.Length; way > 0; way--)
        {
            context.Line(GetWay(all, way, 1), way == 1 ? 3 : 2, colors[way - 1]);
        }

        context.Fill(RectF64.FromSize(all.Left - 4, all.Center.Y - 4, 8, 8), 4, ThemeColor.InkFaint);
        context.Fill(RectF64.FromSize(all.Right - 4, all.Center.Y - 4, 8, 8), 4, ThemeColor.InkFaint);
    }

    private static GeometryPath GetWay(RectF64 all, int waves, int side)
    {
        var path = new PathBuilder();
        for (var i = 0; i <= 160; i++)
        {
            var place = new PointF64(all.Left + (all.Width * i / 160), all.Center.Y - (side * all.Height / 2 / waves * Math.Sin(waves * Math.PI * i / 160)));
            _ = i == 0 ? path.MoveTo(place) : path.LineTo(place);
        }

        return path.Build();
    }
}
