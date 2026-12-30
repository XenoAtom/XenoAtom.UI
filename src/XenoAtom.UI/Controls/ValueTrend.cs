// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>To which side a value goes. A screen reader says it after the value.</summary>
public enum ValueTrend
{
    /// <summary>Nobody knows, and nothing is said.</summary>
    None,

    /// <summary>It stays nearly the same.</summary>
    Steady,

    /// <summary>It gets larger.</summary>
    Rising,

    /// <summary>It gets smaller.</summary>
    Falling,
}
