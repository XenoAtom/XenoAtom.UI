// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A control that can have no value. In a <see cref="Field"/> with <see cref="Field.IsRequired"/> it needs one.</summary>
internal interface ICanBeEmpty
{
    /// <summary>Gets whether it has no value, and somebody could give it one. A function that reads it runs again when it changes.</summary>
    bool HasNoValue { get; }
}
