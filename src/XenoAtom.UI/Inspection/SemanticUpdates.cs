// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Tells what has changed in the semantic trees of an app, while somebody listens. A bridge to a screen reader and a tool that waits for something use it. It
/// does not look at the whole app after each turn: each visual is described once, and again when a value has changed that its description has read.
/// </summary>
/// <remarks>
/// <code>
/// using var listening = AppInspector.Get(app).Semantics.Listen(update =>
/// {
///     foreach (var node in update.Nodes)
///     {
///         Console.WriteLine(node);
///     }
/// });
/// </code>
/// <para>
/// So <see cref="Visual.Describe"/> reads bindable properties, a <c>State</c> or something that comes from them. A change of a plain field is not heard. While
/// nobody listens, there is nothing of this: no run and no tree.
/// </para>
/// <para>All methods belong to the UI thread. An update is a value that another thread can read.</para>
/// </remarks>
public sealed class SemanticUpdates
{
    private readonly Application _application;
    private readonly List<SemanticWindow> _windows = [];
    private readonly List<SemanticUpdate> _updates = [];
    private Reader[] _readers = [];
    private bool _isTelling;

    internal SemanticUpdates(Application application) => _application = application;

    /// <summary>Gets the number of visuals that are described. Without a reader there is none.</summary>
    internal int RunCount => _windows.Sum(static window => window.RunCount);

    /// <summary>Starts to tell what changes.</summary>
    /// <param name="reader">
    /// Gets the updates on the UI thread, one window at a time: first the whole tree of each window that is open, before this method returns, and after that
    /// what has changed, at the end of each turn in which something has. When it throws, the application hears of the exception, and the next update of
    /// each window is whole again.
    /// </param>
    /// <returns>Dispose it on the UI thread to stop. The last reader ends all runs and frees the trees. Who comes back gets the whole trees again.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the application has ended.</exception>
    public IDisposable Listen(Action<SemanticUpdate> reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return ListenTo(view: null, reader);
    }

    /// <summary>Starts to tell what changes in one window. After hot reload it is the new one in the same place.</summary>
    internal IDisposable ListenTo(WindowView? view, Action<SemanticUpdate> reader)
    {
        _application.Dispatcher.VerifyAccess();
        if (_readers.Length == 0)
        {
            _application.TurnEnded += Tell;
            _application.Leaving += Forget;
            _application.Announced += Announce;
            _application.Ended += Stop;
        }
        else
        {
            // The others hear of what is new until now, and then all know the same.
            try
            {
                Tell();
            }
            catch (Exception exception) when (_application.Report(exception))
            {
                // One that fails does not keep another one out.
            }
        }

        var added = new Reader(this, view, reader);
        _readers = [.. _readers, added];
        try
        {
            using (Run.Untracked())
            {
                foreach (var window in AddWindows())
                {
                    window.Update();
                }
            }

            TellAll(added);
        }
        catch
        {
            added.Dispose();
            throw;
        }

        return added;
    }

    /// <summary>Gets what a visual says.</summary>
    internal Semantics Get(Visual visual)
    {
        foreach (var window in _windows)
        {
            if (ReferenceEquals(window.Window, visual.SystemWindow))
            {
                return window.Get(visual);
            }
        }

        // A label can be in another window.
        return SnapshotBuilder.Describe(visual);
    }

    /// <summary>A tree is not up to date any more, so this turn has to come to its end, or another one when somebody has done this at the end.</summary>
    internal void OnInvalidated()
    {
        if (_isTelling)
        {
            _application.Loop.RequestTurn();
        }
        else
        {
            _application.Loop.FinishTurn();
        }
    }

    private void Tell()
    {
        if (_isTelling || _readers.Length == 0)
        {
            return;
        }

        _isTelling = true;
        try
        {
            using (Run.Untracked())
            {
                Update();
            }

            if (_updates.Count == 0)
            {
                return;
            }

            // A reader can stop and start others, and change the app.
            ExceptionDispatchInfo? error = null;
            var updates = _updates.ToArray();
            _updates.Clear();
            foreach (var reader in _readers)
            {
                try
                {
                    if (reader.HasFailed)
                    {
                        reader.HasFailed = false;
                        TellAll(reader);
                        continue;
                    }

                    foreach (var update in updates)
                    {
                        reader.Tell(update);
                    }
                }
                catch (Exception exception)
                {
                    reader.HasFailed = true;
                    error ??= ExceptionDispatchInfo.Capture(exception);
                }
            }

            error?.Throw();
        }
        finally
        {
            _updates.Clear();
            _isTelling = false;
        }
    }

