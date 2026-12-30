// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.AccessKit;

/// <summary>Gives each window an adapter of AccessKit for its system.</summary>
internal sealed class AccessKitBridge : IScreenReaderBridge
{
    public IScreenReaderWindow? Connect(in NativeWindow window, IWindowSemantics semantics)
    {
        var handle = window.Handle;
        return window.Kind switch
        {
            NativeWindowKind.Windows => !WindowsAdapter.CanConnect(handle) ? null : new ReaderWindow(semantics, number => new WindowsAdapter(handle, number)),
            NativeWindowKind.MacOS => new ReaderWindow(semantics, number => new MacAdapter(handle, number)),
            NativeWindowKind.X11 or NativeWindowKind.Wayland => new ReaderWindow(semantics, static number => new UnixAdapter(number), isForLinux: true),
            _ => null,
        };
    }
}
