// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit;

/// <summary>
/// AT-SPI over D-Bus. The adapter has a thread of its own, on which it asks. It says when the last reader has gone, and does not know which window has the keyboard.
/// </summary>
internal sealed unsafe class UnixAdapter : SystemAdapter
{
    private readonly accesskit_unix_adapter _adapter;
    private readonly void* _number;

    public UnixAdapter(nint number)
    {
        _number = (void*)number;
        _adapter = accesskit_unix_adapter_new(new(&NativeCallbacks.OnActivation), _number, new(&NativeCallbacks.OnAction), _number, new(&NativeCallbacks.OnDeactivation), _number);
    }

    public override void Update() => accesskit_unix_adapter_update_if_active(_adapter, new(&NativeCallbacks.OnUpdate), _number);

    public override void SetActive(bool isActive) => accesskit_unix_adapter_update_window_focus_state(_adapter, isActive);

    public override void SetPlace(RectF64 frame, RectF64 content) => accesskit_unix_adapter_set_root_window_bounds(_adapter, NodeWriter.Convert(frame), NodeWriter.Convert(content));

    public override void Dispose() => accesskit_unix_adapter_free(_adapter);
}
