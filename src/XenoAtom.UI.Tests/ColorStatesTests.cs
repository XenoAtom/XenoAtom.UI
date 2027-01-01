// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What a colorizer has said at some lines, while the text changes.</summary>
[TestClass]
public sealed class ColorStatesTests
{
    private static readonly BracketColorizer s_colorizer = new();

    [TestMethod]
    public void Checkpoints_CompareTheContentsOfAnImmutableStack()
    {
        var document = new TextDocument("stop\n" + string.Concat(Enumerable.Repeat("text\n", 500)));
        var (states, scan, colorizer) = (new ColorStates(), new ColorScan(), new DelimiterColorizer());
        Scan();
        Assert.AreEqual("stop", states.Find(200).State.Context);
        var version = document.Version;
        document.Replace(0, 4, "done");
        Assert.IsTrue(document.TryGetChanges(version, out var changes));
        states.Apply(changes);
        Scan();
        Assert.IsFalse(scan.HasMet);
        Assert.AreEqual("done", states.Find(200).State.Context);

        version = document.Version;
        document.Insert(8, "!");
        Assert.IsTrue(document.TryGetChanges(version, out changes));
        states.Apply(changes);
        Scan();
        Assert.IsTrue(scan.HasMet, "A new string with the same contents is the same state.");

        void Scan()
        {
            Assert.IsTrue(states.TryBegin(scan));
            scan.Run(document.Root, colorizer, int.MaxValue, mustFind: true, default);
            states.End(scan);
            Assert.IsTrue(states.AreRight);
        }
    }

    private sealed class DelimiterColorizer : ITextColorizer
    {
        public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
            => state.Context is null ? new TextColorState { Context = line.ToString() } : state;
    }

    [TestMethod]
    public void StatesOfALargeText_AreFoundInSteps()
    {
        var document = new TextDocument(string.Join('\n', Enumerable.Repeat("a line", 10_000)));
        var (states, scan) = (new ColorStates(), new ColorScan());
        var steps = 0;
        while (states.TryBegin(scan))
        {
            scan.Run(document.Root, s_colorizer, maxLength: 10_000, mustFind: true, default);
            states.End(scan);
            steps++;
        }

        Assert.IsGreaterThan(5, steps);
        Assert.IsTrue(states.AreRight);
        Assert.AreEqual((10_000 + 63) / 64, states.Count);
    }

    [TestMethod]
    public void AChange_IsFollowedOnlyUntilAStateIsAsBefore()
    {
        var document = new TextDocument(string.Join('\n', Enumerable.Repeat("a line", 100_000)));
        var (states, scan, version) = (new ColorStates(), new ColorScan(), document.Version);
        Finish(document, states, scan);

        document.Insert(document.GetLine(50_000).Start, "one\ntwo\n");
        Assert.IsTrue(document.TryGetChanges(version, out var changes));
        states.Apply(changes);
        Assert.IsFalse(states.AreRight);
        Assert.IsTrue(states.TryBegin(scan));
        scan.Run(document.Root, s_colorizer, int.MaxValue, mustFind: true, default);
        Assert.IsTrue(scan.HasMet);
        Assert.HasCount(1, scan.Found);
        var state = scan.Found[0];
        Assert.AreEqual(new ColorRange(50_000, state.Line + 1), states.End(scan), "The lines up to this state can have other colors.");
        Assert.IsTrue(states.AreRight);

        // A bracket that stays open changes all that comes after it.
        version = document.Version;
        document.Insert(document.GetLine(50_000).Start, "{");
        Assert.IsTrue(document.TryGetChanges(version, out changes));
        states.Apply(changes);
        states.TryBegin(scan);
        scan.Run(document.Root, s_colorizer, int.MaxValue, mustFind: true, default);
        Assert.IsFalse(scan.HasMet);
        Assert.IsGreaterThan(50_000, states.End(scan).End);
    }

    /// <summary>Changes come while a scan runs, and scans end early. At the end all states are those of a scan from the first line.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void RandomChanges_EndWithTheRightStates(int seed)
    {
        var random = new Random(seed);
        var document = new TextDocument(string.Join('\n', Enumerable.Range(0, 1500).Select(i => i % 7 == 0 ? "{" : i % 7 == 5 ? "}" : "text")));
        var (states, scan, version) = (new ColorStates(), new ColorScan(), document.Version);
        for (var i = 0; i < 1500; i++)
        {
            var isScanning = random.Next(3) > 0 && states.TryBegin(scan);
            var root = document.Root;
            if (isScanning)
            {
                scan.Run(root, s_colorizer, random.Next(1, 4000), mustFind: random.Next(2) == 0, new CancellationToken(random.Next(8) == 0));
            }

            for (var count = random.Next(4) == 0 ? random.Next(100) : random.Next(4); count > 0; count--)
            {
                var start = random.Next(document.Length + 1);
                var length = random.Next(5) == 0 ? Math.Min(random.Next(600), document.Length - start) : 0;
                document.Replace(start, length, random.Next(6) switch { 0 => "{", 1 => "}", 2 => "\n", 3 => "a\n{\nb\n", 4 => new string('\n', random.Next(150)), _ => "x" });
            }

            Assert.IsTrue(document.TryGetChanges(version, out var changes));
            version = document.Version;
            states.Apply(changes);
            if (isScanning)
            {
                foreach (var change in changes)
                {
                    scan.Move(change);
                }

                states.End(scan);
            }

            if (i % 50 == 0)
            {
                Finish(document, states, scan);
                AssertAreRight(document, states);
            }
        }
    }

    private static void Finish(TextDocument document, ColorStates states, ColorScan scan)
    {
        for (var i = 0; states.TryBegin(scan); i++)
        {
            Assert.IsLessThan(10_000, i);
            scan.Run(document.Root, s_colorizer, 5000, mustFind: true, default);
            states.End(scan);
        }

        Assert.IsTrue(states.AreRight);
    }

    private static void AssertAreRight(TextDocument document, ColorStates states)
    {
        var (state, last) = (default(TextColorState), 0);
        using var reader = document.ReadLines(0);
        while (reader.MoveNext())
        {
            var line = reader.Line.Index;
            var found = states.Find(line);
            last = found.Line == line ? line : last;
            Assert.IsLessThanOrEqualTo(2 * ColorStates.Distance, line - last);
            if (found.Line == line)
            {
                Assert.AreEqual(state, found.State, $"line {line}");
            }

            state = s_colorizer.ColorLine(reader.Text, state, default);
        }
    }

    /// <summary>The state is the number of open brackets.</summary>
    private sealed class BracketColorizer : ITextColorizer
    {
        public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors) => new(Math.Max(0, state.Value + line.Count('{') - line.Count('}')));
    }
}
