// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

[assembly: MetadataUpdateHandler(typeof(HotReload))]

namespace XenoAtom.UI.Hosting;

/// <summary>
/// Shows new code in an app that runs, with <c>dotnet watch</c> or a debugger: the function that creates the first window runs again, and the new window
/// takes the place of the old one. Only code behind <see cref="MetadataUpdater.IsSupported"/> calls it, so no published app contains it.
/// </summary>
internal static class HotReload
{
    private static readonly Lock s_lock = new();
    private static readonly List<Application> s_applications = [];

    // What the function for the first window has added to each application. It adds it again.
    private static readonly ConditionalWeakTable<Application, Additions> s_additions = [];

    /// <summary>Looks after an application until it ends.</summary>
    public static void Watch(Application application)
    {
        lock (s_lock)
        {
            s_applications.Add(application);
        }

        // Nobody else can have added one yet.
        var additions = new Additions { Listeners = application.Listeners };
        additions.Commands.UnionWith(GetCommands(application));
        s_additions.AddOrUpdate(application, additions);

        application.Ended += () =>
        {
            lock (s_lock)
            {
                s_applications.Remove(application);
            }
        };
    }

    private static Command[] GetCommands(Application application) => application.OwnCommands is CommandCollection commands ? [.. commands] : [];

    private static void Restore(Application application, Command[] before, (Action<ActivationRequest>?, Action<Exception>?) listeners)
    {
        application.Listeners = listeners;
        foreach (var command in GetCommands(application))
        {
            application.Commands.Remove(command);
        }

        foreach (var command in before)
        {
            application.Commands.Add(command);
        }
    }

    /// <summary>The runtime calls it by its name after new code has come, on one of its threads.</summary>
    internal static void UpdateApplication(Type[]? types)
    {
        lock (s_lock)
        {
            foreach (var application in s_applications)
            {
                application.Loop.Post(static application => Reload(application), application);
            }
        }
    }

    /// <summary>Creates the first window again. When this fails, the old one stays as it is.</summary>
    /// <returns>Whether there is a new window.</returns>
    public static bool Reload(Application application)
    {
        var loop = application.Loop;
        if (loop.FirstWindow is not { Application: not null } old || loop.Create is not { } create)
        {
            // The user has closed it, and another window keeps the application.
            return false;
        }

        // The function adds its commands and its listeners again. Those of others, such as a plugin, stay.
        var added = s_additions.GetOrCreateValue(application);
        var (before, listeners) = (GetCommands(application), application.Listeners);
        foreach (var command in added.Commands)
        {
            application.Commands.Remove(command);
        }

        var kept = GetCommands(application);
        var keptListeners = (Opened: Without(listeners.Opened, added.Listeners.Opened), Failed: Without(listeners.Failed, added.Listeners.Failed));
        application.Listeners = keptListeners;
        var start = Window.LastOpening;
        try
        {
            var window = create() ?? throw new InvalidOperationException("The application has created no window.");
            if (ReferenceEquals(window, old))
            {
                Restore(application, before, listeners);
                return false;
            }

            application.Replace(old, window);
            loop.FirstWindow = window;
            added.Commands.Clear();
            added.Commands.UnionWith(GetCommands(application).Except(kept));
            added.Listeners = (Without(application.Listeners.Opened, keptListeners.Opened), Without(application.Listeners.Failed, keptListeners.Failed));
        }
        catch (Exception exception)
        {
            Restore(application, before, listeners);
            foreach (var early in FindEarly(old, start))
            {
                early.Close();
            }

            Report("The window stays as it was, because the new one has failed.", exception);
            return false;
        }

        var next = loop.FirstWindow;
        var (focused, active) = (old.FocusedVisual, old.Inner?.Active);

        // The new one has its view, so code of the app that closes the old one now must not close this.
        old.IsClosing = true;
        Go(static (application, old, next) => MoveOverlay(application, old, next));
        Go((_, old, next) =>
        {
            foreach (var early in FindEarly(old, start))
            {
                InnerWindows.GetOver(next).Show(early);
            }
        });
        Go(static (_, old, next) => MoveWindows(old, next));
        Go((_, old, next) => MoveFocus(old, next, focused, active));

        // The user can have scrolled a moment ago.
        Go(static (_, old, next) => next.Motions.Main.Hear(old));
        Go(static (_, old, _) => old.Leave());
        Go(static (_, old, next) => HandOver(old, next));

        // The new code has opened the same ones.
        Go(static (_, old, _) => WindowArea.CloseIn(old)?.Throw());
        old.IsClosing = false;
        old.EndOpen();
        Go(static (_, old, _) => old.TellClosed());
        if (next.HasToClose)
        {
            Go(static (application, _, next) => application.Remove(next));
        }

        return true;

        // Each step is done, also when code of the app has failed in the one before.
        void Go(Action<Application, Window, Window> step)
        {
            try
            {
                step(application, old, next);
            }
            catch (Exception exception)
            {
                Report("The new window is there, but code of the application has failed while the old one went.", exception);
            }
        }
    }

