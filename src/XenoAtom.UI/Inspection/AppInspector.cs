// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Looks into a running app: what is there, and what can be done with it. Tests, agents and screen readers use it, so they all see the same.
/// </summary>
/// <remarks>
/// All methods belong to the UI thread. What they return is a value that another thread can read. An app that never calls <see cref="Get"/> has nothing
/// of it.
/// </remarks>
public sealed class AppInspector
{
    private readonly Application _application;

    private AppInspector(Application application) => _application = application;

    /// <summary>
    /// Called on the UI thread after each turn in which something ran: an event, code that was posted, a frame. So something can have changed, also when
    /// nothing was drawn. While the app rests, it is not called.
    /// </summary>
    public event Action TurnEnded
    {
        add
        {
            _application.Dispatcher.VerifyAccess();
            _application.TurnEnded += value;
        }

        remove
        {
            // Who listens can also leave after the end of the application.
            _application.Loop.Dispatcher?.VerifyAccess();
            _application.TurnEnded -= value;
        }
    }

    /// <summary>Gets the inspector of an application. There is one for each.</summary>
    /// <param name="application">The application.</param>
    /// <returns>The inspector.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="application"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the application has ended.</exception>
    public static AppInspector Get(Application application)
    {
        ArgumentNullException.ThrowIfNull(application);
        application.Dispatcher.VerifyAccess();
        return (AppInspector)(application.Inspector ??= new AppInspector(application));
    }

    /// <summary>Gets the value by which the outside knows a visual.</summary>
    /// <param name="visual">The visual.</param>
    /// <returns>The value, or none when the visual is not in a window of this application.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public NodeRef GetNode(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        _application.Dispatcher.VerifyAccess();
        return ReferenceEquals(visual.Window?.Application, _application) ? visual.GetNodeRef() : default;
    }

    /// <summary>Finds a visual.</summary>
    /// <param name="target">The value from a snapshot or from <see cref="GetNode"/>.</param>
    /// <returns>The visual, or <see langword="null"/> when it has left its window since.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public Visual? GetVisual(NodeRef target)
    {
        _application.Dispatcher.VerifyAccess();
        foreach (var window in _application.Windows)
        {
            if (window.FindVisual(target) is { } visual)
            {
                return visual;
            }
        }

        return null;
    }

    /// <summary>Describes what is there now.</summary>
    /// <param name="options">Which tree, from where, and how much of it.</param>
    /// <returns>The description. It has no nodes when <see cref="SnapshotOptions.Target"/> has left its window.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public UISnapshot Capture(in SnapshotOptions options)
    {
        if (options.Target.IsNone)
        {
            _application.Dispatcher.VerifyAccess();
            return SnapshotBuilder.Create([.. _application.Windows], options);
        }

        return SnapshotBuilder.Create(GetVisual(options.Target) is { } visual ? [visual] : [], options);
    }

    /// <summary>Does something with a visual, without a pointer and without a key.</summary>
    /// <param name="target">The visual.</param>
    /// <param name="action">One of its <see cref="UINode.Actions"/>.</param>
    /// <param name="origin">Who asks.</param>
    /// <returns>Whether it was done. It is not when the visual has left its window, cannot be used now, or refuses.</returns>
    /// <exception cref="ArgumentException">The visual does not have this action, or the action needs a value.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Perform(NodeRef target, SemanticActions action, in ActionOrigin origin) => Perform(target, action, value: null, origin);

    /// <summary>Does something with a visual, without a pointer and without a key.</summary>
    /// <param name="target">The visual.</param>
    /// <param name="action">One of its <see cref="UINode.Actions"/>.</param>
    /// <param name="value">The value for <see cref="SemanticActions.SetValue"/>, otherwise <see langword="null"/>.</param>
    /// <param name="origin">Who asks.</param>
    /// <returns>Whether it was done. It is not when the visual has left its window, cannot be used now, or refuses, for example because of the value.</returns>
    /// <exception cref="ArgumentException">The visual does not have this action, or the value is missing or not expected.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Perform(NodeRef target, SemanticActions action, string? value, in ActionOrigin origin)
    {
        if (action == SemanticActions.None || (action & (action - 1)) != 0)
        {
            throw new ArgumentException($"{action} is not one action.", nameof(action));
        }

        if ((action == SemanticActions.SetValue) != (value is not null))
        {
            throw new ArgumentException($"A value belongs to {nameof(SemanticActions.SetValue)}, and to no other action.", nameof(value));
        }

        if (GetVisual(target) is not { } visual)
        {
            return false;
        }

        if ((SnapshotBuilder.Describe(visual).Actions & action) == 0)
        {
            throw new ArgumentException($"{visual} does not have the action {action}.", nameof(action));
        }

        return visual.IsEffectivelyEnabled && visual.IsEffectivelyVisible && visual.OnAction(new SemanticRequest(action, value, origin));
    }
}
