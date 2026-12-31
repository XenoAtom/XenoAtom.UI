// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Which visuals of a row are left out when it has no room for all.</summary>
[TestClass]
public sealed class OverflowRowTests
{
    private const int More = 20, Spacing = 2;

    [TestMethod]
    public void TheLeastImportantGo_UntilTheOthersFit()
    {
        // One after the other goes and all is added up again, which is simple and slow.
        var random = new Random(7);
        var rows = new List<(OverflowRow Row, int Room, (int Width, int Importance, bool IsRule)[] Items)>();
        for (var i = 0; i < 300; i++)
        {
            var hasRules = i % 2 == 0;
            var items = Enumerable.Range(0, random.Next(1, 14)).Select(_ => hasRules && random.Next(4) == 0 ? (1, 0, true) : (random.Next(5, 60), random.Next(3), false)).ToArray();
            var room = random.Next(40, 400);
            var row = new OverflowRow(new TextBlock("") { Width = More }) { Spacing = Spacing, Width = room, GetImportance = static item => int.Parse(item.Name!) };
            foreach (var (width, importance, isRule) in items)
            {
                row.Add(isRule ? new Rule { Width = width, Name = "0" } : new TextBlock("") { Width = width, Name = $"{importance}" });
            }

            rows.Add((row, room, items));
        }

        using var app = new TestApplication(() => new Window("Test") { Width = 500, Height = 400, Content = new VStack([.. rows.Select(static row => row.Row)]) });
        foreach (var (row, room, items) in rows)
        {
            var shown = row.Items.ToArray().Select(row.ShowsChild);
            Assert.AreEqual(Text(GetShown(items, room)), Text(shown), $"{room}: {string.Join(", ", items)}");
        }

        static string Text(IEnumerable<bool> shown) => string.Concat(shown.Select(static isShown => isShown ? '1' : '0'));
    }

    [TestMethod]
    public void HundredsWithoutRoom_AreAskedAFewTimes()
    {
        const int Count = 300;
        var asked = 0;
        var row = new OverflowRow(new TextBlock("") { Width = More }) { Spacing = Spacing, Width = 300, GetImportance = _ => asked++ * 0 };
        for (var i = 0; i < Count; i++)
        {
            row.Add(new TextBlock("") { Width = 50 });
        }

        using var app = new TestApplication(() => new Window("Test") { Width = 500, Height = 400, Content = row });
        Assert.AreEqual(Count - 5, row.LeftOutCount);
        asked = 0;
        row.Width = 200;
        app.Turn();
        Assert.AreEqual(Count - 3, row.LeftOutCount);
        Assert.IsLessThan(10 * Count, asked);
    }

    private static bool[] GetShown((int Width, int Importance, bool IsRule)[] items, int room)
    {
        var shown = items.Select(static _ => true).ToArray();
        SetRules();
        if (GetWidth() <= room)
        {
            return shown;
        }

        while (GetWidth() > room - More - Spacing)
        {
            var least = Enumerable.Range(0, items.Length).Where(i => shown[i] && !items[i].IsRule).OrderBy(i => items[i].Importance).ThenByDescending(static i => i).First();
            shown[least] = false;
            SetRules();
        }

        return shown;

        int GetWidth() => items.Where((_, i) => shown[i]).Sum(static item => item.Width + Spacing) - (shown.Contains(true) ? Spacing : 0);

        // A line is only there between two others, and only one.
        void SetRules()
        {
            for (var i = 0; i < items.Length; i++)
            {
                if (items[i].IsRule)
                {
                    var before = Enumerable.Range(0, i).Where(j => !items[j].IsRule && shown[j]).DefaultIfEmpty(-1).Max();
                    var hasAfter = Enumerable.Range(i, items.Length - i).Any(j => !items[j].IsRule && shown[j]);
                    shown[i] = before >= 0 && hasAfter && !Enumerable.Range(before + 1, i - before - 1).Any(j => items[j].IsRule);
                }
            }
        }
    }
}
