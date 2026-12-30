// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>What an entry of a <see cref="ChangeLog"/> is about.</summary>
public enum ChangeKind
{
    /// <summary>The user has used the pointer or a key, and a handler has changed something.</summary>
    Input,

    /// <summary>A tool has done something: a test, an agent, a screen reader.</summary>
    Tool,

    /// <summary>A value has changed.</summary>
    Write,

    /// <summary>Something has to run again, because it has read a value that has changed.</summary>
    Run,

    /// <summary>A window has a new scene with all that is before this entry.</summary>
    Scene,
}
