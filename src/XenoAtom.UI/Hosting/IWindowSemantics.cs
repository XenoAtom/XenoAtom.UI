// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Hosting;

/// <summary>What is in a window, for a bridge to screen readers. The framework implements it, and any thread can call it. It never waits for the application.</summary>
public interface IWindowSemantics
{
    /// <summary>Starts to tell what is in the window. While nobody reads, there is nothing that costs time or memory.</summary>
    /// <param name="reader">
    /// Gets first the whole tree and after that what has changed, on the window thread. After hot reload it gets a whole tree again. An exception ends the
    /// reading, and the application hears of it.
    /// </param>
    /// <returns>Dispose it to stop. Any thread can do it. An update that comes meanwhile is left out.</returns>
    IDisposable Read(Action<SemanticUpdate> reader);

    /// <summary>Does what a screen reader asks for, later on the UI thread.</summary>
    /// <param name="target">The visual. When it has left the window, nothing happens.</param>
    /// <param name="actions">
    /// What counts as an answer. Only the first one that the visual has now is done, in this order: choose, press, toggle, expand, collapse, give the keyboard, and
    /// then the others. So a click of a screen reader chooses a row of a list, as one of the pointer does, and does not open it.
    /// </param>
    /// <param name="value">The value for <see cref="SemanticActions.SetValue"/> and <see cref="SemanticActions.GoToItem"/>, otherwise <see langword="null"/>.</param>
    /// <param name="origin">Who asks.</param>
    void Perform(NodeRef target, SemanticActions actions, string? value, ActionOrigin origin);

    /// <summary>Gives a visual with a number another one, later on the UI thread.</summary>
    /// <param name="target">The visual. When it does not take a value, or has left the window, nothing happens.</param>
    /// <param name="value">The number.</param>
    /// <param name="origin">Who asks.</param>
    void SetNumber(NodeRef target, double value, ActionOrigin origin);

    /// <summary>Selects a part of the text of a field or an editor, or puts the caret there, later on the UI thread.</summary>
    /// <param name="target">The field. When it is no field, or has left the window, nothing happens.</param>
    /// <param name="selection">The part, in <see cref="UINode.Value"/> as for <see cref="UINode.Selection"/>. What is outside of it is left out.</param>
    void SelectText(NodeRef target, SemanticSelection selection);
}
