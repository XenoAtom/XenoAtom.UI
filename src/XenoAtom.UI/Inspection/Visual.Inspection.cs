// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Inspection;

namespace XenoAtom.UI;

public abstract partial class Visual
{
    /// <summary>Shows each public property with <c>[Bindable]</c> to a visitor, those of the base classes first.</summary>
    /// <param name="visitor">What looks at the properties.</param>
    /// <remarks>
    /// <para>
    /// The generator writes this method for each visual with such properties, also in an app and in a library. A class that writes it itself
    /// gets none, and calls the one of its base class first.
    /// </para>
    /// <para>Only tools call it, so NativeAOT leaves it out of an app without them.</para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="visitor"/> is <see langword="null"/>.</exception>
    protected internal virtual partial void VisitProperties(PropertyVisitor visitor);
}
