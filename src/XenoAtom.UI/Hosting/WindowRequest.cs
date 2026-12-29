// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>The window that an application asks a platform for.</summary>
/// <param name="Title">The title.</param>
/// <param name="Size">The size of the content, in units of 1/96 inch at a scale of 1.</param>
public readonly record struct WindowRequest(string Title, SizeF64 Size);
