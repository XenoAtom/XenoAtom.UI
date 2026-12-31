// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Controls;

/// <summary>A control in whose text a screen reader can select a part. It is an interface, so that a program has only the controls that it uses.</summary>
internal interface ISelectsText
{
    /// <summary>Selects a part of the text, or puts the caret there.</summary>
    /// <param name="selection">The part, in the <see cref="Semantics.Value"/> of the control. What is outside of it is left out.</param>
    void Select(SemanticSelection selection);
}
