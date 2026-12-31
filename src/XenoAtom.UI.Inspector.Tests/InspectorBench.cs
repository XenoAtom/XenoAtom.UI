// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Inspector.Views;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>The window of the inspector with some apps. The thread of the test is its UI thread.</summary>
internal sealed class InspectorBench : IDisposable
{
    private static readonly TestOptions s_desktop = new() { Features = new TestOptions().Features | PlatformFeatures.WindowParts };

    private readonly TestSource _source;

    public InspectorBench(params WatchedApp[] apps) : this(new SizeF64(1100, 720), Theme.Nocturne, apps)
    {
    }

    public InspectorBench(SizeF64 size, Theme theme, params WatchedApp[] apps)
    {
        _source = new TestSource { Apps = [.. apps] };
        InspectorWindow inspector = null!;
        App = new TestApplication(() =>
        {
            Application.Current.Use(theme);
            inspector = new InspectorWindow(_source);
            (inspector.Window.Width, inspector.Window.Height) = (size.Width, size.Height);
            return inspector.Window;
        }, s_desktop);
        Inspector = inspector;
        App.Activate();
        WaitUntil(() => Session.Apps.Count == apps.Length);
        if (apps.Length == 1)
        {
            WaitUntil(() => Session.Link == LinkState.Connected && Session.Tree.Roots.Count > 0 && Session.State is not null && !Session.IsShowing);
        }

        App.FinishMotion();
    }

    public TestApplication App { get; }

    public InspectorWindow Inspector { get; }

    public InspectorSession Session => Inspector.Session;

    /// <summary>Sets which apps run now.</summary>
    public void SetApps(params WatchedApp[] apps) => _source.Set(apps);

    /// <summary>Lets other apps run without a word of the system.</summary>
    public void SetAppsSilently(params WatchedApp[] apps) => _source.Apps = apps;

    /// <summary>Gets all connections that the inspector has opened.</summary>
    public IReadOnlyCollection<AppLink> Links => _source.Links;

    public bool IsSourceDisposed => _source.IsDisposed;

    /// <summary>Gets how often somebody has looked for apps.</summary>
    public int Looks => _source.Looks;

    /// <summary>Gets the row of the tree that begins with a text.</summary>
    public TestNode Row(string start) => App.FindAll(Role.TreeItem).First(row => row.Name?.StartsWith(start, StringComparison.Ordinal) == true);

    public bool HasRow(string start) => App.FindAll(Role.TreeItem).Any(row => row.Name?.StartsWith(start, StringComparison.Ordinal) == true);

    /// <summary>Waits until the picture has what the app shows now.</summary>
    public void WaitForPicture(WatchedApp app)
    {
        var scene = app.Do(static test => test.Window.SceneNumber);
        WaitUntil(() => Session.Picture?.Info.Scene >= scene);
    }

    /// <summary>Selects a node, and waits for its details.</summary>
    public void Select(string start)
    {
        Row(start).Click();
        WaitForDetails();
    }

    public void WaitForDetails() => WaitUntil(() => Session.Selected is { } node && Session.Details?.Node.Node == node);

    /// <summary>Waits for something that comes over the connection. Nothing is posted for it to the test, so only looking again helps.</summary>
    public void WaitUntil(Func<bool> condition, [CallerArgumentExpression(nameof(condition))] string? text = null)
    {
        var end = Environment.TickCount64 + 15_000;
        while (!IsTrue(condition))
        {
            Assert.IsLessThan(end, Environment.TickCount64, $"It did not come: {text}. {Session.Link}: {Session.Problem}");
            App.Advance(TimeSpan.FromMilliseconds(16));
            Thread.Sleep(1);
        }

        App.FinishMotion();
    }

    /// <summary>Reads something of the session in the context of the app.</summary>
    public T Read<T>(Func<InspectorSession, T> read)
    {
        T value = default!;
        App.Run(() => value = read(Session));
        return value;
    }

    /// <summary>Lets real time pass, in which nothing should happen.</summary>
    public void RunFor(TimeSpan time)
    {
        var end = Environment.TickCount64 + (long)time.TotalMilliseconds;
        while (Environment.TickCount64 < end)
        {
            App.Turn();
            Thread.Sleep(5);
        }
    }

    public void Dispose() => App.Dispose();

    /// <summary>Looks in the context of the app, in which its values can be read.</summary>
    private bool IsTrue(Func<bool> condition)
    {
        var isTrue = false;
        App.Run(() => isTrue = condition());
        return isTrue;
    }

    private sealed class TestSource : IAppSource
    {
        private int _looks;

        public event Action? Changed;

        public volatile IReadOnlyList<WatchedApp> Apps = [];

        public int Looks => Volatile.Read(ref _looks);

        public ConcurrentQueue<AppLink> Links { get; } = [];

        public bool IsDisposed { get; private set; }

        public IReadOnlyList<RunningApp> Find()
        {
            Interlocked.Increment(ref _looks);
            return [.. Apps.Select(static app => app.Info)];
        }

        public void Set(IReadOnlyList<WatchedApp> apps)
        {
            Apps = apps;
            Changed?.Invoke();
        }

        public async Task<AppLink> ConnectAsync(RunningApp app, CancellationToken cancellationToken)
        {
            var watched = Apps.FirstOrDefault(other => other.Info == app) ?? throw new IOException($"{app.Name} takes no connection.");
            var connection = await Task.Run(watched.Connect, cancellationToken);
            var link = new AppLink(connection.GetClient<IInspectedApp>(), connection.Closed, connection);
            Links.Enqueue(link);
            return link;
        }

        public void Dispose() => IsDisposed = true;
    }
}
