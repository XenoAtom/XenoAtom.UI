// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Files.Tests;

/// <summary>Something goes wrong at each single step of a work. Whatever it is, nothing that the user had is lost, and nothing is replaced that they have not seen.</summary>
[TestClass]
public sealed class FaultTests
{
    // Each file has a content that no other one has, so that it can be found again.
    private static readonly string[] s_files = ["a/one=1", "a/in/two=2", "a/in/three=3", "a/way->keep", "single=4", "c/a/one=old1", "c/other=5", "usb/a/in/two=old2", "usb/single=old4", "keep/six=6"];

    private static readonly (string Name, string Paths, string Folder, bool IsMove)[] s_transfers =
    [
        ("copy", "a single", "keep", false),
        ("move", "a single", "keep", true),
        ("copy together", "a single", "c", false),
        ("move together", "a single", "c", true),
        ("copy to a disk", "a single", "usb", false),
        ("move to a disk", "a single", "usb", true),
        ("move back from a disk", "usb/a usb/single", "", true),
    ];

    [TestMethod]
    [DynamicData(nameof(GetCases))]
    public void OneStepThatFails_LosesNothing(int transfer, ConflictChoice choice)
        => Sweep(transfer, choice, static (bench, _, _) => throw new IOException("This step fails."), isOnce: true);

    [TestMethod]
    [DynamicData(nameof(GetCases))]
    public void ADiskThatGoesAway_LosesNothing(int transfer, ConflictChoice choice)
        => Sweep(transfer, choice, static (bench, _, _) => throw new IOException("The disk does not answer."), isOnce: false);

    [TestMethod]
    [DynamicData(nameof(GetCases))]
    public void ACancel_LosesNothing(int transfer, ConflictChoice choice)
        => Sweep(transfer, choice, static (bench, _, _) => bench.Cancel.Cancel(), isOnce: true);

    [TestMethod]
    [DynamicData(nameof(GetCases))]
    public void AnotherProgramThatWrites_LosesNothing(int transfer, ConflictChoice choice)
    {
        // It writes at the old place and at the new one, in the moment before a step.
        foreach (var path in (string[])["a/one", "a/in/two", "a/in/new", "single", "keep/single", "c/single", "usb/single", "usb/a/in/two", "c/a/one"])
        {
            Sweep(transfer, choice, (bench, _, _) =>
            {
                try
                {
                    bench.Overwritten = bench.TryRead(path);
                    bench.Disk.Write(bench.Get(path), "of another program");
                    bench.HasWritten = true;
                }
                catch (IOException)
                {
                    // The way is not there now.
                }
            }, isOnce: true, mayWrite: path);
        }
    }

    [TestMethod]
    [DynamicData(nameof(GetCases))]
    public void AnUndo_GivesAllBack_OrLosesNothing(int transfer, ConflictChoice choice)
    {
        for (var step = 0; ; step++)
        {
            using var bench = Create(choice);
            var before = bench.GetAll();
            var (_, paths, folder, isMove) = s_transfers[transfer];
            var run = bench.Do(bench.CreateTransfer(paths, folder, isMove).Run);
            var after = bench.GetAll();
            var entry = new UndoEntry("It", run.Steps);
            var count = 0;
            bench.Disk.OnStep = (_, _) =>
            {
                if (count++ == step)
                {
                    throw new IOException("This step fails.");
                }
            };
            var (_, error) = bench.Try(entry.Run);
            bench.Disk.OnStep = null;
            AssertNothingLost(bench, before, $"undo of {s_transfers[transfer].Name}, step {step}: {error?.Message}");
            AssertNoPart(bench, error, $"step {step}");
            if (count <= step)
            {
                Assert.IsNull(error);
                CollectionAssert.AreEqual(before, bench.GetAll());
                Assert.IsTrue(count > 0 || run.Steps.Count == 0, "Nothing was tried.");
                return;
            }

            // Another try takes back the rest, when the first one has not stopped in the middle of one file.
            if (error is not null && bench.Try(entry.Run).Error is null)
            {
                CollectionAssert.AreEquivalent(before, bench.GetAll(), $"step {step}");
            }
        }
    }

