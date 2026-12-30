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

    /// <summary>Waits until the machine has nothing new to say.</summary>
    public void Settle() => App.WaitUntil(() => !Editor.IsSaving && Editor.State!.View == Machine.GetView(Group));

    public string? Saved(string path) => Machine.GetValue(Group, path);

    public void Dispose()
    {
        App.Run(Session.Dispose);
        App.Dispose();
    }
}
