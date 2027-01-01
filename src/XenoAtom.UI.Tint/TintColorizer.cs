// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Tint;
using Tint.Grammars;
using Tint.Themes;
using XenoAtom.UI.Text;
using TextDecorations = XenoAtom.Drawing.Text.TextDecorations;

namespace XenoAtom.UI.Tint;

/// <summary>Colors an editor in the background with a TextMate grammar. Use <see cref="TintLanguages"/> for embedded languages.</summary>
/// <remarks>
/// Share the colorizer, not its line states, between documents. The editor keeps the immutable stack at checkpoints.
/// The text of a line is borrowed only for the call. A line that runs out of time is left plain, with the previous state.
/// </remarks>
public sealed class TintColorizer : ITextColorizer
{
    // A cold line also compiles patterns (hundreds of milliseconds for C++). Tint checks this guard between searches, not inside one.
    private static readonly TimeSpan s_budget = TimeSpan.FromSeconds(2);

    private readonly GrammarRegistry _registry;
    private readonly Lazy<TintPalette>? _palette;
    private readonly Stack<Tokenizer> _free = new();

    /// <summary>Uses the editor's colors for one grammar.</summary>
    /// <param name="grammar">The grammar.</param>
    /// <exception cref="ArgumentNullException"><paramref name="grammar"/> is null.</exception>
    public TintColorizer(IGrammarSource grammar) : this(grammar, null) { }

    /// <summary>Colors one grammar with an optional TextMate theme.</summary>
    /// <param name="grammar">The grammar.</param>
    /// <param name="theme">A theme or null for the editor's colors.</param>
    /// <exception cref="ArgumentNullException"><paramref name="grammar"/> is null.</exception>
    public TintColorizer(IGrammarSource grammar, IThemeSource? theme)
    {
        ArgumentNullException.ThrowIfNull(grammar);
        _registry = new GrammarRegistry();
        _registry.Add(grammar);
        ScopeName = grammar.ScopeName;
        _palette = theme is null ? null : new Lazy<TintPalette>(() => new TintPalette(theme));
    }

    internal TintColorizer(GrammarRegistry registry, string scope, Lazy<TintPalette>? palette)
        => (_registry, ScopeName, _palette) = (registry, scope, palette);

    /// <summary>Gets the root TextMate scope.</summary>
    public string ScopeName { get; }

    /// <summary>Compiles the grammar and lists the scopes it includes that were not registered. Tint skips their rules.</summary>
    public IReadOnlyList<string> GetMissingGrammars() => _registry.GetMissingGrammars(ScopeName);

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">The state belongs to another grammar.</exception>
    /// <exception cref="TintGrammarException">A pattern in the grammar is invalid.</exception>
    public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
    {
        var before = state.Context switch
        {
            null => StateStack.Initial,
            StateStack stack => stack,
            _ => throw new ArgumentException("Expected a Tint state.", nameof(state)),
        };

        // A tokenizer owns its scanners and scratch buffers. Never hold the pool lock during a search.
        var palette = _palette?.Value;
        var tokenizer = Rent(palette);
        try
        {
            var tokens = tokenizer.TokenizeLine(line, before, out var after);
            if (tokenizer.StoppedEarly)
            {
                return state;
            }

            if (colors.IsRequested)
            {
                foreach (ref readonly var token in tokens)
                {
                    var kind = GetKind(token.Scopes);
                    if (palette is null)
                    {
                        colors.Add(token.Start, token.Length, kind);
                    }
                    else
                    {
                        colors.Add(palette.Style(token, kind));
                    }
                }
            }

            return new TextColorState { Context = after };
        }
        finally
        {
            lock (_free)
            {
                // Do not keep a large scanner for every tab that was briefly visible.
                if (_free.Count < 4)
                {
                    _free.Push(tokenizer);
                }
            }
        }
    }

    private Tokenizer Rent(TintPalette? palette)
    {
        lock (_free)
        {
            if (_free.TryPop(out var found))
            {
                return found;
            }
        }

        var tokenizer = _registry.CreateTokenizer(ScopeName, palette?.Theme);
        tokenizer.TimeBudget = s_budget;
        return tokenizer;
    }

