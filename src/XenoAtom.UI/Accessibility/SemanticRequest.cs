// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>What a screen reader, a test or an agent asks a visual to do.</summary>
/// <param name="Action">One action.</param>
/// <param name="Value">The value for <see cref="SemanticActions.SetValue"/>, otherwise <see langword="null"/>.</param>
/// <param name="Origin">Who asks.</param>
public readonly record struct SemanticRequest(SemanticActions Action, string? Value, ActionOrigin Origin);
