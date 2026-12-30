// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;

namespace Files.Views;

/// <summary>The files that the user drags or puts into the clipboard. It has more than a <see cref="FileList"/>: where they are, and paths that only this app knows.</summary>
/// <param name="Paths">The paths.</param>
/// <param name="Folder">The path of the folder with all of them, or <see langword="null"/> for several folders.</param>
/// <param name="Disk">The disk with them, or <see langword="null"/> when nobody has looked.</param>
internal sealed record FileSet(IReadOnlyList<string> Paths, string? Folder, ulong? Disk);
