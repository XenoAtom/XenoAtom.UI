// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Sources;
using Settings.Words;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace Settings.Tests;

/// <summary>A session with a machine in memory, on the UI thread of an app whose clock stands still.</summary>
internal sealed class Bench : IDisposable
{
    public const string Group = "test.all";

    public Bench(string schema)
    {
        App = new TestApplication(() =>
        {
            Machine = new PracticeSettings(Application.Current.TimeProvider, null, schema);
            Session = new SettingsSession(Machine, SettingsWords.English, Application.Current.TimeProvider);
            return new Window("Bench") { Width = 200, Height = 100, Content = new TextBlock(() => $"{Session.Groups.Count}") };
        });
        App.Run(() => _ = Session.LoadAsync());
        App.WaitUntil(() => Session.Groups is [{ IsReady: true }]);
    }

    public TestApplication App { get; }

    public PracticeSettings Machine { get; private set; } = null!;

    public SettingsSession Session { get; private set; } = null!;

    public GroupEditor Editor => Session.Groups[0];

    public ValueSetting Value(string path) => (ValueSetting)Editor.Find(path)!;

    /// <summary>Writes a value as a person does who then leaves the field.</summary>
    public void Edit(string path, string json) => App.Run(() =>
    {
        Value(path).Edit(json);
        Editor.Commit();
    });

    /// <summary>Saves and waits for the end.</summary>
    public void Save() => Finish(() => Editor.SaveAsync());

    /// <summary>Runs something and waits for its end.</summary>
    public void Finish(Func<Task> action)
    {
        Task? task = null;
        App.Run(() => task = action());
        App.WaitUntil(() => task!.IsCompleted);
        task!.GetAwaiter().GetResult();
    }

    /// <summary>Starts something that needs time.</summary>
    public Task Start(Func<Task> action)
    {
        Task? task = null;
        App.Run(() => task = action());
        return task!;
    }

    /// <summary>Lets time pass until something has ended.</summary>
    public void PassTime(Task task)
    {
        PassTime(() => task.IsCompleted);
        task.GetAwaiter().GetResult();
    }

    /// <summary>Lets time pass until something is true. The answers of the machine come on other threads.</summary>
    public void PassTime(Func<bool> condition)
    {
        var end = Environment.TickCount64 + 5000;
        while (!condition())
        {
            Assert.IsLessThan(end, Environment.TickCount64, "It did not end.");
            App.Advance(TimeSpan.FromSeconds(.25));
            Thread.Sleep(1);
        }
    }

    /// <summary>Waits until the machine has nothing new to say.</summary>
    public void Settle() => App.WaitUntil(() => !Editor.IsSaving && Editor.State!.View == Machine.GetView(Group));

    public string? Saved(string path) => Machine.GetValue(Group, path);

    public void Dispose()
    {
        App.Run(Session.Dispose);
        App.Dispose();
    }
}

/// <summary>A field for a password without a view.</summary>
internal sealed class TestSecret : ISecretInput
{
    private readonly State<string> _text = new("");

    public string Text
    {
        get => _text.Value;
        set => _text.Value = value;
    }

    public List<Secret> Copies { get; } = [];

    public int Length => Text.Length;

    public Secret Copy()
    {
        var copy = new Secret(Text);
        Copies.Add(copy);
        return copy;
    }

    public void Clear() => Text = "";
}
