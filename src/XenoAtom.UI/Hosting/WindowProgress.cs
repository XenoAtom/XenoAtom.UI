// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>How far the work of a window is, for its button in the task bar. See <see cref="IPlatformWindow.SetProgress"/>.</summary>
/// <param name="Kind">What there is to show.</param>
/// <param name="Value">How much is done, from 0 to 1. It is 0 when nobody knows.</param>
public readonly record struct WindowProgress(WindowProgressKind Kind, double Value);
