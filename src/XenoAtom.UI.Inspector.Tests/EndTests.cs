// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>An app closes its last window a moment before its connection ends.</summary>
[TestClass]
public class EndTests
{
    [TestMethod]
    public void AnAppWithoutItsLastWindow_KeepsItsLastState()
    {
        var recording = Frames.CreateRecording();
        var ending = DispatchProxy.Create<IInspectedApp, EndingApp>();
        ((EndingApp)ending).Target = new RecordedApp(recording);
        using var test = new TestApplication(static () => new Window("Test"));
        using var source = new OneApp(ending);
        InspectorSession session = null!;
        test.Run(() =>
        {
            session = new InspectorSession(source, test.Application);
            _ = session.ConnectAsync(source.Find()[0]);
        });
        WaitUntil(static session => session.Tree.Roots.Count == 1 && !session.IsShowing);
        test.Run(() => session.Select("1"));
        WaitUntil(static session => session.Details is not null);

        ((EndingApp)ending).Target = new RecordedApp(recording with { Nodes = [], Windows = [] });
        ((EndingApp)ending).Trees = 0;
        test.Run(() =>
        {
            session.Place = InspectorPlace.TimeLine;
            session.Place = InspectorPlace.Tree;
        });
        WaitUntil(_ => ((EndingApp)ending).Trees >= 2);
        test.Turn();
        WaitUntil(static session => session.Tree.Roots.Count == 1 && session.Details is not null);
        test.Run(session.Dispose);

        void WaitUntil(Func<InspectorSession, bool> condition) => test.WaitUntil(() => condition(session));
    }

    /// <summary>Counts the looks at the tree, and can answer as another app from now on.</summary>
    public class EndingApp : DispatchProxy
    {
        public volatile IInspectedApp Target = null!;

        public int Trees;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod!.Name == nameof(IInspectedApp.GetTreeAsync))
            {
                Trees++;
            }

            return targetMethod.Invoke(Target, BindingFlags.DoNotWrapExceptions, binder: null, args, culture: null);
        }
    }

    private sealed class OneApp(IInspectedApp app) : IAppSource
    {
        private readonly RunningApp _app = new("1", "Shop", 1, default, "");

        public event Action? Changed
        {
            add { }
            remove { }
        }

        public IReadOnlyList<RunningApp> Find() => [_app];

        public Task<AppLink> ConnectAsync(RunningApp info, CancellationToken cancellationToken) => Task.FromResult(new AppLink(app, CancellationToken.None, new RecordedApp(Frames.CreateRecording())));

        public void Dispose()
        {
        }
    }
}
