// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The lines of a log, which any thread writes and the UI thread takes.</summary>
[TestClass]
public sealed class LogDocumentTests
{
    private const long Least = 256 * 1024;

    // A line has these characters, so about a thousand of them fill a block of 32,768.
    private static readonly string s_hundred = new('x', 100);

    [TestMethod]
    public void ALine_HasWhatWasAdded()
    {
        var log = new LogDocument();
        var time = new DateTimeOffset(2026, 12, 30, 8, 4, 12, 123, TimeSpan.FromMinutes(330));
        log.Add(LogSeverity.Warning, time, "net", "No answer");
        log.Add(LogSeverity.Error, "Failed\nat Main");
        log.Add("One");
        Assert.AreEqual(4, log.Count);
        var line = log[0];
        Assert.AreEqual((0, LogSeverity.Warning, time, "net", "No answer"), (line.Number, line.Severity, line.Time, line.Source.ToString(), line.Text.ToString()));
        Assert.AreEqual(TimeSpan.FromMinutes(330), line.Time.Offset, "It is shown as it was given.");
        Assert.AreEqual((LogSeverity.Error, "Failed", "at Main"), (log[1].Severity, log[1].ToString(), log[2].ToString()));
        Assert.AreEqual(LogSeverity.Info, log[3].Severity);
        Assert.IsTrue(log[3] == log[3] && log[3] != log[2] && !log[3].Equals("One"));
        Assert.AreEqual(0, line.DroppedCount);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => log[4]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => log[-1]);
    }

    [TestMethod]
    public void ALineWithoutATime_GetsTheOneOfTheClock()
    {
        var clock = new FixedClock { Now = new DateTimeOffset(2026, 12, 30, 8, 4, 12, TimeSpan.Zero) };
        var log = new LogDocument(clock);
        log.Add("one");
        clock.Now += TimeSpan.FromSeconds(3);
        log.Add("two");
        Assert.AreEqual((clock.Now.AddSeconds(-3), clock.Now), (log[0].Time, log[1].Time));
        Assert.ThrowsExactly<ArgumentNullException>(() => new LogDocument(null!));
    }

    [TestMethod]
    public void ASource_IsShortAndHasNoSequences()
    {
        var log = new LogDocument();
        log.Add(LogSeverity.Info, "\e[31mnet\nother", "one");
        log.Add(LogSeverity.Info, new string('s', 100), "two");
        Assert.AreEqual("net", log[0].Source.ToString());
        Assert.AreEqual(64, log[1].Source.Length);
    }

    [TestMethod]
    public void EmptyLines_AreLines()
    {
        var log = new LogDocument();
        log.Add("");
        log.Add("\n\n");
        Assert.AreEqual(3, log.Count);
        Assert.IsTrue(default(LogLine).Text.IsEmpty);
    }

    [TestMethod]
    public void WithoutAnApplication_TheOldestLinesGo_AndAreEmptyThen()
    {
        var log = new LogDocument { Limit = Least };
        log.Add("first");
        var first = log[0];
        for (var i = 0; i < 10_000; i++)
        {
            log.Add(string.Create(CultureInfo.InvariantCulture, $"{i} {s_hundred}"));
        }

        var count = log.Count;
        Assert.IsTrue(count is > 800 and < 1300, $"{count}");
        Assert.StartsWith("9999 ", log[count - 1].ToString());
        Assert.AreEqual(10_000, log[count - 1].Number, "A number is never given again.");
        Assert.AreEqual(("", "", LogSeverity.Info, 0L), (first.ToString(), first.Source.ToString(), first.Severity, first.DroppedCount));
        Assert.AreEqual(0, log.DroppedCount, "Nobody was too slow.");
    }

    [TestMethod]
    public void Clear_TakesAllAway_AndNoNumberComesAgain()
    {
        var log = new LogDocument();
        log.Add("one");
        log.Add("two");
        var last = log[1].Number;
        log.Add("three");
        log.Clear();
        Assert.AreEqual(0, log.Count);
        log.Add("four");
        Assert.AreEqual(1, log.Count);
        Assert.AreEqual("four", log[0].ToString());
        Assert.IsGreaterThan(last, log[0].Number);
    }

    [TestMethod]
    public void WhileTheUIThreadIsBusy_TheOldestThatWaitAreDropped_AndTheirPlaceSaysHowMany()
    {
        var log = new LogDocument { QueueLimit = Least };
        log.Add("before");
        using var app = new TestApplication(() => new Window("Test") { Content = new TextBlock(() => $"{log.Count}") });
        app.Run(() =>
        {
            Assert.AreEqual(1, log.Count);

            // One turn of the UI thread, in which another thread writes.
            var writer = new Thread(() =>
            {
                for (var i = 0; i < 10_000; i++)
                {
                    log.Add(string.Create(CultureInfo.InvariantCulture, $"{i} {s_hundred}"));
                }
            });
            writer.Start();
            writer.Join();
            Assert.AreEqual(1, log.Count, "All who ask in one turn see the same.");
        });
        app.Turn();
        app.Run(() =>
        {
            var gaps = Enumerable.Range(0, log.Count).Select(i => log[i]).Where(static line => line.DroppedCount > 0).ToList();
            Assert.HasCount(1, gaps);
            Assert.AreEqual(log.DroppedCount, gaps[0].DroppedCount);
            Assert.IsGreaterThan(8000, log.DroppedCount);
            Assert.AreEqual((LogSeverity.Warning, ""), (gaps[0].Severity, gaps[0].ToString()));
            Assert.AreEqual(10_001, log.DroppedCount + log.Count - 1, "Each line is there or counted.");
            var next = log[(int)gaps[0].Number + 1];
            Assert.AreEqual(next.Time, gaps[0].Time);

            // What is left has no other hole.
            var number = int.Parse(next.Text[..next.Text.IndexOf(' ')], CultureInfo.InvariantCulture);
            for (var i = (int)gaps[0].Number + 1; i < log.Count; i++)
            {
                Assert.StartsWith(string.Create(CultureInfo.InvariantCulture, $"{number++} "), log[i].ToString());
            }

            Assert.AreEqual(10_000, number);
        });
    }

    [TestMethod]
    public void WhileNobodyLooks_TheUIThreadStillTakesTheLines()
    {
        // No view reads the log any more, as after its page was left.
        using var app = new TestApplication(static () => new Window("Test"));
        var log = new LogDocument { QueueLimit = Least };
        app.Run(() => Assert.AreEqual(0, log.Count));
        for (var i = 0; i < 10_000; i++)
        {
            log.Add(s_hundred);
            app.Turn();
        }

        app.Run(() => Assert.AreEqual((10_000, 0L), (log.Count, log.DroppedCount)));
    }

    [TestMethod]
    public void AfterTheApplication_TheLogGoesOn()
    {
        var log = new LogDocument { QueueLimit = Least };
        using (var app = new TestApplication(static () => new Window("Test")))
        {
            app.Run(() => Assert.AreEqual(0, log.Count));
        }

        for (var i = 0; i < 10_000; i++)
        {
            log.Add(s_hundred);
        }

        Assert.AreEqual((10_000, 0L), (log.Count, log.DroppedCount));
    }

    [TestMethod]
    public void ManyThreads_LoseNoLine_AndEachKeepsItsOrder()
    {
        const int Writers = 8;
        const int Lines = 20_000;
        using var app = new TestApplication(static () => new Window("Test"));
        var log = new LogDocument();
        app.Run(() => Assert.AreEqual(0, log.Count));
        var threads = Enumerable.Range(0, Writers).Select(writer => new Thread(() =>
        {
            for (var i = 0; i < Lines; i++)
            {
                // Some with a color, which are read under the same lock.
                log.Add((i % 3 == 0 ? "\e[31m" : "") + string.Create(CultureInfo.InvariantCulture, $"{writer} {i}"));
            }
        })).ToArray();
        foreach (var thread in threads)
        {
            thread.Start();
        }

        // The application reads while they write, until all of them have ended.
        var next = new int[Writers];
        var read = 0;
        while (true)
        {
            var isDone = threads.All(static thread => !thread.IsAlive);
            app.Advance(TimeSpan.FromMilliseconds(17));
            app.Run(() =>
            {
                for (; read < log.Count; read++)
                {
                    var text = log[read].Text;
                    Assert.AreEqual(next[text[0] - '0']++, int.Parse(text[2..], CultureInfo.InvariantCulture));
                }
            });
            if (isDone && read == Writers * Lines)
            {
                break;
            }
        }

        Assert.IsTrue(next.All(static count => count == Lines));
        app.Run(() => Assert.AreEqual(0, log.DroppedCount));
    }

    [TestMethod]
    [DoNotParallelize]
    public void AFullLog_AllocatesNothing()
    {
        using var app = new TestApplication(static () => new Window("Test"));
        var log = new LogDocument { Limit = Least };
        var time = DateTimeOffset.UnixEpoch;
        app.Run(() => Assert.AreEqual(0, log.Count));
        Write();
        Assert.AreEqual(0, app.Allocations(Write));

        void Write()
        {
            for (var i = 0; i < 5; i++)
            {
                for (var line = 0; line < 1667; line++)
                {
                    log.Add(LogSeverity.Info, time, "net", line % 2 == 0 ? s_hundred : "\e[1;31mred\e[0m and\ttext");
                }

                app.Advance(TimeSpan.FromMilliseconds(17));
                app.Run(() => _ = log.Count);
            }
        }
    }

    [TestMethod]
    public void Limits_HaveALeastValue()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new LogDocument { Limit = Least - 1 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new LogDocument { QueueLimit = Least - 1 });
        Assert.AreEqual((64L << 20, 16L << 20), (new LogDocument().Limit, new LogDocument().QueueLimit));
    }

    [TestMethod]
    public void TheItemsOfAList_AreToldWhatHasChanged()
    {
        var log = new LogDocument { Limit = Least };
        var items = new LogItems(log);
        var position = 0L;
        Assert.IsTrue(items.TryGetChanges(ref position, out var changes));
        Assert.AreEqual(0, changes.Length);
        log.Add("one");
        log.Add("two");
        Assert.IsTrue(items.TryGetChanges(ref position, out changes));
        Assert.AreEqual(new ListChange(ListChangeKind.Insert, 0, 2, 0), changes.ToArray().Single());

        // A list that follows the changes always has the same as the document.
        var list = new List<long> { 0, 1 };
        var random = new Random(3);
        for (var round = 0; round < 300; round++)
        {
            if (random.Next(40) == 0)
            {
                log.Clear();
            }

            for (var i = random.Next(400); i > 0; i--)
            {
                log.Add(s_hundred);
            }

            Assert.IsTrue(items.TryGetChanges(ref position, out changes));
            foreach (var change in changes)
            {
                if (change.Kind == ListChangeKind.Remove)
                {
                    list.RemoveRange(change.Index, change.Count);
                }
                else
                {
                    list.InsertRange(change.Index, Enumerable.Repeat(-1L, change.Count));
                }
            }

            // Only what is there after all changes can be asked for.
            for (var i = 0; i < list.Count; i++)
            {
                list[i] = list[i] < 0 ? items[i].Number : list[i];
            }

            CollectionAssert.AreEqual(Enumerable.Range(0, items.Count).Select(i => items[i].Number).ToList(), list, $"Round {round}");
        }

        var other = 0L;
        Assert.IsFalse(items.TryGetChanges(ref other, out _), "Who comes later reads all.");
        Assert.AreEqual(position, other);
    }

    private sealed class FixedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
