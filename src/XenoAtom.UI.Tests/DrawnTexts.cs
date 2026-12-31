// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>A text that a window shows, or one line of it.</summary>
/// <param name="Text">Its characters. One that is in no usual text is <c>?</c>.</param>
/// <param name="Ink">Where its glyphs are in the window, without what is cut off around them.</param>
/// <param name="Baseline">Where the glyphs stand.</param>
/// <param name="Order">What is drawn later has a larger number.</param>
/// <param name="IsClipped">Whether a part of its glyphs is cut off at the left or at the right.</param>
/// <param name="IsAtEdge">Whether a part of its glyphs is cut off above or below, as in the last row of a list.</param>
internal sealed record DrawnText(string Text, RectF64 Ink, double Baseline, int Order, bool IsClipped, bool IsAtEdge)
{
    /// <summary>Gets whether an ellipsis stands for a part of the text.</summary>
    public bool IsCut => Text.Contains('\u2026', StringComparison.Ordinal);

    /// <summary>Gets whether another text that is cut can be the same one with more or less room.</summary>
    public bool IsSameCutText(DrawnText other)
    {
        var (own, others) = (Text[..Text.IndexOf('\u2026')], other.IsCut ? other.Text[..other.Text.IndexOf('\u2026')] : "");
        return other.IsCut && (own.Length == 0 == (others.Length == 0)) && (own.StartsWith(others, StringComparison.Ordinal) || others.StartsWith(own, StringComparison.Ordinal));
    }
}

/// <summary>Reads the texts of a window out of its picture. So it finds each one, whoever has drawn it.</summary>
internal sealed class DrawnTexts
{
    private readonly Dictionary<uint, char> _characters;
    private readonly List<DrawnText> _texts = [];
    private readonly List<(RectF64 Place, int Order)> _grounds = [];
    private readonly double _pixel;
    private int _order;

    private DrawnTexts(Dictionary<uint, char> characters, double pixel) => (_characters, _pixel) = (characters, pixel);

    /// <summary>Gets the texts of the only window and of its popups. What moves is where it goes to.</summary>
    public static List<DrawnText> Read(TestApplication app) => Look(app)._texts;

    /// <summary>Gets the texts, and the pairs of them that lie on each other.</summary>
    public static (List<DrawnText> Texts, List<(DrawnText First, DrawnText Second)> Over) ReadWithOver(TestApplication app)
    {
        var drawn = Look(app);
        return (drawn._texts, drawn.FindOver(drawn._pixel));
    }

    private static DrawnTexts Look(TestApplication app)
    {
        var (window, recorder) = (app.Window, new PictureRecorder());
        app.Run(() =>
        {
            var scene = new Scene();
            scene.Reset(default, window.View!.Metrics, window.View.MetricsVersion, window.SceneNumber);
            window.AddTo(scene);
            window.AddPopupsTo(scene);
            scene.Resolve(window.Motions.LookAtAll());
            scene.DrawTo(recorder);
        });
        var drawn = new DrawnTexts(GetCharacters(app.Application.Texts, window.Scope!.Sizes.GetText(TextKind.Body)), 1 / window.Scale);
        drawn.Read(recorder.Finish(), Matrix3x2F64.Identity, window.Bounds);
        return drawn;
    }

    private void Read(Picture picture, Matrix3x2F64 transform, RectF64 clip)
    {
        var clips = new Stack<RectF64>();
        var reader = picture.Read();
        while (reader.MoveNext())
        {
            switch (reader.Kind)
            {
                case PictureItemKind.ClipRect:
                    clips.Push(clip);
                    clip = RectF64.Intersect(clip, (reader.Transform * transform).TransformBounds(reader.Rect));
                    break;
                case PictureItemKind.ClipRoundedRect:
                    clips.Push(clip);
                    clip = RectF64.Intersect(clip, (reader.Transform * transform).TransformBounds(reader.RoundedRect.Rect));
                    break;
                case PictureItemKind.ClipPath or PictureItemKind.ClipUnion:
                    clips.Push(clip);
                    break;
                case PictureItemKind.EndClip:
                    clip = clips.Pop();
                    break;
                case PictureItemKind.Picture:
                    Read(reader.Picture, reader.Transform * transform, clip);
                    break;
                case PictureItemKind.FillRect:
                    _grounds.Add((RectF64.Intersect(clip, (reader.Transform * transform).TransformBounds(reader.Rect)), _order++));
                    break;
                case PictureItemKind.FillRoundedRect:
                    _grounds.Add((RectF64.Intersect(clip, (reader.Transform * transform).TransformBounds(reader.RoundedRect.Rect)), _order++));
                    break;
                case PictureItemKind.Glyphs when reader.Glyphs is { Count: > 0 } run:
                    Add(run, reader.Transform * transform, clip);
                    break;
            }
        }
    }

