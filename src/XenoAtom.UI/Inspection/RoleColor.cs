// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>What a role means at a place.</summary>
/// <param name="Role">The role, such as <see cref="ThemeColor.Accent"/>.</param>
/// <param name="Color">The color.</param>
public readonly record struct RoleColor(ThemeColor Role, Color Color);
