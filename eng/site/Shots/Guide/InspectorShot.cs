// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using XenoAtom.JsonRpc;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Inspector.Views;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>A picture of the inspector while it shows the app of the page "A small app, step by step".</summary>
internal sealed class InspectorShot : Shot
{
    public InspectorShot(string name) : base(name)
    {
        Size = new SizeF64(1240, 760);
        Scale = 2;
        Options = Desktop with { Scale = 2 }; // It asks for the picture of the app in the scale of its own window
    }

    /// <inheritdoc/>
    public override TestApplication Open(ShotLook look)
    {
        InspectorWindow inspector = null!;
        var app = new TestApplication(() =>
        {
            Application.Current.Use(look.Theme);
            inspector = new InspectorWindow(new WatchedApp(look.Theme));
            (inspector.Window.Width, inspector.Window.Height) = (Size.Width, Size.Height);
            return inspector.Window;
        }, Options);
        try
        {
            app.Activate();
            var session = inspector.Session;
            WaitUntil(app, () => session.Link == LinkState.Connected && session.Tree.Roots.Count > 0 && session.State is not null && !session.IsShowing);
            foreach (var (parent, child) in new[] { ("EdgeLayout", "VStack"), ("VStack", "ProgressBar") })
            {
                if (FindRow(app, child) is null)
                {
                    FindRow(app, parent)!.Expand();
                    WaitUntil(app, () => FindRow(app, child) is not null, isOfApp: false);
                }
            }

            app.FinishMotion();
            FindRow(app, "ProgressBar")!.Click();
            WaitUntil(app, () => session.Selected is { } node && session.Details?.Node.Node == node);
            WaitUntil(app, () => session.Picture is not null);
            app.LeavePointer();
            app.FinishMotion();
            return app;
        }
        catch
        {
            app.Dispose();
            throw;
        }
    }

    private static TestNode? FindRow(TestApplication app, string start) => app.FindAll(Role.TreeItem).FirstOrDefault(row => row.Name?.StartsWith(start, StringComparison.Ordinal) == true);

    // What comes over the connection comes from another thread, so only looking again helps.
    private static void WaitUntil(TestApplication app, Func<bool> condition, bool isOfApp = true, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string? what = null)
    {
        var end = Environment.TickCount64 + 5_000;
        while (!IsTrue())
        {
            if (Environment.TickCount64 > end)
            {
                throw new TimeoutException($"{what} The inspector does not show the app. Its tree has {string.Join(", ", app.FindAll(Role.TreeItem).Select(static row => row.Name))}.");
            }

            app.Advance(TimeSpan.FromMilliseconds(16));
            Thread.Sleep(1);
        }

        bool IsTrue()
        {
            if (!isOfApp)
            {
                return condition();
            }

            var isTrue = false;
            app.Run(() => isTrue = condition());
            return isTrue;
        }
    }

    /// <summary>The app that is watched. It has a thread of its own, as one in another process has.</summary>
    private sealed class WatchedApp : IAppSource
    {
        private readonly BlockingCollection<Action<TestApplication>> _work = [];
        private readonly RunningApp _app = new("packing", "Packing", 4711, default, "none", "/apps/Packing");

        public WatchedApp(Theme theme) => new Thread(() =>
        {
            using var app = new TestApplication(() =>
            {
                Application.Current.Use(theme);
                return Packing.MainWindow.Create(new("Passport", "Train tickets", "Rain jacket", "Hiking boots", "Phone charger", "Sunscreen"));
            }, Desktop);
            app.Find(Role.CheckBox, "Passport").Click();
            app.Find(Role.CheckBox, "Rain jacket").Click();
            app.LeavePointer();
            while (!_work.IsCompleted)
            {
                if (_work.TryTake(out var action, 1))
                {
                    action(app);
                }

                app.Turn();
            }
        }) { IsBackground = true, Name = "UI of the watched app" }.Start();

        // The same app runs all the time.
        public event Action? Changed { add { } remove { } }

        public IReadOnlyList<RunningApp> Find() => [_app];

        public Task<AppLink> ConnectAsync(RunningApp app, CancellationToken cancellationToken)
        {
            var link = new TaskCompletionSource<AppLink>(TaskCreationOptions.RunContinuationsAsynchronously);
            _work.Add(watched =>
            {
                var (one, two) = JsonRpcMemoryTransport.CreatePair();
                McpEndpoint.Serve(watched.Application, one, new McpEndpointOptions());
                var connection = new JsonRpcConnection(two);
                connection.Start();
                link.SetResult(new AppLink(connection.GetClient<IInspectedApp>(), connection.Closed, connection));
            }, cancellationToken);
            return link.Task;
        }

        public void Dispose() => _work.CompleteAdding();
    }
}
