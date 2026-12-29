// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>A property and its value.</summary>
/// <param name="Name">The name.</param>
/// <param name="Type">The name of the type as in C#, such as <c>double</c>.</param>
/// <param name="Value">The value as text, or <see langword="null"/> when it is <see langword="null"/>.</param>
/// <param name="CanSet">
/// Whether <see cref="AppInspector.SetProperty"/> can try to set it: it has a public setter, and a text can become a value of its type. A property that
/// follows a function still refuses.
/// </param>
/// <param name="IsBound">Whether it follows another value.</param>
public readonly record struct PropertyDetails(string Name, string Type, string? Value, bool CanSet, bool IsBound);
