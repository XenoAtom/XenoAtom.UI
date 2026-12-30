// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Model;
using SystemApp.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace SystemApp.Tests;

/// <summary>The app with processes, which have no order of their own. What they need is known only from the second snapshot on.</summary>
[TestClass]
public class ProcessTests
{
    [TestMethod]
    public void TheFirstLoads_GiveTheOrder_AlsoBelowThePointer()
    {
        var source = new Processes();
        using var app = new TestApplication(() => SystemWindow.Create(source));
        app.Activate();
        app.WaitUntil(() => source.Reads == 1);
        app.FinishMotion();
        Assert.AreEqual("a b c d", GetOrder());
        app.FindAll(Role.Row)[1].Hover();
        Read();
        Assert.AreEqual("d c b a", GetOrder());

        // From now on nothing moves below the pointer.
        source.Loads = [9, 1, 2, 3];
        Read();
        Assert.AreEqual("d c b a", GetOrder());
        app.LeavePointer();
        Read();
        Assert.AreEqual("a d c b", GetOrder());

        void Read()
        {
            var reads = source.Reads;
            app.Advance(source.Interval);
            app.WaitUntil(() => source.Reads > reads);
            app.FinishMotion();
        }

        string GetOrder() => string.Join(" ", app.FindAll(Role.Row, static row => row.Name is not null).Select(static row => row.Name!.Split(',')[0]));
    }

    [TestMethod]
    public void AnActionWithoutAnAnswer_EndsWithTheWindow()
    {
        var source = new Processes { Answer = static async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return ActionResult.Done;
        } };
        using var app = new TestApplication(() => SystemWindow.Create(source));
        app.Activate();
        app.WaitUntil(() => source.Reads == 1);
        app.FinishMotion();
        app.Find(Role.Row, static row => row.Name?.StartsWith("a,", StringComparison.Ordinal) == true).Click();
        app.PressKey(Key.E, KeyModifiers.Control);
        app.Find(Role.Button, "End it").Click();
        app.FinishMotion();
        Assert.AreEqual(1, source.Actions);
        var failures = new List<Exception>();
        app.Application.Failed += failures.Add;
        app.RequestClose();
        app.Turn();
        Assert.IsEmpty(failures);
        Assert.IsFalse(app.IsRunning);
    }

    /// <summary>The names say what the computer has, also before the first snapshot and in the menus.</summary>
    [TestMethod]
    public void Processes_AreNotCalledServices()
    {
        using var app = new TestApplication(() => SystemWindow.Create(new Processes()));
        app.Activate();
        app.FinishMotion();
        Assert.DoesNotContain("Services", app.GetTree());
        app.Find(Role.MenuItem, "View").Click();
        app.Find(Role.MenuItem, "Processes").Click();
    }

    private sealed class Processes : ISystemSource
    {
        private static readonly DateTimeOffset s_start = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

        public string Name => "Elm";

        public bool HasServices => false;

        public TimeSpan Interval => TimeSpan.FromSeconds(1);

        public int Reads { get; private set; }

        public int Actions { get; private set; }

        public Func<CancellationToken, Task<ActionResult>> Answer { get; init; } = static _ => Task.FromResult(ActionResult.Refused);

        public double[] Loads { get; set; } = [1, 2, 3, 4];

        public ValueTask<SystemSnapshot> ReadAsync(CancellationToken cancellationToken = default)
        {
            var isFirst = Reads++ == 0;
            return new(new SystemSnapshot
            {
                Load = isFirst ? double.NaN : Loads.Sum(),
                Entries =
                [
                    .. Loads.Select((load, i) =>
                    {
                        var run = new RunKey(100 + i, s_start);
                        return new EntrySample(new EntryKey(null, run), $"{(char)('a' + i)}") { Run = run, Load = isFirst ? double.NaN : load, Memory = 1 << 20, Actions = EntryActions.Stop };
                    }),
                ],
            });
        }

        public ValueTask<ActionResult> ActAsync(EntryKey key, RunKey? run, EntryActions action, CancellationToken cancellationToken = default)
        {
            Actions++;
            return new(Answer(cancellationToken));
        }
    }
}
