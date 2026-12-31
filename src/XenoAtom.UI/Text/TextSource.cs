// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>Writes a text that follows values: <c>() => $"{count.Value} files"</c>.</summary>
/// <returns>The text. It goes into memory that is used again, so it allocates nothing. Who calls this disposes it.</returns>
public delegate Text.UIText TextSource();
