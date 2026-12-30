// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.Ansi;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tests;

/// <summary>The text and the colors of a program that nobody controls.</summary>
[TestClass]
public sealed class LogTextReaderTests
{
    [TestMethod]
    [DataRow("", "")]
    [DataRow("one", "one")]
    [DataRow("one\n", "one")]
    [DataRow("one\n\n", "one|")]
    [DataRow("one\r\ntwo", "one|two")]
    [DataRow("one\r\r\ntwo", "one|two")]
    [DataRow("50%\r100%\r", "50%|100%")]
    [DataRow("one\u2028two\u2029three\u0085four", "one|two|three|four")]
    [DataRow("a\tb", "a       b")]
    [DataRow("12345678\tb", "12345678        b")]
    [DataRow("a\0b\bc\u007Fd\u0088e", "abcde")]
    public void Lines(string text, string expected) => Assert.AreEqual(expected, Join(text));

    [TestMethod]
    [DataRow("\e[2J\e[1;1Hone\e[K\e[10A two\e[?25l", "one two", DisplayName = "Clear and move")]
    [DataRow("\e]0;title\aone\e]2;title\e\\ two", "one two", DisplayName = "Title")]
    [DataRow("\e]8;;https://example.org\e\\link\e]8;;\e\\", "link", DisplayName = "Link")]
    [DataRow("\e]52;c;c2VjcmV0\aone", "one", DisplayName = "Clipboard")]
    [DataRow("\ePq#0;2;0;0;0\e\\one\e_Gf=32;AAAA\e\\", "one", DisplayName = "Pictures")]
    [DataRow("\u009B2Jone\u009D0;title\u009C two\u0090x\u009C", "one two", DisplayName = "Of one character")]
    [DataRow("\econe\e7\e8\e(B\e#8\eOPtwo", "onetwo", DisplayName = "Of two or three characters")]
    public void WhatMovesClearsOrOpens_IsLeftOut(string text, string expected) => Assert.AreEqual(expected, Join(text));

    [TestMethod]
    [DataRow("one\e", "one")]
    [DataRow("one\e[", "one")]
    [DataRow("one\e[31", "one")]
    [DataRow("one\e[31\ntwo", "one|two")]
    [DataRow("one\e[31\u00E9two", "one\u00E9two")]
    [DataRow("one\e\e[2Jtwo", "onetwo")]
    [DataRow("one\e]0;title\ntwo\a", "one0;title|two")]
    [DataRow("one\e]0;title", "one0;title")]
    [DataRow("one\ePtwo\e[2J three", "onetwo three")]
    [DataRow("one\e\u00E9two", "one\u00E9two")]
    [DataRow("one\e[99999999999999999999mtwo", "onetwo")]
    public void ABrokenSequence_HidesNoTextBehindIt(string text, string expected) => Assert.AreEqual(expected, Join(text));

    [TestMethod]
    [DataRow("\e[31mred", "0:i1/-/None")]
    [DataRow("a\e[1;4mb\e[mc", "1:-/-/Bold, Underline 2:-/-/None")]
    [DataRow("\e[1;ma\e[1mb\e[;2mc", "1:-/-/Bold 2:-/-/Faint")]
    [DataRow("\e[91;104ma\e[39mb\e[49mc", "0:i9/i12/None 1:-/i12/None 2:-/-/None")]
    [DataRow("\e[38;5;200ma\e[48;2;1;2;3mb", "0:i200/-/None 1:i200/#010203/None")]
    [DataRow("\e[38:5:200ma\e[38:2:1:2:3mb\e[38:2::4:5:6mc", "0:i200/-/None 1:#010203/-/None 2:#040506/-/None")]
    [DataRow("\e[4:3ma\e[4:0mb", "0:-/-/Underline 1:-/-/None")]
    [DataRow("\e[58;2;1;1;1;7ma\e[27mb", "0:-/-/Inverse 1:-/-/None")]
    [DataRow("\e[58:5:4;9ma\e[29mb", "0:-/-/Strikethrough 1:-/-/None")]
    [DataRow("\e[38;5;300ma\e[38;2;256;0;0mb\e[38mc\e[38;5md\e[38;9me", "")]
    [DataRow("\e[5;8;3mseen", "", DisplayName = "Hidden, blinking and slanted letters are usual ones")]
    [DataRow("\e[?1ma\e[>4;1mb\e[1 mc", "", DisplayName = "Others that end with the same letter")]
    [DataRow("\e[1m\e[31m\e[0ma", "", DisplayName = "Only what a letter has")]
    public void Styles(string text, string expected)
    {
        var lines = Read(text);
        Assert.HasCount(1, lines);
        Assert.AreEqual(expected, string.Join(' ', lines[0].Runs.Select(Format)));
    }

