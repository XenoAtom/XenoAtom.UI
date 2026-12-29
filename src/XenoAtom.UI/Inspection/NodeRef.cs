// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// A visual for the outside: a value that can leave the UI thread and the process. When the visual leaves its window, the value finds nothing any more,
/// also when the visual comes back.
/// </summary>
/// <param name="Number">The number of the visual. It is unique in the application and never used again. 0 is no visual.</param>
/// <param name="Version">Changes each time when the visual leaves its window.</param>
public readonly record struct NodeRef(int Number, int Version)
{
    /// <summary>Gets whether this is no visual.</summary>
    public bool IsNone => Number == 0;

    /// <summary>Writes the number, and the version when it is not the first one.</summary>
    /// <returns>Such as <c>12</c> or <c>12.1</c>.</returns>
    public override string ToString() => Version == 0
        ? Number.ToString(CultureInfo.InvariantCulture)
        : string.Create(CultureInfo.InvariantCulture, $"{Number}.{Version}");
}
