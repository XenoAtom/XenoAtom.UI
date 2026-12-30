// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit;

/// <summary>UI Automation. The adapter gets the messages of the window before the window does, so it hears of the keyboard by itself.</summary>
internal sealed unsafe partial class WindowsAdapter : SystemAdapter
{
    private readonly accesskit_windows_subclassing_adapter _adapter;
    private readonly void* _number;

    public WindowsAdapter(nint window, nint number)
    {
        _number = (void*)number;
        _adapter = accesskit_windows_subclassing_adapter_new((void*)window, new(&NativeCallbacks.OnActivation), _number, new(&NativeCallbacks.OnAction), _number);
    }

    public override void Update()
    {
        var events = accesskit_windows_subclassing_adapter_update_if_active(_adapter, new(&NativeCallbacks.OnUpdate), _number);
        if (events != default)
        {
            // It can call this window again, so it comes after the update.
            accesskit_windows_queued_events_raise(events);
        }
    }

    public override void SetActive(bool isActive)
    {
    }

    public override void Dispose() => accesskit_windows_subclassing_adapter_free(_adapter);

    /// <summary>Gets whether a window can have an adapter. AccessKit ends the process for one that can be seen already, so such a window goes without a reader.</summary>
    public static bool CanConnect(nint window) => window != 0 && IsWindowVisible(window) == 0;

    [LibraryImport("user32.dll")]
    private static partial int IsWindowVisible(nint window);
}
