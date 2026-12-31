// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>Which part of a long text a value is. An editor tells only the lines around the caret of such a text.</summary>
/// <param name="Start">The index of the first character of the value in the whole text.</param>
/// <param name="TextLength">The number of characters of the whole text.</param>
public readonly record struct SemanticValuePart(int Start, int TextLength);
