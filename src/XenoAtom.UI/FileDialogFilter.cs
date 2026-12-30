// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI;

/// <summary>A kind of files that a <see cref="FileDialog"/> offers.</summary>
/// <param name="Name">The name that the user reads, such as "Pictures".</param>
/// <param name="Extensions">The endings of the names, without a dot. Without one, all files.</param>
public readonly record struct FileDialogFilter(string Name, ImmutableArray<string> Extensions);
