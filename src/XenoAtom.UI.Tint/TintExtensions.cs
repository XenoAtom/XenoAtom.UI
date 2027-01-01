// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Tint.Grammars;
using Tint.Themes;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tint;

/// <summary>Sets the colorizer of a code editor without changing its text or editing settings.</summary>
public static class TintExtensions
{
    /// <summary>Uses a TextMate grammar with the colors of the editor.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="grammar">The grammar.</param>
    /// <returns>The editor.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static CodeEditor SyntaxHighlighting(this CodeEditor editor, IGrammarSource grammar)
        => editor.SyntaxHighlighting(grammar, null);

    /// <summary>Uses a TextMate grammar and optionally its own palette.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="grammar">The grammar.</param>
    /// <param name="theme">A theme or null for the editor's colors.</param>
    /// <returns>The editor.</returns>
    /// <exception cref="ArgumentNullException">The editor or grammar is null.</exception>
    public static CodeEditor SyntaxHighlighting(this CodeEditor editor, IGrammarSource grammar, IThemeSource? theme)
    {
        ArgumentNullException.ThrowIfNull(editor);
        editor.Colorizer = new TintColorizer(grammar, theme);
        return editor;
    }

    /// <summary>Uses the grammar of a file, or clears the colorizer for plain text when none matches.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="languages">The registered grammars.</param>
    /// <param name="path">The name or path of the file.</param>
    /// <returns>The editor.</returns>
    /// <exception cref="ArgumentNullException">The editor or languages are null.</exception>
    public static CodeEditor SyntaxHighlighting(this CodeEditor editor, TintLanguages languages, ReadOnlySpan<char> path)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(languages);
        editor.Colorizer = languages.Find(path);
        return editor;
    }
}