    public static IEnumerable<object[]> GetCases()
    {
        for (var i = 0; i < s_transfers.Length; i++)
        {
            foreach (var choice in Enum.GetValues<ConflictChoice>())
            {
                yield return [i, choice];
            }
        }
    }

    private static WorkBench Create(ConflictChoice choice)
    {
        var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("usb");
        bench.With(s_files);
        bench.OnConflict = conflict => new ConflictAnswer(conflict.AreFolders || choice != ConflictChoice.PutTogether ? choice : ConflictChoice.Replace, false);

        // When the trash fails, the old one stays.
        bench.OnDelete = static _ => false;
        return bench;
    }

    private static void Sweep(int transfer, ConflictChoice choice, Action<WorkBench, string, string> fault, bool isOnce, string? mayWrite = null)
    {
        var (name, paths, folder, isMove) = s_transfers[transfer];
        for (var step = 0; ; step++)
        {
            using var bench = Create(choice);
            var before = bench.GetAll();
            var count = 0;
            bench.Disk.OnStep = (what, path) =>
            {
                var index = count++;
                if (isOnce ? index == step : index >= step)
                {
                    fault(bench, what, path);
                }
            };
            var work = bench.CreateTransfer(paths, folder, isMove);
            var (run, error) = bench.Try(work.Run);
            bench.Disk.OnStep = null;
            var where = $"{name}, {choice}, step {step} of {count}: {error?.Message}";
            Assert.IsTrue(error is null or OperationCanceledException || DiskThread.IsFromDisk(error), $"{where}\n{error}");
            AssertNothingLost(bench, before, where, mayWrite);
            AssertNoPart(bench, error, where);
            if (count <= step)
            {
                Assert.IsTrue(step > 0 && error is null, where);
                return;
            }

            // When nobody has written meanwhile, what was done can be taken back, also after a stop in the middle.
            if (mayWrite is null && !run.Steps.Exists(static step => step is UndoStep.Impossible) && !run.HasLeftovers)
            {
                bench.Undo(run);
                CollectionAssert.AreEquivalent(before, bench.GetAll().Where(static file => !file.Contains(".part", StringComparison.Ordinal)).ToArray(), where);
            }
        }
    }

    /// <summary>Each content from before is somewhere: at its old place, at another one or in the trash.</summary>
    private static void AssertNothingLost(WorkBench bench, string[] before, string where, string? written = null)
    {
        var now = GetContents(bench.GetAll()).Concat(bench.Disk.GetTrashContents()).ToHashSet(StringComparer.Ordinal);
        foreach (var file in before)
        {
            // What the other program itself has written over is gone, wherever it was then.
            if (file.Split('=') is [_, var content] && content != bench.Overwritten)
            {
                Assert.Contains(content, now, $"{file} is lost. {where}\n{string.Join('\n', bench.GetAll())}");
            }
        }

        if (written is not null && bench.GetAll().Length > 0)
        {
            // What the other program has written counts too, when it could write.
            Assert.IsTrue(!bench.HasWritten || now.Contains("of another program"), $"{written} of the other program is lost. {where}\n{string.Join('\n', bench.GetAll())}");
        }
    }

    /// <summary>Nothing under a hidden name stays, or the user hears where it is.</summary>
    private static void AssertNoPart(WorkBench bench, Exception? error, string where)
    {
        foreach (var file in bench.GetAll())
        {
            if (file.Split('/', '=').FirstOrDefault(static part => FileNames.IsPart(part)) is { } part)
            {
                Assert.IsTrue(error?.Message.Contains(part, StringComparison.Ordinal), $"Nobody says that {file} is there. {where}");
            }
        }
    }

    private static IEnumerable<string> GetContents(string[] files) => files.Where(static file => file.Contains('=')).Select(static file => file[(file.IndexOf('=') + 1)..]);
}
