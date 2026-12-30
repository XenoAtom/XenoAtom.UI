// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What tells whether a file has changed, see <see cref="FileGrant.GetStampAsync"/>.</summary>
/// <param name="Length">The number of its bytes.</param>
/// <param name="LastWriteTime">When it was written last.</param>
public readonly record struct FileStamp(long Length, DateTimeOffset LastWriteTime);
