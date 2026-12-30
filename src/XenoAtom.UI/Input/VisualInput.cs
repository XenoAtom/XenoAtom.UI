// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;

namespace XenoAtom.UI.Input;

/// <summary>What only few visuals have for the input. The others have only an empty field for it.</summary>
internal sealed partial class VisualInput
{
    private UnsafeList<(RoutedEvent Event, Delegate Handler)> _handlers = new();

    [Bindable]
    public partial CursorShape? Cursor { get; set; }

    [Bindable]
    public partial bool IsHitTestVisible { get; set; } = true;

    public FocusScope FocusScope { get; set; }

    public IKeyTable? Commands { get; set; }

    /// <summary>Gets or sets the visual in this one that has the keyboard or had it last. It forgets this when it leaves the window.</summary>
    public Visual? LastFocused { get; set; }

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
}