    [TestMethod]
    public void AStyle_GoesOnInTheNextLine()
    {
        var lines = Read("\e[32mone\ntwo\e[0m\nthree");
        Assert.AreEqual("0:i2/-/None|0:i2/-/None|", string.Join('|', lines.Select(static line => string.Join(' ', line.Runs.Select(Format)))));
    }

    [TestMethod]
    public void ALongLine_GoesOnInTheNextOne_AndNoCharacterIsCut()
    {
        var text = new string('x', LogTextReader.MaxLength - 1) + "\U0001F600" + new string('y', LogTextReader.MaxLength);
        var lines = Read(text);
        Assert.HasCount(3, lines);
        Assert.AreEqual(LogTextReader.MaxLength - 1, lines[0].Text.Length);
        Assert.IsTrue(lines[1].Text.StartsWith("\U0001F600", StringComparison.Ordinal));
        Assert.AreEqual(text, string.Concat(lines.Select(static line => line.Text)));
        Assert.HasCount(1, Read(new string('x', LogTextReader.MaxLength)));
    }

    [TestMethod]
    public void VeryManyStyles_LeaveTheLastOnes()
    {
        var text = new StringBuilder();
        for (var i = 0; i < 2000; i++)
        {
            text.Append(CultureInfo.InvariantCulture, $"\e[3{i % 8}mx");
        }

        var line = Read(text.ToString()).Single();
        Assert.AreEqual(2000, line.Text.Length);
        Assert.HasCount(LogTextReader.MaxRuns, line.Runs);
    }

    [TestMethod]
    [DataRow("\e]")]
    [DataRow("\eP")]
    [DataRow("\e[")]
    [DataRow("\e]\a\eP")]
    [DataRow("\e")]
    [DataRow("\e[1;")]
    [DataRow("\r")]
    [DataRow("\u009D\e\\\u0090")]
    public void AMillionStarts_AreReadInOneGo(string part)
    {
        // The time that this needs would grow with the square of the length, if each one looked for its own end.
        var lines = Read(string.Concat(Enumerable.Repeat(part, 1_000_000)) + "\u00E9");
        Assert.EndsWith("\u00E9", lines[^1].Text);
    }

    [TestMethod]
    public void AnyCharacters_AreReadToTheEnd()
    {
        // Mostly the characters that mean something. Nothing fails, and nothing that a terminal would do stays in the text.
        const string Often = "\e\e\e\e[[]]PX^_\\;;::0123456789mmHJ?>!( \a\r\n\t\u009B\u009C\u009D\u0090\0ab\u00E9\u2028\uD83D\uDE00";
        var random = new Random(1);
        var text = new char[400];
        for (var round = 0; round < 20_000; round++)
        {
            var length = random.Next(text.Length);
            for (var i = 0; i < length; i++)
            {
                text[i] = random.Next(20) == 0 ? (char)random.Next(0x3000) : Often[random.Next(Often.Length)];
            }

            var kept = 0;
            foreach (var line in Read(new string(text, 0, length), random.Next(2) == 0 ? LogTextReader.MaxLength : 2 + random.Next(30)))
            {
                kept += line.Text.Count(static c => c != ' ');
                Assert.IsFalse(LogTextReader.IsSpecial(line.Text), $"Round {round}");
                Assert.IsTrue(line.Runs.Zip(line.Runs.Skip(1)).All(static pair => pair.First.Start < pair.Second.Start && pair.First.Style != pair.Second.Style), $"Round {round}");
                Assert.IsTrue(line.Runs.All(run => run.Start < line.Text.Length), $"Round {round}");
            }

            Assert.IsLessThanOrEqualTo(length, kept);
        }
    }

