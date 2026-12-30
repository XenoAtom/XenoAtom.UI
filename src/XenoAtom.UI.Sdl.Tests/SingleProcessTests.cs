// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.IO.Pipes;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>The second start of an application, with two objects instead of two processes.</summary>
[TestClass]
public sealed class SingleProcessTests
{
    private const int Timeout = 20_000;

    private string _folder = null!;

    [TestInitialize]
    public void Create() => _folder = Directory.CreateTempSubdirectory("xaui-").FullName;

    [TestCleanup]
    public void Delete() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    [Timeout(Timeout)]
    public void ASecondStart_GivesItsFilesToTheFirst()
    {
        var requests = new List<ActivationRequest>();
        File.WriteAllText(Path.Combine(_folder, "a é.txt"), "");
        using (var first = new SingleProcess())
        {
            Assert.IsFalse(first.GiveAway(_folder, Take));
            for (var i = 0; i < 3; i++)
            {
                using var next = new SingleProcess { Arguments = ["a é.txt", "-x", "gone.txt", "notes://1", ""], Folder = _folder, Token = i == 0 ? null : "token" };
                Assert.IsTrue(next.GiveAway(_folder, Fail));
            }
        }

        Assert.HasCount(3, requests);
        Assert.AreEqual("a é.txt", requests[0].Files.Single().Name);
        CollectionAssert.AreEqual(new[] { "a é.txt", "-x", "gone.txt", "notes://1", "" }, requests[0].Arguments.ToArray());
        Assert.AreEqual(_folder, requests[0].Folder);
        Assert.IsNull(requests[0].Token);
        Assert.AreEqual("token", requests[2].Token);

        // The first one has ended, so the next one is the first.
        using var last = new SingleProcess();
        Assert.IsFalse(last.GiveAway(_folder, Take));

        Task Take(ActivationRequest request, CancellationToken cancellationToken)
        {
            requests.Add(request);
            return Task.CompletedTask;
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void SeveralAtOnce_HaveOneFirst()
    {
        var count = 0;
        var all = Enumerable.Range(0, 6).Select(_ => new SingleProcess { Patience = TimeSpan.FromSeconds(15) }).ToArray();
        try
        {
            var results = new bool[all.Length];
            Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = all.Length }, i => results[i] = all[i].GiveAway(_folder, (_, _) =>
            {
                Interlocked.Increment(ref count);
                return Task.CompletedTask;
            }));
            Assert.AreEqual(1, results.Count(static isGiven => !isGiven));
            Assert.AreEqual(all.Length - 1, count);
        }
        finally
        {
            Array.ForEach(all, static one => one.Dispose());
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void AFirstOneThatIsBusy_DoesNotHoldUpTheUser_AndOpensNothingLater()
    {
        // The window thread draws a long frame, and comes to its requests only after the second start has given up.
        var (count, requests) = (0, new WindowThreadRequests(static () => { }));
        using var first = new SingleProcess { Patience = TimeSpan.FromMilliseconds(100) };
        Assert.IsFalse(first.GiveAway(_folder, (_, cancellationToken) => requests.Ask(() => ++count, cancellationToken)));
        using var second = new SingleProcess { Patience = TimeSpan.FromMilliseconds(100), Grace = TimeSpan.FromSeconds(15) };
        Assert.IsFalse(second.GiveAway(_folder, Fail));
        requests.Run();
        Assert.AreEqual(0, count);
    }

    /// <summary>The time of each start begins when it comes, also when the first process still answers another one.</summary>
    [TestMethod]
    [Timeout(Timeout)]
    public void TwoStartsAtOnce_AreHeardAtOnce()
    {
        var both = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var count = 0;
        using var first = new SingleProcess { Patience = TimeSpan.FromSeconds(10) };
        Assert.IsFalse(first.GiveAway(_folder, async (_, cancellationToken) =>
        {
            if (Interlocked.Increment(ref count) == 2)
            {
                both.SetResult();
            }

            // No answer goes out before both are here.
            await both.Task.WaitAsync(cancellationToken);
        }));
        var starts = Enumerable.Range(0, 2).Select(_ => Task.Factory.StartNew(
            () =>
            {
                using var next = new SingleProcess { Patience = TimeSpan.FromSeconds(10) };
                return next.GiveAway(_folder, Fail);
            },
            TaskCreationOptions.LongRunning)).ToArray();
        Task.WaitAll(starts);
        Assert.IsTrue(Array.TrueForAll(starts, static start => start.Result));
        Assert.AreEqual(2, count);
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void WhatTheFirstOneHasBegun_IsNotOpenedByTheSecond()
    {
        using var first = new SingleProcess { Patience = TimeSpan.FromMilliseconds(100), Grace = TimeSpan.FromSeconds(15) };
        Assert.IsFalse(first.GiveAway(_folder, static async (_, cancellationToken) =>
        {
            // It ends only after its patience.
            var end = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var registration = cancellationToken.Register(end.SetResult);
            await end.Task;
        }));
        using var second = new SingleProcess { Patience = TimeSpan.FromMilliseconds(100), Grace = TimeSpan.FromSeconds(15) };
        Assert.IsTrue(second.GiveAway(_folder, Fail));
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Nonsense_DoesNotEndTheFirst()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("The pipe has another name there.");
        }

        var count = 0;
        using var first = new SingleProcess();
        Assert.IsFalse(first.GiveAway(_folder, (_, _) =>
        {
            count++;
            return Task.CompletedTask;
        }));
        foreach (var bytes in new byte[][] { [], [1, 0, 0, 0, 255, 255, 255, 127], [9, 0, 0, 0, 1, 0, 0, 0, 0], [1, 0, 0, 0, 4, 0, 0, 0, 200, 200, 200, 200] })
        {
            using var client = new NamedPipeClientStream(".", Path.Combine(_folder, "start"), PipeDirection.InOut);
            client.Connect(5000);
            client.Write(bytes);
        }

        using var second = new SingleProcess { Patience = TimeSpan.FromSeconds(15) };
        Assert.IsTrue(second.GiveAway(_folder, Fail));
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void OnWindows_EachApplicationHasAPipeOfItsOwn()
    {
        var pipe = SingleProcess.GetWindowsPipe(@"C:\Users\ada\AppData\Local\com.example.notes\Cache", "start-1");
        Assert.AreNotEqual(pipe, SingleProcess.GetWindowsPipe(@"C:\Users\ada\AppData\Local\com.example.mail\Cache", "start-1"));
        Assert.AreNotEqual(pipe, SingleProcess.GetWindowsPipe(@"C:\Users\bob\AppData\Local\com.example.notes\Cache", "start-1"));
        Assert.AreNotEqual(SingleProcess.GetWindowsPipe(@"C:\a" + new string('x', 194) + @"\Cache", "start-1"), SingleProcess.GetWindowsPipe(@"C:\b" + new string('x', 194) + @"\Cache", "start-1"));
        Assert.IsFalse(pipe.AsSpan().ContainsAny(@"\/:"));
        Assert.IsLessThan(256, SingleProcess.GetWindowsPipe(@"C:\" + new string('a', 400), "start-1").Length);
    }

    [TestMethod]
    public void AnApplicationWithoutAnId_CannotFindTheFirst()
    {
        using var platform = Desktop.Software.WithSingleProcess();
        Assert.ThrowsExactly<InvalidOperationException>(() => platform.GivesStartAway(new ApplicationInfo()));
    }

    private static Task Fail(ActivationRequest request, CancellationToken cancellationToken) => throw new AssertFailedException("It is not the first one.");
}
