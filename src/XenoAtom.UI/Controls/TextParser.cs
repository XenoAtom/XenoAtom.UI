// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace XenoAtom.UI.Controls;

/// <summary>Makes a value from what somebody has written in a <see cref="TextBox{T}"/>, or says that the text is none.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="text">The text.</param>
/// <param name="value">The value.</param>
/// <returns>Whether the text is one.</returns>
public delegate bool TextParser<T>(string text, [MaybeNullWhen(false)] out T value);
