// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Editor.Model;

/// <summary>Something in a file that is wrong, or probably not wanted.</summary>
/// <param name="Start">Where it begins.</param>
/// <param name="Length">How long it is. It can be 0, such as at the end of a file.</param>
/// <param name="Text">What is wrong, for a person.</param>
/// <param name="IsWarning">Whether programs read the file all the same.</param>
public sealed record TextProblem(int Start, int Length, string Text, bool IsWarning = false);

/// <summary>Looks for problems in the text of a file. It runs on another thread.</summary>
/// <param name="text">The text.</param>
/// <returns>The problems, in the order of the text.</returns>
public delegate IReadOnlyList<TextProblem> TextChecker(string text);
