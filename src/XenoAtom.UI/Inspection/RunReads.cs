// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Inspection;

/// <summary>What a run of a visual has read. When one of these values changes, the run runs again.</summary>
/// <param name="Run">The run.</param>
/// <param name="Target">The visual to which the run belongs. For <see cref="RunKind.Record"/> it is the root of the group that is recorded together.</param>
/// <param name="Reads">
/// The values. Left out is what each visual reads: the theme and the styles, and the properties for the layout of itself and of what is in it, such as
/// <see cref="Visual.Width"/>, <see cref="Visual.Margin"/>, <see cref="Visual.IsVisible"/> and <see cref="Visual.Size"/>.
/// </param>
public readonly record struct RunReads(RunKind Run, NodeRef Target, ImmutableArray<ValueSource> Reads);
