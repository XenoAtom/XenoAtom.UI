// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A command waits for each kind of function that can take a while, however the app writes it.</summary>
[TestClass]
public sealed class CommandOverloadTests
{
    private readonly TaskCompletionSource _end = new();
    private int _count;

    [TestMethod]
    public void EachFunctionThatTakesAWhile_IsWaitedFor()
    {
        using var app = TestApplication.Show(new TextBlock("Commands"));
        Command[] commands =
        [
            new("A function with a ValueTask", SaveValueAsync),
            new("A lambda with a ValueTask", () => SaveValueAsync()),
            new("A lambda with a ValueTask and the context", context => SaveForAsync(context)),
            new("A function with a ValueTask and the context", SaveForAsync),
            new("A function with a Task", SaveAsync),
            new("A lambda with a Task", () => SaveAsync()),
            new("An async lambda", async () => await SaveAsync()),
            new("An async lambda with the context", async _ => await SaveAsync()),
            new MenuItem("An item with a ValueTask", () => SaveValueAsync()).Command!,
            new MenuItem("An item with a Task", () => SaveAsync()).Command!,
            new MenuItem("An item with an async lambda", async () => await SaveAsync()).Command!,
        ];
        app.Run(() =>
        {
            foreach (var command in commands)
            {
                Assert.IsTrue(command.Execute(), command.Text);
                Assert.IsTrue(command.IsRunning, command.Text);
                Assert.IsFalse(command.Execute(), command.Text);
            }
        });
        Assert.AreEqual(commands.Length, _count);
        _end.SetResult();
        app.WaitUntil(() => commands.All(static command => !command.IsRunning));
    }

    [TestMethod]
    public void EachFunctionThatEndsAtOnce_IsAnAction()
    {
        Command[] commands = [new("A function", Count), new("A lambda", () => Count()), new("A lambda with a value", () => _count++), new("With the context", _ => Count()), new MenuItem("An item", Count).Command!];
        foreach (var command in commands)
        {
            Assert.IsTrue(command.Execute(), command.Text);
            Assert.IsFalse(command.IsRunning, command.Text);
        }

        Assert.AreEqual(commands.Length, _count);
    }

    private void Count() => _count++;

    private async Task SaveAsync()
    {
        _count++;
        await _end.Task;
    }

    private async ValueTask SaveValueAsync() => await SaveAsync();

    private async ValueTask SaveForAsync(CommandContext context) => await SaveAsync();
}
