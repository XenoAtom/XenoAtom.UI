// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Videos;

/// <summary>Something that the person who started the tool can understand and change. The tool writes its message, without a stack.</summary>
internal sealed class VideosException(string message, Exception? inner = null) : Exception(message, inner);
