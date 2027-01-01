// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Tint;
using Tint.Grammars;
using Tint.Themes;

namespace XenoAtom.UI.Tint;

/// <summary>A set of TextMate grammars that can refer to each other. Only the grammars an application adds are used.</summary>
/// <remarks>
/// Add grammars on one thread before the first lookup. Then the set and its colorizers can be shared by any number of editors.
/// A new registration would invalidate the states of open documents, so make a new set instead.
/// </remarks>
public sealed class TintLanguages
{
    private readonly GrammarRegistry _registry = new();
    private readonly Dictionary<string, TintColorizer> _scopes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TintColorizer> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lazy<TintPalette>? _palette;
    private volatile bool _inUse;

    /// <summary>Uses the editor's colors.</summary>
    public TintLanguages() { }

    /// <summary>Uses the token styles of a TextMate theme.</summary>
    /// <param name="theme">The theme.</param>
    /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
    public TintLanguages(IThemeSource theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _palette = new Lazy<TintPalette>(() => new TintPalette(theme));
    }

    /// <summary>Adds a grammar, including its injections. The last registration for a file name or extension wins.</summary>
    /// <param name="grammar">A generated, bundled or loaded grammar.</param>
    /// <param name="names">Additional file names or extensions with a leading dot.</param>
    /// <returns>This set.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="grammar"/> is null.</exception>
    /// <exception cref="ArgumentException">The scope is already registered, or a name is empty.</exception>
    /// <exception cref="InvalidOperationException">A lookup has already taken place or the registry is full.</exception>
    public TintLanguages Add(IGrammarSource grammar, params ReadOnlySpan<string> names)
    {
        ArgumentNullException.ThrowIfNull(grammar);
        if (_inUse)
        {
            throw new InvalidOperationException("Register all grammars before looking up a language.");
        }

        if (_scopes.ContainsKey(grammar.ScopeName))
        {
            throw new ArgumentException($"The scope '{grammar.ScopeName}' is already registered.", nameof(grammar));
        }

        foreach (var name in names)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(names));
        }

        _registry.Add(grammar);
        var colorizer = new TintColorizer(_registry, grammar.ScopeName, _palette);
        _scopes.Add(grammar.ScopeName, colorizer);
        foreach (var extension in grammar.Info.FileExtensions)
        {
            _files[extension] = colorizer;
        }

        foreach (var name in names)
        {
            _files[name] = colorizer;
        }

        return this;
    }

    /// <summary>Finds the colorizer of a file. Its whole name comes first, then the longest matching extension, ignoring case.</summary>
    /// <param name="path">A file name or path.</param>
    /// <returns>The shared colorizer, or null for plain text.</returns>
    public TintColorizer? Find(ReadOnlySpan<char> path)
    {
        _inUse = true;
        var name = path[(path.LastIndexOfAny('/', '\\') + 1)..];
        var files = _files.GetAlternateLookup<ReadOnlySpan<char>>();
        while (!name.IsEmpty)
        {
            if (files.TryGetValue(name, out var colorizer))
            {
                return colorizer;
            }

            var dot = name[1..].IndexOf('.');
            if (dot < 0)
            {
                break;
            }

            name = name[(dot + 1)..];
        }

        return null;
    }

    /// <summary>Gets the colorizer of a registered scope, including a grammar that has no file extensions.</summary>
    /// <param name="scopeName">The exact scope, such as <c>source.cs</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="scopeName"/> is null.</exception>
    /// <exception cref="KeyNotFoundException">The scope was not registered.</exception>
    public TintColorizer Get(string scopeName)
    {
        ArgumentNullException.ThrowIfNull(scopeName);
        _inUse = true;
        return _scopes[scopeName];
    }
}