    private void Update()
    {
        for (var i = _windows.Count - 1; i >= 0; i--)
        {
            if (!ReferenceEquals(_windows[i].Window.Application, _application))
            {
                _updates.Add(_windows[i].CreateClosed());
                _windows[i].Dispose();
                _windows.RemoveAt(i);
            }
        }

        AddWindows();
        foreach (var window in _windows)
        {
            if (window.Update() is { } update)
            {
                _updates.Add(update);
            }
        }
    }

    /// <summary>Adds the windows that somebody reads now.</summary>
    /// <returns>The new ones.</returns>
    private ReadOnlySpan<SemanticWindow> AddWindows()
    {
        var count = _windows.Count;
        var windows = _application.SystemWindows;
        for (var i = 0; i < windows.Count; i++)
        {
            if (IsRead(windows[i]) && Find(windows[i]) is null)
            {
                _windows.Add(new SemanticWindow(this, windows[i]));
            }
        }

        return CollectionsMarshal.AsSpan(_windows)[count..];
    }

    private bool IsRead(Window window)
    {
        foreach (var reader in _readers)
        {
            if (reader.Reads(window))
            {
                return true;
            }
        }

        return false;
    }

    private void TellAll(Reader reader)
    {
        // A window can have closed since the reader has missed something.
        foreach (var known in reader.Windows)
        {
            if (!_windows.Exists(window => window.Window.Number == known.Target.Number))
            {
                reader.Tell(SemanticUpdate.CreateClosed(known));
            }
        }

        foreach (var window in _windows.ToArray())
        {
            if (reader.Reads(window.Window))
            {
                reader.Tell(window.CreateWhole());
            }
        }
    }

    private SemanticWindow? Find(Window window)
    {
        foreach (var known in _windows)
        {
            if (ReferenceEquals(known.Window, window))
            {
                return known;
            }
        }

        return null;
    }

    private void Announce(Window window, SemanticAnnouncement announcement)
    {
        if (!IsRead(window))
        {
            return;
        }

        if (Find(window) is not { } known)
        {
            // It has just opened.
            _windows.Add(known = new SemanticWindow(this, window));
        }

        known.Announce(announcement);
    }

    private void Forget(Visual visual) => Find(visual.SystemWindow!)?.Forget(visual);

    private void Remove(Reader reader)
    {
        _application.Loop.Dispatcher?.VerifyAccess();
        _readers = [.. _readers.Where(other => !ReferenceEquals(other, reader))];
        if (_readers.Length == 0)
        {
            Stop();
            return;
        }

        for (var i = _windows.Count - 1; i >= 0; i--)
        {
            // One that has closed is still to be told to the others.
            if (ReferenceEquals(_windows[i].Window.Application, _application) && !IsRead(_windows[i].Window))
            {
                _windows[i].Dispose();
                _windows.RemoveAt(i);
            }
        }
    }

    private void Stop()
    {
        _application.TurnEnded -= Tell;
        _application.Leaving -= Forget;
        _application.Announced -= Announce;
        _application.Ended -= Stop;
        _readers = [];
        foreach (var window in _windows)
        {
            window.Dispose();
        }

        _windows.Clear();
    }

    private sealed class Reader(SemanticUpdates updates, WindowView? view, Action<SemanticUpdate> tell) : IDisposable
    {
        // What the reader was told of, and not that it has closed.
        private readonly Dictionary<int, SnapshotWindow> _windows = [];
        private bool _hasStopped;

        /// <summary>Gets the windows that the reader knows.</summary>
        public SnapshotWindow[] Windows => [.. _windows.Values];

        /// <summary>Gets or sets whether it has missed an update.</summary>
        public bool HasFailed { get; set; }

        /// <summary>Gets whether it reads this window.</summary>
        public bool Reads(Window window) => view is null || ReferenceEquals(view.Window, window);

        public void Tell(SemanticUpdate update)
        {
            // A window that is replaced by hot reload is not closed for who reads what is in its place.
            if (_hasStopped || (view is not null && view.Window.Number != update.Window.Target.Number))
            {
                return;
            }

            // When the reader fails, it still can have taken a part of a tree, and it has to hear again that a window has closed.
            var number = update.Window.Target.Number;
            if (!update.IsClosed)
            {
                _windows[number] = update.Window;
            }

            tell(update);
            if (update.IsClosed)
            {
                _windows.Remove(number);
            }
        }

        public void Dispose()
        {
            if (!_hasStopped)
            {
                updates.Remove(this);
                _hasStopped = true;
            }
        }
    }
}
