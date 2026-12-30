// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Phases;

/// <summary>What nobody may see in a picture.</summary>
/// <param name="IsCovered">Whether nobody may see a visual and what is in it.</param>
/// <param name="Again">The groups that have such a visual, or <see langword="null"/> to record all again.</param>
internal readonly record struct SecretCover(Predicate<Visual> IsCovered, HashSet<RecordRun>? Again);
