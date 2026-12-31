// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using XenoAtom.UI.Text;

namespace Editor.Views;

/// <summary>A tab with a file whose parts the outline shows.</summary>
internal interface IOutlined
{
    /// <summary>Gets the name of the file.</summary>
    string Name { get; }

    /// <summary>Gets its kind.</summary>
    FileKind Kind { get; }

    /// <summary>Gets its text, or <see langword="null"/> when the file is gone.</summary>
    TextDocument? Document { get; }

    /// <summary>Gets the line of <see cref="Document"/> in which the caret is.</summary>
    int Line { get; }
}