    /// <summary>Takes away listeners, one for each of the others.</summary>
    private static T? Without<T>(T? all, T? others) where T : Delegate
    {
        foreach (var other in Delegate.EnumerateInvocationList(others))
        {
            all = (T?)Delegate.Remove(all, other);
        }

        return all;
    }

    private static void MoveOverlay(Application application, Window old, Window next)
    {
        if (old.Overlay is StatisticsOverlay overlay)
        {
            // Somebody listens all the time, so the numbers go on.
            var inspector = AppInspector.Get(application);
            using var listening = inspector.Frames.Listen();
            var content = overlay.Content;
            inspector.HideOverlay(old);
            inspector.ShowOverlay(next, content);
        }
    }

    /// <summary>Lets the windows in areas go into the new window. They stay open.</summary>
    private static void MoveWindows(Visual old, Window next)
    {
        if (old is WindowArea area)
        {
            // The new window has no area over its content until it needs one.
            var place = !IsOver(area) ? FindSame(area, next) as WindowArea : area.Borders.Count > 0 ? InnerWindows.GetOver(next) : null;
            place?.TakeWindows(area);
        }

        for (var i = 0; i < old.UntrackedChildren.Length; i++)
        {
            MoveWindows(old.UntrackedChildren[i], next);
        }
    }

    /// <summary>Finds the windows that the function of the app has shown before it has returned the new window. Where the system shows only one, they stand over the old one.</summary>
    /// <param name="old">The old window.</param>
    /// <param name="start">The number of the last window before the function has run.</param>
    private static Window[] FindEarly(Window old, long start)
        => old.Over is WindowArea over ? [.. over.Borders.Select(static border => border.ShownWindow).Where(window => window.OpenedAt > start)] : [];

    private static void MoveFocus(Window old, Window next, Visual? focused, Window? active)
    {
        // What is in a window of an area has come along.
        if (focused is not null && (ReferenceEquals(focused.SystemWindow, next) ? focused : FindSame(focused, next)) is { } same)
        {
            next.SetFocus(same);
        }
        else if (active is not null && (ReferenceEquals(active.SystemWindow, next) ? active : FindSame(active, next)) is Window window)
        {
            window.Activate();
        }

        MoveLastFocused(old, next);
    }

    /// <summary>Lets each group and each pane know its last control.</summary>
    private static void MoveLastFocused(Visual old, Window next)
    {
        if (old.Input?.LastFocused is { } last && FindSame(old, next)?.Input is { LastFocused: null } input)
        {
            input.LastFocused = FindSame(last, next);
        }

        foreach (var child in old.UntrackedChildren)
        {
            MoveLastFocused(child, next);
        }
    }

    /// <summary>Gives each visual that is still there what the user has done with the one before.</summary>
    private static void HandOver(Visual old, Window window)
    {
        FindSame(old, window)?.OnReloaded(old);
        foreach (var child in old.UntrackedChildren)
        {
            HandOver(child, window);
        }
    }

    /// <summary>Finds the visual that has the place of another one: the one with its <see cref="Visual.Id"/>, else the one at the same place in the tree.</summary>
    internal static Visual? FindSame(Visual old, Window window)
    {
        if (old is Window { IsInner: false })
        {
            return window;
        }

        if (old.Id is { } id && FindId(window) is { } named)
        {
            return named;
        }

        if (old.Parent is not { } parent || old is Layer || FindSame(parent, window) is not { } place)
        {
            return null;
        }

        if (old is WindowBorder border)
        {
            return (place as WindowArea)?.FindSame(border);
        }

        if (IsOver(old))
        {
            return window.Over;
        }

        // Only visuals of its type count, so a new text above a button does not matter.
        var index = 0;
        foreach (var child in parent.UntrackedChildren)
        {
            if (ReferenceEquals(child, old))
            {
                break;
            }

            index += child.GetType() == old.GetType() ? 1 : 0;
        }

        foreach (var child in place.UntrackedChildren)
        {
            if (child.GetType() == old.GetType() && !IsOver(child) && index-- == 0)
            {
                // One with a name of its own is another one.
                return child.Id is null || child.Id == old.Id ? child : null;
            }
        }

        return null;

        Visual? FindId(Visual visual)
        {
            if (visual.Id == id && visual.GetType() == old.GetType())
            {
                return visual;
            }

            foreach (var child in visual.UntrackedChildren)
            {
                if (FindId(child) is { } found)
                {
                    return found;
                }
            }

            return null;
        }
    }

    /// <summary>Gets whether a visual is the area for the other windows of the app, which no code of the app has made.</summary>
    private static bool IsOver(Visual visual) => visual.Parent is Window { Over: { } over } && ReferenceEquals(over, visual);

    /// <summary>Who changes the code looks at the console of <c>dotnet watch</c>.</summary>
    private static void Report(string message, Exception exception) => Console.Error.WriteLine($"XenoAtom.UI: hot reload. {message} {exception}");

    private sealed class Additions
    {
        public HashSet<Command> Commands { get; } = [];

        public (Action<ActivationRequest>? Opened, Action<Exception>? Failed) Listeners { get; set; }
    }
}
