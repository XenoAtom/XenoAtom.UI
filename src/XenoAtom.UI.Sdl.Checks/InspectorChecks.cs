// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Inspector.Views;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A person looks with the inspector at an app in another process, while an agent drives the same app.</summary>
internal static class InspectorChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("inspector", LooksAtAnotherProcess)];

    private static void LooksAtAnotherProcess(CheckOptions options)
    {
        // Other apps can run on this computer.
        var before = RunningApp.Find(RunningApp.DefaultFolder).Select(static app => app.Instance).ToHashSet();
        using var app = RemoteApplication.Start(typeof(InspectorChecks).Assembly.Location, options.IsSoftware ? [RemoteChecks.AppArgument, "software"] : [RemoteChecks.AppArgument]);
        var info = RunningApp.Find(RunningApp.DefaultFolder).First(other => !before.Contains(other.Instance));
        InspectorWindow inspector = null!;
        CheckRun.Start(options, () =>
        {
            inspector = new InspectorWindow(new LocalAppSource(RunningApp.DefaultFolder), info.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));

            // The whole window has to be on the screen of check-wayland-user.sh to be compared with it.
            inspector.Window.Height = 640;
            return inspector.Window;
        }, async (run, window) =>
        {
            if (!run.User.CanActivate)
            {
                throw new CheckSkippedException("Nobody plays the user here.");
            }

            var session = inspector.Session;
            window.Activate();
            await run.Until(() => window.IsActive);
            await run.Until(() => session.Link == LinkState.Connected && HasNode(window, Role.TreeItem, "Window Remote"));

            Click(run, window, Role.SearchBox, "Find a node");
            await run.Until(() => inspector.Tree.Search.IsFocused);
            foreach (var key in new[] { Key.H, Key.O, Key.S, Key.T, Key.Enter })
            {
                run.User.Type(key);
            }

            await run.Until(() => session.Details?.Node.Type == "TextBox");
            await run.UntilFirstDrawn(() => HasNode(window, Role.TextBox, "Text"));
            await run.ShowsItsScene(window);

            // The agent changes a value, and the person sees it.
            await Task.Run(() => app.Find(Role.TextBox, "Host").Fill("melody"));
            await run.Until(() => session.Details!.Properties.First(static property => property.Name == "Text").Value == "melody");

            // The person changes it, and the agent sees it.
            Click(run, window, Role.TextBox, "Text");
            await run.Until(() => Find(window, Role.TextBox, "Text")!.Value.States.HasFlag(SemanticStates.Focused));
            run.User.Type(Key.End);
            run.User.Type(Key.S);
            run.User.Type(Key.Enter);
            await Task.Run(() => app.WaitUntil(() => app.Find(Role.TextBox, "Host").Value == "melodys"));

            Click(run, window, Role.Tab, "Picture");
            await run.UntilFirstDrawn(() => session.Picture is not null);
            await run.ShowsItsScene(window);

            // The time line has what the app does from now on, with its cause.
            Click(run, window, Role.RadioButton, "Time line");
            await Task.Run(() => app.Find(Role.TextBox, "Host").Fill("choir"));
            await run.Until(() => session.Frames?.Frames.Any(static frame => frame.Work is not null) == true);
            inspector.TimeLine.Select(session.Frames!.Frames.Last(static frame => frame.Work is not null).Key);
            await run.UntilFirstDrawn(() => session.Causes is { Changes.Count: > 0, Groups.Count: > 0 });
            await run.ShowsItsScene(window);
            Click(run, window, Role.RadioButton, "Tree");
            await run.UntilFirstDrawn(() => HasNode(window, Role.TreeItem, "TextBox"));

            // The app ends, and what it was stays. Its button needs no pointer, because the inspector can cover the window.
            await Task.Run(() => app.Find(Role.Button, "Leave").Press());
            await run.Until(() => session.Link == LinkState.Ended && HasNode(window, Role.Button, "Connect again"));
            CheckRun.IsTrue(HasNode(window, Role.TreeItem, "TextBox"));
            await run.ShowsItsScene(window);
        });
    }

    private static void Click(CheckRun run, Window window, Role role, string name)
    {
        var bounds = (Find(window, role, name) ?? throw new CheckFailedException($"There is no {role} {name}.")).Bounds;
        run.User.Click(window, new PointF64((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2));
    }

    private static bool HasNode(Window window, Role role, string name) => Find(window, role, name) is not null;

    private static UINode? Find(Window window, Role role, string name)
        => AppInspector.Get(window.Application!).Capture(new SnapshotOptions()).Nodes.Cast<UINode?>().FirstOrDefault(node => node!.Value.Role == role && node.Value.Name?.StartsWith(name, StringComparison.Ordinal) == true);
}
