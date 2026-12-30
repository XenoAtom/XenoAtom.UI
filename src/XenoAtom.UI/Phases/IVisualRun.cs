// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Phases;

/// <summary>A run that works for one visual at a time.</summary>
internal interface IVisualRun
{
    /// <summary>Gets the visual whose functions run now.</summary>
    Visual Visual { get; }
}
