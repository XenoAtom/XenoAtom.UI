// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// All controls on displays with 125, 150 and 175 %, which is the usual case on laptops with Windows. A size has no whole number of pixels there, and one that is rounded in one place
/// and not in another cuts a text off, or puts it into a line for which nobody has made room.
/// </summary>
/// <remarks>
/// The same window at 100 and at 200 % says what is right. A text can also fit there by less than a pixel: then the page has too little room for it, and a person with 125 % sees it cut.
/// </remarks>
[TestClass]
public sealed partial class ScaledTextTests
{
    private const double Height = 4000;

    private static readonly double[] s_scales = [1, 2, 1.25, 1.5, 1.75];

    // Whole pixels at each scale, so that the window has the same size.
    private static readonly double[] s_widths = [420, 560, 644, 900, 1188];

    public static IEnumerable<object[]> Pages => GalleryTests.Pages.SelectMany(static page => new[] { 1, 1.5 }.Select(textScale => new[] { page[0], textScale }));

    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void Texts_AreAsWholeAsAt100Percent(string name, double textScale)
    {
        var (faults, right) = (new List<string>(), new Dictionary<double, List<Look>>());
        foreach (var scale in s_scales)
        {
            using var app = Show(name, scale, textScale);
            foreach (var width in s_widths)
            {
                app.Resize(new SizeF64(width, Height));
                app.FinishMotion();
                Verify(app, scale, width, GetLooks(right, width), faults);
            }
        }

        Assert.IsEmpty(faults, string.Join("\n", faults));
    }

    /// <summary>What opens above a page: menus, lists, calendars and other popups.</summary>
    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void TextsInPopups_AreAsWholeAsAt100Percent(string name, double textScale)
    {
        var (faults, right) = (new List<string>(), new Dictionary<double, List<Look>>());
        foreach (var scale in s_scales)
        {
            using var app = Show(name, scale, textScale);
            app.Resize(new SizeF64(900, Height));
            app.FinishMotion();
            var count = FindOpeners(app).Count;
            for (var i = 0; i < count; i++)
            {
                if (FindOpeners(app) is var openers && i >= openers.Count)
                {
                    break;
                }

                openers[i].Expand();
                app.FinishMotion();
                Verify(app, scale, i, GetLooks(right, i), faults);
                app.PressKey(Input.Key.Escape);
                app.FinishMotion();
            }
        }

        Assert.IsEmpty(faults, string.Join("\n", faults));

        static List<TestNode> FindOpeners(TestApplication app)
            => [.. new[] { Role.Button, Role.ComboBox }.SelectMany(role => app.FindAll(role, static node => (node.Actions & SemanticActions.Expand) != 0 && (node.States & SemanticStates.Disabled) == 0))];
    }

    /// <summary>The fonts of a system have other glyphs with the number of the ellipsis. Then a text that is cut would look like a whole one.</summary>
    [TestMethod]
    public void ATextThatIsCut_IsReadAsOne()
    {
        using var app = TestApplication.Show(new TextBlock("A text without enough room") { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End, Width = 80 });
        Assert.IsTrue(DrawnTexts.Read(app).Exists(static text => text.IsCut));
    }

    private static List<Look> GetLooks(Dictionary<double, List<Look>> right, double key)
    {
        if (!right.TryGetValue(key, out var looks))
        {
            right.Add(key, looks = []);
        }

        return looks;
    }

    private static TestApplication Show(string name, double scale, double textScale)
    {
        var page = PageList.Find(name)!;
        return new TestApplication(
            () =>
            {
                var window = new Window("Page") { Width = 900, Height = Height };
                var shelf = new Shelf(PageList.All, new GalleryLook(Application.Current, window, new GalleryOptions()), static _ => { });
                window.Content = new ScrollViewer(GalleryTests.CreateContent(page, shelf)).Use(Theme.Nocturne with { TextScale = textScale });
                return window;
            },
            scale);
    }

