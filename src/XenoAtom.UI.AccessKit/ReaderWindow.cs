// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.AccessKit;

/// <summary>
/// One window with its adapter. A reader asks on any thread, and AccessKit can hold a lock of its own meanwhile. So nothing here calls the adapter while it holds
/// a lock, and an answer never waits for another thread.
/// </summary>
internal sealed class ReaderWindow : IScreenReaderWindow
{
    private static readonly ConcurrentDictionary<nint, ReaderWindow> s_windows = [];
    private static int s_lastNumber;

    private readonly nint _number = Interlocked.Increment(ref s_lastNumber);
    private readonly IWindowSemantics _semantics;
    private readonly SystemAdapter _adapter;
    private readonly AccessTree _tree;

    // Any thread changes these.
    private readonly Lock _lock = new();
    private IDisposable? _reading;
    private bool _hasEnded;
    private bool _needsWhole;
    private volatile Exception? _failure;

    /// <summary>Initializes a new instance of the <see cref="ReaderWindow"/> class.</summary>
    /// <param name="semantics">What is in the window.</param>
    /// <param name="createAdapter">Creates the adapter from the number of this window. A reader can ask before it returns.</param>
    /// <param name="isForLinux">Whether the reader is one of Linux. See <see cref="AccessTree"/>.</param>
    public ReaderWindow(IWindowSemantics semantics, Func<nint, SystemAdapter> createAdapter, bool isForLinux = false)
    {
        _tree = new AccessTree(isForLinux);
        _semantics = semantics;
        s_windows[_number] = this;
        try
        {
            _adapter = createAdapter(_number);
        }
        catch
        {
            s_windows.TryRemove(_number, out _);
            throw;
        }
    }

    /// <summary>Gets the number of windows that are connected now.</summary>
    public static int Count => s_windows.Count;

    /// <summary>Gets the window that was connected first of the ones that are there.</summary>
    public static ReaderWindow First => s_windows.MinBy(static pair => pair.Key).Value;

    public static ReaderWindow? Find(nint number) => s_windows.GetValueOrDefault(number);

    /// <summary>A reader has come. The whole tree goes to it when it is there.</summary>
    public void Activate()
    {
        lock (_lock)
        {
            if (_hasEnded)
            {
                return;
            }

            _needsWhole = true;
            _reading?.Dispose();
            _reading = _semantics.Read(Update);
        }
    }

    /// <summary>The last reader has gone.</summary>
    public void Deactivate()
    {
        lock (_lock)
        {
            _reading?.Dispose();
            _reading = null;
        }
    }

    /// <summary>Does what a reader asks for, later on the UI thread.</summary>
    public void Act(in ReaderAction action)
    {
        var target = AccessId.GetNode(action.Target);
        if (action.Selection is { } selection)
        {
            if (_tree.FindSelection(target.Number, selection) is { } part)
            {
                _semantics.SelectText(target, part);
            }
        }
        else if (action.Number is { } number)
        {
            _semantics.SetNumber(target, number, ActionOrigin.ScreenReader);
        }
        else if (action.Actions != SemanticActions.None && !target.IsNone)
        {
            _semantics.Perform(target, action.Actions, action.Value, ActionOrigin.ScreenReader);
        }
    }

    /// <summary>Keeps an error for the application. It hears of it with the next update.</summary>
    public void Fail(Exception exception) => _failure ??= exception;

    /// <summary>Gets what the adapter does not have yet.</summary>
    public AccessUpdate TakeUpdate()
    {
        return _tree.Take(Interlocked.Exchange(ref _needsWhole, false));
    }

    /// <summary>Gets the tree as it is now, for a test.</summary>
    internal AccessUpdate TakeWhole() => _tree.Take(isWhole: true);

    public void SetActive(bool isActive) => _adapter.SetActive(isActive);

    public void SetPlace(RectF64 frame, RectF64 content) => _adapter.SetPlace(frame, content);

    public void Dispose()
    {
        lock (_lock)
        {
            if (_hasEnded)
            {
                return;
            }

            _hasEnded = true;
            _reading?.Dispose();
            _reading = null;
        }

        _adapter.Dispose();
        s_windows.TryRemove(_number, out _);
    }

    private void Update(SemanticUpdate update)
    {
        if (update.IsClosed)
        {
            // The window of the system goes next, and the adapter with it.
            return;
        }

        // After hot reload there is another window in the place of this one.
        if (update.IsWhole)
        {
            // Without a change it writes nothing: a reader that comes back meanwhile sets it on another thread.
            _needsWhole = true;
        }

        _tree.Apply(update, Environment.TickCount64);
        _adapter.Update();
        if (Interlocked.Exchange(ref _failure, null) is { } failure)
        {
            throw new InvalidOperationException("The bridge to the screen readers has failed.", failure);
        }
    }
}