    private void Add(GlyphRun run, in Matrix3x2F64 place, RectF64 clip)
    {
        var whole = place.TransformBounds(run.Bounds);
        var ink = RectF64.Intersect(clip, whole);
        if (!(ink.Width > 0 && ink.Height > 0))
        {
            return;
        }

        var text = string.Concat(run.Glyphs.ToArray().Select(glyph => _characters.GetValueOrDefault(glyph, '?')));
        var isClipped = ink.Left - whole.Left > _pixel || whole.Right - ink.Right > _pixel;
        var isAtEdge = ink.Top - whole.Top > _pixel || whole.Bottom - ink.Bottom > _pixel;
        var baseline = place.Transform(run.Positions[0]).Y;
        if (_texts is [.., var last] && Math.Abs(last.Baseline - baseline) < .01 && ink.Left - last.Ink.Right is var space && (text[0] == '\u2026' ? space is > -2 and < 6 : space > -_pixel && space < 3))
        {
            // An ellipsis and a word in another weight are runs of their own.
            _texts[^1] = new DrawnText(last.Text + text, RectF64.Union(last.Ink, ink), baseline, _order++, last.IsClipped || isClipped, last.IsAtEdge || isAtEdge);
        }
        else
        {
            _texts.Add(new DrawnText(text, ink, baseline, _order++, isClipped, isAtEdge));
        }
    }

    /// <summary>Finds the texts that share more than a pixel, and nothing between them covers the lower one.</summary>
    private List<(DrawnText First, DrawnText Second)> FindOver(double pixel)
    {
        var over = new List<(DrawnText First, DrawnText Second)>();
        for (var i = 1; i < _texts.Count; i++)
        {
            for (var j = 0; j < i; j++)
            {
                var (first, second) = (_texts[j], _texts[i]);
                var both = RectF64.Intersect(first.Ink, second.Ink);

                // A bar draws its number twice, in the color for each of its halves.
                var isSame = first.Text == second.Text && Math.Abs(first.Ink.Left - second.Ink.Left) < pixel && Math.Abs(first.Baseline - second.Baseline) < pixel;
                if (both.Width > pixel && both.Height > pixel && !isSame && !_grounds.Exists(ground => ground.Order > first.Order && ground.Order < second.Order && ground.Place.Contains(both)))
                {
                    over.Add((first, second));
                }
            }
        }

        return over;
    }

    /// <summary>A picture has glyphs and not characters. All weights of the font have the same ones.</summary>
    private static Dictionary<uint, char> GetCharacters(TextService texts, in ThemeText style)
    {
        // What the font lacks comes from one of the system, where the same number is another glyph.
        var font = texts.Create("a", style).Runs[0].Glyphs!.Source;
        var characters = new Dictionary<uint, char>();
        foreach (var character in Enumerable.Range(' ', 0x250 - ' ').Select(static code => (char)code).Append('\u2026').Append('\u2212'))
        {
            foreach (var run in texts.Create([character], style).Runs)
            {
                if (run.Glyphs is { Count: 1 } glyphs && ReferenceEquals(glyphs.Source, font))
                {
                    // The font has the same empty glyph for a space and for a hyphen that nobody sees.
                    characters.TryAdd(glyphs.Glyphs[0], character is '\u00A0' or '\u00AD' ? ' ' : character);
                }
            }
        }

        return characters;
    }
}
