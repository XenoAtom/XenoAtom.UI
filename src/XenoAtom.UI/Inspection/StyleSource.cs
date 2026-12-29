// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>Something that was set with <c>Use</c>.</summary>
/// <param name="Name">The name of the type, and for a theme its name.</param>
/// <param name="SetBy">The visual on which it was set, or none for the application.</param>
public readonly record struct StyleSource(string Name, NodeRef SetBy);
