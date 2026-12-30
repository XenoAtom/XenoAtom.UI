// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>Says which visuals hear of an event.</summary>
public enum RoutingStrategy
{
    /// <summary>First the visual where it happens, then those around it, up to the window.</summary>
    Bubble,

    /// <summary>First the window, then those in it, down to the visual where it happens. The names of these events start with <c>Preview</c>.</summary>
    Tunnel,

    /// <summary>Only the visual where it happens.</summary>
    Direct,
}
