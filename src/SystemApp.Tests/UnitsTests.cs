// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using SystemApp.Model;
using SystemApp.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace SystemApp.Tests;

/// <summary>The numbers beside a unit that does not change.</summary>
[TestClass]
public class UnitsTests
{
    [TestMethod]
    [DataRow(512L << 20, "0.5")]
    [DataRow(1536L << 30, "1536.0")]
    public void TheMemory_IsInGibibytes(long used, string text)
    {
        using var app = new TestApplication(() => SystemWindow.Create(new Computer(used)));
        app.Activate();
        app.PressKey(Key.D1, KeyModifiers.Control);
        app.Advance(TimeSpan.FromSeconds(1));
        app.FinishMotion();
        Assert.Contains($"Meter \"Memory\" = \"{text} of 2048.0 GiB\"", app.GetTree());
    }

    private sealed class Computer(long used) : ISystemSource
    {
        public string Name => "Elm";

        public bool HasServices => false;

        public TimeSpan Interval => TimeSpan.FromSeconds(1);

        public ValueTask<SystemSnapshot> ReadAsync(CancellationToken cancellationToken = default) => new(new SystemSnapshot { MemoryUsed = used, MemoryTotal = 2L << 40, Entries = ImmutableArray<EntrySample>.Empty });

        public ValueTask<ActionResult> ActAsync(EntryKey key, RunKey? run, EntryActions action, CancellationToken cancellationToken = default) => new(ActionResult.Refused);
    }
}