    private static TextColorKind GetKind(AttributedScopeStack scopes)
    {
        // Lexical meaning is independent of the theme. In particular escapes in a string must not activate brackets.
        // Tint takes the type from any word of a scope, also from the one in keyword.type.string.cs. So a word of the language has the type of what it is in.
        var place = scopes;
        while (place.Parent is { } parent && IsWord(place.ScopeName))
        {
            place = parent;
        }

        switch (EncodedTokenAttributes.GetTokenType(place.TokenAttributes))
        {
            case StandardTokenType.Comment:
                return TextColorKind.Comment;
            case StandardTokenType.String or StandardTokenType.RegEx:
                return TextColorKind.String;
        }

        for (var scope = scopes; scope is not null; scope = scope.Parent)
        {
            var name = scope.ScopeName.AsSpan();
            if (Is(name, "invalid")) return TextColorKind.Error;
            if (Is(name, "constant.numeric")) return TextColorKind.Number;
            if (Is(name, "entity.name.type") || Is(name, "support.type") || Is(name, "support.class") || Is(name, "entity.name.class")) return TextColorKind.Type;
            if (Is(name, "entity.name.tag")) return TextColorKind.Keyword;
            if (Is(name, "meta.preprocessor") || Is(name, "keyword.control.directive") || Is(name, "keyword.preprocessor")) return TextColorKind.Directive;
            if (Is(name, "keyword.operator") || Is(name, "punctuation")) return TextColorKind.Sign;
            if (Is(name, "keyword") || Is(name, "storage") || Is(name, "constant.language")) return TextColorKind.Keyword;
            if (Is(name, "entity") || Is(name, "support") || Is(name, "variable") || Is(name, "constant") || Is(name, "markup.heading")) return TextColorKind.Name;
            if (Is(name, "meta.embedded") || Is(name, "source")) break;
        }

        return TextColorKind.Plain;

        static bool IsWord(ReadOnlySpan<char> name)
            => Is(name, "keyword") || Is(name, "storage") || Is(name, "support") || Is(name, "entity") || Is(name, "variable");

        static bool Is(ReadOnlySpan<char> name, ReadOnlySpan<char> prefix)
            => name.StartsWith(prefix, StringComparison.Ordinal) && (name.Length == prefix.Length || name[prefix.Length] == '.');
    }
}

/// <summary>Resolves each foreground once. The control owns its surface, selection and diagnostic colors.</summary>
internal sealed class TintPalette
{
    private readonly ThemeColor[] _colors;
    private readonly bool _inheritsForeground;

    public TintPalette(IThemeSource source)
    {
        var raw = source.GetTheme();
        Theme = global::Tint.Theme.FromSource(raw);
        _colors = new ThemeColor[Theme.ColorMap.Count];
        for (var i = 1; i < _colors.Length; i++)
        {
            ThemeColor.TryParse(Theme.ColorMap.GetColor(i), out _colors[i]);
        }

        _inheritsForeground = !raw.Rules.Any(static rule => rule.Foreground is not null && (rule.Scopes is null || rule.Scopes.Any(string.IsNullOrWhiteSpace)));
    }

    public global::Tint.Theme Theme { get; }

    private ThemeColor GetColor(in Token token)
    {
        if (_inheritsForeground && token.Foreground == Theme.Defaults.ForegroundId)
        {
            // Tint uses the same id for its fallback black and an explicit black. Keep even a parent rule's explicit color.
            for (var scope = token.Scopes; scope is not null; scope = scope.Parent)
            {
                if (Theme.Match(scope) is { ForegroundId: > 0 })
                {
                    return _colors[token.Foreground];
                }
            }

            return default;
        }

        return _colors[token.Foreground];
    }

    public TextColorSpan Style(in Token token, TextColorKind kind)
    {
        var style = token.FontStyle == FontStyle.NotSet ? FontStyle.None : token.FontStyle;
        return new TextColorSpan(token.Start, token.Length, kind)
        {
            Color = GetColor(token),
            // Timbre uses emphasis in place of italics, like ParagraphRun.
            Weight = (style & FontStyle.Bold) != 0 ? 700 : (style & FontStyle.Italic) != 0 ? 550 : 0,
            Decorations = ((style & FontStyle.Underline) != 0 ? TextDecorations.Underline : 0)
                | ((style & FontStyle.Strikethrough) != 0 ? TextDecorations.Strikethrough : 0),
        };
    }
}
