// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;

namespace XenoAtom.UI.Input;

/// <summary>What only few visuals have: for the input, and the values that they watch. The others have only an empty field for it.</summary>
internal sealed partial class VisualInput
{
    private UnsafeList<(RoutedEvent Event, Delegate Handler)> _handlers = new();
    private WeakReference<Visual>? _lastFocused;
    private List<ValueWatch>? _watches;

    [Bindable]
    public partial CursorShape? Cursor { get; set; }

    [Bindable]
    public partial bool IsHitTestVisible { get; set; } = true;

    public FocusScope FocusScope { get; set; }

    public IKeyTable? Commands { get; set; }

    public ITooltip? Tooltip
    {
        get;
        set
        {
            field = value;
            UpdateListening();
        }
    }

    /// <summary>Gets or sets what the visual has for dragging and dropping, or <see langword="null"/>.</summary>
    public DragDrop.DragPart? Drag
    {
        get;
        set
        {
            field = value;
            UpdateListening();
        }
    }

    /// <summary>Gets whether somebody waits for the pointer over the visual, so that it is a target also when its class is none.</summary>
    /// <remarks>Who listens on the way down does not count: it wants to hear of what is in the visual, and must not hide what is behind it.</remarks>
    [Bindable]
    public partial bool IsListening { get; private set; }

    /// <summary>Gets whether a handler waits for the pointer, and not only a hint. In the title of a window, the user presses this instead of moving the window.</summary>
    [Bindable]
    public partial bool HasPointerHandler { get; private set; }

    /// <summary>Gets or sets the visual in this one that has the keyboard or had it last. It can have left meanwhile, and this does not keep it.</summary>
    public Visual? LastFocused
    {
        get => _lastFocused?.TryGetTarget(out var visual) == true ? visual : null;
        set
        {
            if (value is null)
            {
                _lastFocused = null;
            }
            else if (_lastFocused is null)
            {
                _lastFocused = new WeakReference<Visual>(value);
            }
            else
            {
                _lastFocused.SetTarget(value);
            }
        }
    }

    public void Add(ValueWatch watch) => (_watches ??= []).Add(watch);

    /// <summary>Begins to look at the values that the visual watches. It has come into a window.</summary>
    public void StartWatches(Visual visual, Window window)
    {
        if (_watches is { } watches)
        {
            foreach (var watch in watches)
            {
                watch.Start(visual, window);
            }
        }
    }

    public void StopWatches()
    {
        if (_watches is { } watches)
        {
            foreach (var watch in watches)
            {
                watch.Stop();
            }
        }
    }

    public void Add(RoutedEvent routed, Delegate handler)
    {
        foreach (ref var entry in _handlers.AsSpan())
        {
            if (ReferenceEquals(entry.Event, routed))
            {
                entry.Handler = Delegate.Combine(entry.Handler, handler);
                return;
            }
        }

        _handlers.Add((routed, handler));
        UpdateListening();
    }

    public void Remove(RoutedEvent routed, Delegate handler)
    {
        for (var i = 0; i < _handlers.Count; i++)
        {
            ref var entry = ref _handlers.UnsafeGetRefAt(i);
            if (ReferenceEquals(entry.Event, routed))
            {
                if (Delegate.Remove(entry.Handler, handler) is { } rest)
                {
                    entry.Handler = rest;
                }
                else
                {
                    _handlers.RemoveAt(i);
                    UpdateListening();
                }

                return;
            }
        }
    }

    public Delegate? Find(RoutedEvent routed)
    {
        foreach (ref readonly var entry in _handlers.AsSpan())
        {
            if (ReferenceEquals(entry.Event, routed))
            {
                return entry.Handler;
            }
        }

        return null;
    }

    private void UpdateListening()
    {
        var hasHandler = false;
        foreach (ref readonly var entry in _handlers.AsSpan())
        {
            hasHandler |= entry.Event is RoutedEvent<PointerEventHandler> { Strategy: not RoutingStrategy.Tunnel } || ReferenceEquals(entry.Event, Visual.ContextRequestedEvent);
        }

        (HasPointerHandler, IsListening) = (hasHandler || Drag is not null, hasHandler || Drag is not null || Tooltip is not null);
    }
}
