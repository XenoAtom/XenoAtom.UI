// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>The kinds of callers that ask for an action, see <see cref="ActionOrigin.Source"/>.</summary>
public enum ActionSource
{
    /// <summary>Code of the app.</summary>
    Code,

    /// <summary>A test.</summary>
    Test,

    /// <summary>An agent.</summary>
    Agent,

    /// <summary>A screen reader, or another tool with which a person uses the app.</summary>
    ScreenReader,
}