    /// <summary>Compares a window with the ones that are right, or adds it to them.</summary>
    private static void Verify(TestApplication app, double scale, double state, List<Look> right, List<string> faults)
    {
        var (texts, over) = DrawnTexts.ReadWithOver(app);
        foreach (var (first, second) in over)
        {
            Add($"'{first.Text}' at {first.Ink} lies on '{second.Text}' at {second.Ink}.");
        }

        var look = new Look(texts, [], [], []);
        Visit(app.Window, look);
        if (scale is 1 or 2)
        {
            right.Add(look);
            return;
        }

        foreach (var text in texts.Where(text => text.IsCut && right.TrueForAll(look => look.Texts.Count(text.IsSameCutText) < texts.Count(text.IsSameCutText))))
        {
            Add($"'{text.Text}' at {text.Ink} is cut.");
        }

        foreach (var text in texts.Where(text => text is { IsClipped: true, IsAtEdge: false, IsCut: false } && right.TrueForAll(look => CountClipped(look.Texts, text) < CountClipped(texts, text))))
        {
            Add($"'{text.Text}' at {text.Ink} has no room for all its letters.");
        }

        foreach (var (text, count) in look.Wrapped.Where(pair => right.TrueForAll(look => look.Counts.ContainsKey(pair.Key) && look.Wrapped.GetValueOrDefault(pair.Key) < pair.Value)))
        {
            Add($"'{text}' has more than one line {count} times.");
        }

        // Cells and charts draw their texts without a text block. The lines of a paragraph can end at other words, and what is at the edge of the window or of a list can go out of it.
        var all = string.Join(' ', texts.Select(static text => text.Text));
        foreach (var text in right[0].Texts.Where(static text => text is { IsClipped: false, IsCut: false, IsAtEdge: false, Ink.Bottom: < Height - 40 } && !SizeText().IsMatch(text.Text)))
        {
            if (!all.Contains(text.Text, StringComparison.Ordinal) && right.TrueForAll(look => look.Texts.Exists(other => other.Text == text.Text)))
            {
                Add($"'{text.Text}' at {text.Ink} is not drawn.");
            }
        }

        // What has no room can also go, such as an item of a status bar. A page with the size of a control shows another number.
        foreach (var (text, count) in right[0].Counts.Where(static pair => !SizeText().IsMatch(pair.Key)))
        {
            var shown = look.Counts.GetValueOrDefault(text);
            if (right.TrueForAll(look => look.Counts.GetValueOrDefault(text) > shown))
            {
                Add($"'{text}' is there {shown} times, and {count} times at 100 %.");
            }
        }

        foreach (var (visual, place) in look.Outside.Where(pair => right.TrueForAll(look => !look.Outside.ContainsKey(pair.Key))))
        {
            Add($"{visual} is not in the one around it: {place}.");
        }

        // Whether a row at the end of a sheet is seen at all depends on a pixel, so those that are cut there too do not count.
        static int CountClipped(List<DrawnText> texts, DrawnText like) => texts.Count(text => text is { IsClipped: true, IsAtEdge: false } && text.Text == like.Text);

        void Add(string text) => faults.Add(string.Create(CultureInfo.InvariantCulture, $"{scale}, {state}: {text}"));
    }

    [GeneratedRegex(@"^[\d.]+, [\d.]+$", RegexOptions.CultureInvariant)]
    private static partial Regex SizeText();

    private static void Visit(Visual visual, Look look, bool isCounted = true)
    {
        if (visual is TextBlock { Shown: { Text.IsEmpty: false } lines })
        {
            var text = lines.Text.ToString();
            look.Counts[text] = look.Counts.GetValueOrDefault(text) + (isCounted ? 1 : 0);
            if (lines.Lines.Length > 1)
            {
                look.Wrapped[text] = look.Wrapped.GetValueOrDefault(text) + 1;
            }
        }

        // How many rows of a list are in view depends on a pixel.
        isCounted &= visual is not ItemRows;
        foreach (var child in visual.UntrackedChildren)
        {
            if (!child.IsPresent)
            {
                continue;
            }

            var place = new RectF64(child.Position, child.Size);
            if (visual is not ScrollViewer && place is { Width: > 0, Height: > 0 } && (place.Right > visual.Size.Width + .01 || place.Bottom > visual.Size.Height + .01))
            {
                look.Outside.TryAdd($"{child.GetType().Name} in {visual.GetType().Name}", string.Create(CultureInfo.InvariantCulture, $"{place} in {visual.Size}"));
            }

            Visit(child, look, isCounted);
        }
    }

    /// <summary>What a window shows.</summary>
    /// <param name="Texts">The texts in its picture.</param>
    /// <param name="Wrapped">How many text blocks with the same text have more than one line.</param>
    /// <param name="Counts">How many text blocks have the same text.</param>
    /// <param name="Outside">The kinds of visuals that are larger than the ones around them.</param>
    private sealed record Look(List<DrawnText> Texts, Dictionary<string, int> Wrapped, Dictionary<string, int> Counts, Dictionary<string, string> Outside);
}
