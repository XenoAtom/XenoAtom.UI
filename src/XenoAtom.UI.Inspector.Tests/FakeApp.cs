// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;
using Recording = XenoAtom.UI.Inspector.Model.Recording;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>Answers like a <see cref="RecordedApp"/>, and a test says when an answer comes, or another one.</summary>
public class FakeApp : DispatchProxy
{
    private static readonly MethodInfo s_wait = typeof(FakeApp).GetMethod(nameof(WaitAsync), BindingFlags.NonPublic | BindingFlags.Static)!;
    private readonly Dictionary<string, Task> _gates = [];
    private IInspectedApp _target = null!;

    /// <summary>Gets or sets what answers in the place of the recording, or gets <see langword="null"/> for a call that the recording answers.</summary>
    public Func<string, object?[], object?>? Answer { get; set; }

    internal RunningApp Info { get; private set; } = null!;

    internal static (FakeApp Fake, IInspectedApp App) Create(string name, Recording? recording = null)
    {
        var app = Create<IInspectedApp, FakeApp>();
        var fake = (FakeApp)app;
        fake.Info = new RunningApp(name, name, 1, default, "", $"/apps/{name}");
        fake.Use(recording ?? Frames.CreateRecording());
        return (fake, app);
    }

    /// <summary>Answers from another recording from now on.</summary>
    internal void Use(Recording recording) => _target = new RecordedApp(recording with { App = Info.Name });

    /// <summary>Holds the answers of a method. The call itself has ended then, so a cancellation comes too late for it.</summary>
    /// <returns>What lets them go. The calls after <see cref="TaskCompletionSource"/> is made with another gate wait for that one.</returns>
    public TaskCompletionSource Hold(string method)
    {
        var gate = new TaskCompletionSource();
        _gates[method] = gate.Task;
        return gate;
    }

    /// <summary>Lets the next calls through. Those that wait still wait.</summary>
    public void Pass(string method) => _gates.Remove(method);

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var result = Answer?.Invoke(targetMethod!.Name, args!) ?? targetMethod!.Invoke(_target, BindingFlags.DoNotWrapExceptions, binder: null, args, culture: null);
        return _gates.TryGetValue(targetMethod.Name, out var gate) ? s_wait.MakeGenericMethod(targetMethod.ReturnType.GenericTypeArguments).Invoke(null, [gate, result]) : result;
    }

    private static async Task<T> WaitAsync<T>(Task gate, Task<T> result)
    {
        await gate;
        return await result;
    }
}
