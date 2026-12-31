// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>Handles an event of the pointer, such as <see cref="Visual.PointerPressed"/>.</summary>
/// <param name="sender">The visual that has the handler.</param>
/// <param name="e">The event. It is only valid during the call, so a handler with an <c>await</c> copies what it needs before.</param>
public delegate void PointerEventHandler(Visual sender, ref PointerEvent e);
