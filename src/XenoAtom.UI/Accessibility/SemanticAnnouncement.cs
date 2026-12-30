// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>What a screen reader says although nobody has gone there. <see cref="Window.Announce(string)"/> makes one.</summary>
/// <param name="Text">The text.</param>
/// <param name="IsUrgent">Whether it comes before what the screen reader says now. Otherwise it waits for the end of that.</param>
public readonly record struct SemanticAnnouncement(string Text, bool IsUrgent);
