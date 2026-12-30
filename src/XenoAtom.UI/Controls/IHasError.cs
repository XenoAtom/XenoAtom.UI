// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A control that knows itself what is wrong with its value. A <see cref="Field"/> around it shows it.</summary>
internal interface IHasError
{
    /// <summary>Gets what is wrong, or <see langword="null"/>. A function that reads it runs again when it changes.</summary>
    string? Error { get; }
}
