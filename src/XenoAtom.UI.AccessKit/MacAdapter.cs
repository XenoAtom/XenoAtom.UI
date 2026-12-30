// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit;

/// <summary>NSAccessibility. The adapter answers for the view that is the content of the window.</summary>
internal sealed unsafe partial class MacAdapter : SystemAdapter
{
    // AccessKit ends the process when a class gets the function twice.
    private static readonly HashSet<nint> s_forwardingClasses = [];

    private readonly accesskit_macos_subclassing_adapter _adapter;
    private readonly void* _number;

    public MacAdapter(nint window, nint number)
    {
        _number = (void*)number;

        // The system asks the window for what has the keyboard, and the window of SDL would answer with itself.
        var type = SendMessage(window, GetSelector("class"));
        lock (s_forwardingClasses)
        {
            if (s_forwardingClasses.Add(type))
            {
                accesskit_macos_add_focus_forwarder_to_window_class(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(GetClassName(type)));
            }
        }

        _adapter = accesskit_macos_subclassing_adapter_for_window((void*)window, new(&NativeCallbacks.OnActivation), _number, new(&NativeCallbacks.OnAction), _number);
    }

    public override void Update() => Raise(accesskit_macos_subclassing_adapter_update_if_active(_adapter, new(&NativeCallbacks.OnUpdate), _number));

    public override void SetActive(bool isActive) => Raise(accesskit_macos_subclassing_adapter_update_view_focus_state(_adapter, isActive));

    public override void Dispose() => accesskit_macos_subclassing_adapter_free(_adapter);

    private static void Raise(accesskit_macos_queued_events events)
    {
        if (events != default)
        {
            accesskit_macos_queued_events_raise(events);
        }
    }

    [LibraryImport("libobjc.dylib", EntryPoint = "objc_msgSend")]
    private static partial nint SendMessage(nint target, nint selector);

    [LibraryImport("libobjc.dylib", EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint GetSelector(string name);

    [LibraryImport("libobjc.dylib", EntryPoint = "class_getName")]
    private static partial byte* GetClassName(nint type);
}
