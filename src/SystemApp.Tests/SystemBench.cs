// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Model;
using SystemApp.Shell;
using SystemApp.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace SystemApp.Tests;

/// <summary>The window of the app with the played machine.</summary>
internal sealed class SystemBench : IDisposable
{
    // The window draws its title, as on each desktop.
    private static readonly TestOptions s_desktop = new() { Features = new TestOptions().Features | PlatformFeatures.WindowParts };

    public SystemBench(SizeF64? size = null, Theme? theme = null, PlatformFeatures without = 0, int more = 34)
    {
        SystemWindow system = null!;
        App = new TestApplication(() =>
        {
            Application.Current.Use(theme ?? Theme.Nocturne);
            Source = new PracticeSource(Application.Current.TimeProvider, more);
            var window = SystemWindow.Create(Source, out system);
            if (size is { } room)
            {
                (window.Width, window.Height) = (room.Width, room.Height);
            }

            return window;
        }, s_desktop with { Features = s_desktop.Features & ~without });
        System = system;
        App.Activate();
        App.WaitUntil(() => Session.Snapshot is not null);
        App.FinishMotion();
    }

    public TestApplication App { get; }

    public PracticeSource Source { get; private set; } = null!;

    public SystemWindow System { get; }

    public SystemSession Session => System.Session;

    public Entry Entry(string name) => Session.Entries.First(entry => entry.Peek().Name == name);

    /// <summary>Gets the row of a service that can be seen.</summary>
    public TestNode Row(string name) => App.FindAll(Role.Row).First(row => row.Name?.StartsWith($"{name},", StringComparison.Ordinal) == true);

    /// <summary>Gets whether the button beside the values can be pressed. It has its key as a hint, and the one in the status bar has none.</summary>
    public bool CanEnd => App.Find(Role.Button, static node => node is { Name: "End…", Help: not null }).IsEnabled;

    /// <summary>Lets some seconds pass, with a snapshot for each.</summary>
    public void Pass(int seconds)
    {
        for (var i = 0; i < seconds; i++)
        {
            App.Advance(TimeSpan.FromSeconds(1));
        }
    }

    public void Dispose() => App.Dispose();
}
