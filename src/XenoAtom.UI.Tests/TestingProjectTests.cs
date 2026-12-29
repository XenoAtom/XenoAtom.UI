// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Many apps in one test project: at the same time, one after the other, and gone when they are disposed.</summary>
[TestClass]
public sealed class TestingProjectTests
{
    [TestMethod]
    public void Apps_RunAtTheSameTime()
    {
        // Threads of our own, because the pool can have only one.
        const int count = 8;
        using var barrier = new Barrier(count);
        var failures = new Exception?[count];
        var threads = Enumerable.Range(0, count).Select(index => new Thread(() =>
        {
            try
            {
                for (var round = 0; round < 10; round++)
                {
                    barrier.SignalAndWait(TimeSpan.FromSeconds(10));
                    var clicks = new State<int>(0);
                    using var app = TestApplication.Show(new VStack(new TextBlock(() => $"{index}: {clicks.Value}"), new Button("Go").Click(() => clicks.Value++)));
                    for (var i = 0; i <= index; i++)
                    {
                        app.Find(Role.Button, "Go").Click();
                    }

                    app.ExpectTree($"…\n  Text \"{index}: {index + 1}\"\n  …");
                    Assert.AreEqual(new Size32(960, 640), app.Capture().Size);
                }
            }
            catch (Exception exception)
            {
                failures[index] = exception;
                barrier.RemoveParticipant();
            }
        })).ToArray();
        Array.ForEach(threads, static thread => thread.Start());
        Array.ForEach(threads, static thread => thread.Join());
        Assert.IsNull(failures.FirstOrDefault(static failure => failure is not null)?.ToString());
    }

    [TestMethod]
    public void AClosedWindow_IsCollected()
    {
        using var app = TestApplication.Show("Main");
        var gone = OpenAndClose(app);
        app.ExpectCollected(gone);

        var kept = new Button("Kept");
        var failure = Assert.ThrowsExactly<TestFailedException>(() => app.ExpectCollected(new WeakReference(kept)));
        Assert.Contains("Button", failure.Message);
        GC.KeepAlive(kept);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenAndClose(TestApplication app)
    {
        var second = new Window("Second") { Content = new Button("Go") };
        app.Application.Show(second);
        app.FindWindow("Second").Find(Role.Button).Click();
        app.FindWindow("Second").Find(Role.Button).Capture();
        app.FindWindow("Second").RequestClose();
        return new WeakReference(second);
    }
}