    [TestMethod]
    public void TheTextAndTheStyles_AreAsXenoAtomAnsiReadsThem()
    {
        string[] sequences = ["\e[2J", "\e[3;4H", "\e]0;title\a", "\e]8;;https://example.org\e\\", "\e[?25h", "\e7", "\ePabc\e\\", "\e(B"];
        var random = new Random(2);
        using var parser = new AnsiStyledTextParser();
        for (var round = 0; round < 20_000; round++)
        {
            var text = new StringBuilder();
            for (var part = random.Next(12); part >= 0; part--)
            {
                _ = random.Next(4) switch
                {
                    0 => text.Append(sequences[random.Next(sequences.Length)]),
                    1 => text.Append("ab \u00E9\U0001F600"[..random.Next(5)]),
                    _ => text.Append("\e[").AppendJoin(';', Enumerable.Range(0, random.Next(4)).Select(_ => CreateNumber(random))).Append('m'),
                };
            }

            var input = text.ToString();
            var expected = new List<(char, LogStyle)>();
            foreach (var run in parser.Parse(input))
            {
                var style = new LogStyle(Convert(run.Style.Foreground), Convert(run.Style.Background), Convert(run.Style.Decorations));
                expected.AddRange(run.Text.Select(c => (c, style)));
            }

            var line = Read(input).Single();
            var actual = line.Text.Select((c, i) => (c, line.Runs.LastOrDefault(run => run.Start <= i).Style)).ToList();
            CollectionAssert.AreEqual(expected, actual, $"Round {round}: {input.Replace("\e", "ESC ", StringComparison.Ordinal)}");
        }
    }

    [TestMethod]
    public void The256Colors_AreAsOfXterm()
    {
        Assert.AreEqual(Color.FromSrgb(205, 0, 0), LogStyle.GetColor(LogStyle.FromIndex(1)));
        Assert.AreEqual(Color.FromSrgb(255, 255, 255), LogStyle.GetColor(LogStyle.FromIndex(15)));
        Assert.AreEqual(Color.FromSrgb(127, 127, 127), LogStyle.GetColor(LogStyle.FromIndex(8)));
        Assert.AreEqual(Color.FromSrgb(0, 0, 0), LogStyle.GetColor(LogStyle.FromIndex(16)));
        Assert.AreEqual(Color.FromSrgb(255, 135, 95), LogStyle.GetColor(LogStyle.FromIndex(209)));
        Assert.AreEqual(Color.FromSrgb(238, 238, 238), LogStyle.GetColor(LogStyle.FromIndex(255)));
        Assert.AreEqual(Color.FromSrgb(1, 2, 3), LogStyle.GetColor(LogStyle.FromRgb(1, 2, 3)));
    }

    private static string CreateNumber(Random random) => random.Next(10) switch
    {
        0 => "",
        1 => string.Create(CultureInfo.InvariantCulture, $"38;5;{random.Next(256)}"),
        2 => string.Create(CultureInfo.InvariantCulture, $"48;2;{random.Next(256)};{random.Next(256)};{random.Next(256)}"),
        3 => "0",

        // What is said twice below the letters, and the color of this line, are read in different ways.
        _ => random.Next(108) is not (21 or 38 or 48 or 58) and var number ? number.ToString(CultureInfo.InvariantCulture) : "1",
    };

    private static uint Convert(AnsiColor? color) => color switch
    {
        { Kind: AnsiColorKind.Basic16 or AnsiColorKind.Indexed256 } => LogStyle.FromIndex(color.Value.Index),
        { Kind: AnsiColorKind.Rgb } => LogStyle.FromRgb(color.Value.R, color.Value.G, color.Value.B),
        _ => 0,
    };

    private static LogMarks Convert(AnsiDecorations decorations)
        => (decorations.HasFlag(AnsiDecorations.Bold) ? LogMarks.Bold : 0) | (decorations.HasFlag(AnsiDecorations.Dim) ? LogMarks.Faint : 0)
            | (decorations.HasFlag(AnsiDecorations.Underline) ? LogMarks.Underline : 0) | (decorations.HasFlag(AnsiDecorations.Strikethrough) ? LogMarks.Strikethrough : 0)
            | (decorations.HasFlag(AnsiDecorations.Invert) ? LogMarks.Inverse : 0);

    private static string Join(string text) => string.Join('|', Read(text).Select(static line => line.Text));

    private static string Format(LogRun run)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{run.Start}:{Get(run.Style.Ink)}/{Get(run.Style.Ground)}/{run.Style.Marks}");

        static string Get(uint color) => color == 0 ? "-" : LogStyle.GetIndex(color) is >= 0 and var index ? $"i{index}" : $"#{color & 0xFFFFFF:X6}";
    }

    private static List<(string Text, LogRun[] Runs)> Read(string text, int maxLength = LogTextReader.MaxLength)
    {
        var (line, runs) = (new char[maxLength], new LogRun[LogTextReader.MaxRuns]);
        var result = new List<(string, LogRun[])>();
        var reader = new LogTextReader(text);
        bool hasMore;
        do
        {
            hasMore = reader.Read(line, runs, out var length, out var runCount);
            result.Add((new string(line, 0, length), runs[..runCount]));
        }
        while (hasMore);

        return result;
    }
}
