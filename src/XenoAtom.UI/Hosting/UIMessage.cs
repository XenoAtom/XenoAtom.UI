// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Hosting;

/// <summary>What the window thread tells the UI thread. It is a value, so an event of the pointer allocates nothing.</summary>
internal readonly record struct UIMessage(WindowView View, UIMessageKind Kind)
{
    public InputEvent Input { get; init; }

    public WindowMetrics Metrics { get; init; }

    public long MetricsVersion { get; init; }
}

internal enum UIMessageKind
{
    Input,
    Resized,
    CloseRequested,
}
