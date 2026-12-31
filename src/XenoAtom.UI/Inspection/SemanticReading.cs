// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// The way of the semantic tree of one window to the window thread, for the bridge to a screen reader. The UI thread makes the updates, and never waits for who reads
/// them.
/// </summary>
internal sealed class SemanticReading : IDisposable
{
    private readonly WindowView _view;
    private readonly UILoop _ui;
    private readonly WindowLoop _windows;
    private readonly Action<SemanticUpdate> _reader;

    // Only the UI thread uses it.
    private IDisposable? _listening;
    private volatile bool _hasEnded;

    public SemanticReading(WindowView view, UILoop ui, WindowLoop windows, Action<SemanticUpdate> reader)
    {
        (_view, _ui, _windows, _reader) = (view, ui, windows, reader);
        Post(Start);
    }

    /// <summary>Does the first of some actions that a visual has now.</summary>
    public static void Perform(Application application, NodeRef target, SemanticActions actions, string? value, in ActionOrigin origin)
    {
        var inspector = AppInspector.Get(application);
        if (inspector.GetVisual(target) is not { } visual)
        {
            return;
        }

        var action = FindFirst(SnapshotBuilder.Describe(visual).Actions & actions);
        if (action != SemanticActions.None && (action is SemanticActions.SetValue or SemanticActions.GoToItem) == (value is not null))
        {
            inspector.Perform(target, action, value, origin);
        }
    }

    /// <summary>Gives a visual another number.</summary>
    public static void SetNumber(Application application, NodeRef target, double value, in ActionOrigin origin)
    {
        var inspector = AppInspector.Get(application);
        if (inspector.GetVisual(target) is { } visual && (SnapshotBuilder.Describe(visual).Actions & SemanticActions.SetValue) != 0)
        {
            inspector.Perform(target, new SemanticRequest(SemanticActions.SetValue, value.ToString(CultureInfo.InvariantCulture), origin) { Number = value });
        }
    }

    /// <summary>Selects a part of the text of a field or an editor.</summary>
    public static void SelectText(Application application, NodeRef target, SemanticSelection selection)
    {
        if (AppInspector.Get(application).GetVisual(target) is { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } visual and ISelectsText text && visual.SystemWindow!.CanUse(visual))
        {
            visual.MarkUsed();
            text.Select(selection);
        }
    }

    public void Dispose()
    {
        _hasEnded = true;
        Post(Stop);
    }

    /// <summary>Finds the one that a click means, and otherwise the first one. A click on a row of a list selects it, and only a double click opens it.</summary>
    private static SemanticActions FindFirst(SemanticActions actions)
    {
        foreach (var action in (ReadOnlySpan<SemanticActions>)[SemanticActions.Select, SemanticActions.Press, SemanticActions.Toggle, SemanticActions.Expand, SemanticActions.Collapse, SemanticActions.Focus])
        {
            if ((actions & action) != 0)
            {
                return action;
            }
        }

        return actions & (SemanticActions)(-(int)actions);
    }

    private void Start()
    {
        if (!_hasEnded && _listening is null)
        {
            _listening = AppInspector.Get(_ui.Application!).Semantics.ListenTo(_view, Tell);
        }
    }

    private void Stop()
    {
        _listening?.Dispose();
        _listening = null;
    }

    private void Tell(SemanticUpdate update) => _windows.Post(() =>
    {
        if (_hasEnded)
        {
            return;
        }

        try
        {
            _reader(update);
        }
        catch (Exception exception)
        {
            // The window thread belongs to all windows, and the app goes on without a screen reader here.
            Dispose();
            Post(() => _ui.Application!.ReportPart(exception, "The connection with the screen readers"));
        }
    });

    /// <summary>Runs something on the UI thread, unless the application has ended. A screen reader can still ask while it ends.</summary>
    private void Post(Action action) => _view.PostToApplication(action);
}
