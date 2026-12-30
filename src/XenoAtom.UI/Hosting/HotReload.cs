// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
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

    // The commands that the function for the first window has added to each application. It adds them again.
    private static readonly ConditionalWeakTable<Application, HashSet<Command>> s_commands = [];

    /// <summary>Looks after an application until it ends.</summary>
    public static void Watch(Application application)
    {
        lock (s_lock)
        {
            s_applications.Add(application);
        }

        // Nobody else can have added one yet.
        s_commands.AddOrUpdate(application, [.. GetCommands(application)]);

        application.Ended += () =>
        {
            lock (s_lock)
            {
                s_applications.Remove(application);
            }
        };
    }

    /// <summary>Runs the function that creates the first window. What it has added to the commands of the application the time before goes first.</summary>
    private static Window Create(Application application, HashSet<Command> added)
    {
        foreach (var command in added)
        {
            application.Commands.Remove(command);
        }

        var kept = GetCommands(application);
        var window = application.Loop.Create() ?? throw new InvalidOperationException("The application has created no window.");
        added.Clear();
        added.UnionWith(GetCommands(application).Except(kept));
        return window;
    }

    private static Command[] GetCommands(Application application) => application.OwnCommands is CommandCollection commands ? [.. commands] : [];

    private static void Restore(Application application, Command[] before)
    {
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
        if (loop.FirstWindow is not { Application: not null } old)
        {
            // The user has closed it, and another window keeps the application.
            return false;
        }

        var added = s_commands.GetOrCreateValue(application);
        var (commands, addedBefore) = (GetCommands(application), added.ToArray());
        try
        {
            var window = Create(application, added);
            if (ReferenceEquals(window, old))
            {
                return false;
            }

            application.Replace(old, window);
            loop.FirstWindow = window;
        }
        catch (Exception exception)
        {
            Restore(application, commands);
            added.Clear();
            added.UnionWith(addedBefore);
            Report("The window stays as it was, because the new one has failed.", exception);
            return false;
        }

        var next = loop.FirstWindow;
        Go(static (application, old, next) => MoveOverlay(application, old, next));
        Go(static (_, old, next) => MoveFocus(old, next));

        // The user can have scrolled a moment ago.
        Go(static (_, old, next) => next.Motions.Main.Hear(old));
        Go(static (_, old, _) => old.Leave());
        Go(static (_, old, next) => HandOver(old, next));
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

    private static void MoveFocus(Window old, Window next)
    {
        if (old.FocusedVisual is { } focused && FindSame(focused, next) is { } same)
        {
            next.SetFocus(same);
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
        if (old is Window)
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
            if (child.GetType() == old.GetType() && index-- == 0)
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

    /// <summary>Who changes the code looks at the console of <c>dotnet watch</c>.</summary>
    private static void Report(string message, Exception exception) => Console.Error.WriteLine($"XenoAtom.UI: hot reload. {message} {exception}");
}
