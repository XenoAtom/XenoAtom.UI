// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Gallery.Looks;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>Long pages to read.</summary>
internal static class FlowPages
{
    private const string Answer = "The place of the hand decides how many high tones there are. Near the bridge a string gets all of them, and the sound is thin and bright. "
        + "In the middle it gets no tone that would have to stand still there: these are the second, the fourth and all other even ones. What is left sounds round and a little hollow. "
        + "So a player changes the color with the place, and the loudness with the strength.";

    public static GalleryPage[] All { get; } =
    [
        new("Document flow", "Show", Icons.File, "A long page of text, code, pictures and controls. Only the visible part has visuals, and people can select across all of it.")
        {
            Stage = static () =>
            {
                var article = StringArticle.Create();
                article.Height = 560;
                article.HorizontalAlignment = HorizontalAlignment.Stretch;
                return new Stage(
                    article,
                    Knob.Number("ContentWidth", article.Bind.ContentWidth, 240, 900),
                    Knob.Switch("FollowsEnd", article.Bind.FollowsEnd),
                    Knob.Switch("IsEnabled", article.Bind.IsEnabled),
                    Knob.Value("TopPart", () => article.TopPart is { } top ? top.GetType().Name : Knob.NotSet)) { FillsWidth = true };
            },
            Examples =
            [
                new("An answer that is being written", "The page stays at its end while the text grows. Scroll away, and it rests until you are at the end again.", CreateAnswer),
                new("Ten thousand parts", "It opens as fast as a short one. The scroll bar gets more exact while somebody reads.", CreateNumbers),
            ],
            Sample = ("DocumentFlowSample.cs", DocumentFlowSample.Create),
            Keys =
            [
                ("Arrows, Page up, Page down", "Scrolls"),
                ("Home, End", "Goes to the start, to the end"),
                ("Shift+arrows", "Selects, from part to part"),
                ("Ctrl+A, Ctrl+C", "Selects and copies all of it"),
                ("Tab", "Goes to the links and controls near the view"),
                ("Esc", "Selects nothing"),
            ],
            Doc = "site/docs/documents.md",
        },
    ];

    private static Visual CreateAnswer()
    {
        var (words, count) = (Answer.Split(' '), 24);
        var text = new TextPart();
        var flow = new DocumentFlow
        {
            Name = "Answer",
            Height = 170,
            FollowsEnd = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Parts = { new TextPart("Why does a guitar sound different near the bridge?") { Kind = TextKind.Subheading }, text },
        };
        Write();
        return new Measuring(TimeSpan.FromMilliseconds(80), Write, flow);

        void Write()
        {
            // It waits for some seconds at the end, and then begins again.
            count = (count + 1) % (words.Length + 60);
            text.Runs = [string.Join(' ', words, 0, Math.Min(count, words.Length))];
        }
    }

    private static Visual CreateNumbers()
    {
        var parts = new BindableList<FlowPart>();
        for (var number = 2; parts.Count < 10_000; number++)
        {
            var factors = GetFactors(number);
            var name = number.ToString("N0", CultureInfo.CurrentCulture);
            if (number % 100 == 0)
            {
                parts.Add(new TextPart($"From {name} on") { Kind = TextKind.Heading });
            }

            parts.Add(factors.Count == 1
                ? new TextPart(new ParagraphRun(name) { IsStrong = true, Color = ThemeColor.AccentInk }, " is a prime number.") { Marker = "•" }
                : new TextPart(new ParagraphRun(name) { IsStrong = true }, " is ", new ParagraphRun(string.Join(" × ", factors)) { IsCode = true }, ".") { Marker = "•" });
        }

        return new DocumentFlow(parts) { Name = "Numbers", Height = 220, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static List<int> GetFactors(int number)
    {
        var factors = new List<int>();
        for (var factor = 2; factor * factor <= number; factor++)
        {
            for (; number % factor == 0; number /= factor)
            {
                factors.Add(factor);
            }
        }

        if (number > 1)
        {
            factors.Add(number);
        }

        return factors;
    }
}
