// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace Editor.Model;

/// <summary>A file or a new text that has a tab. Its number stays when it gets another name. The file is read when somebody sees it for the first time, so many tabs cost nothing at the start.</summary>
public sealed class OpenDocument
{
    private readonly State<OpenText?> _text;
    private readonly State<string?> _path;

    internal OpenDocument(int id, string? path, OpenText? text) => (Id, _path, _text) = (id, new State<string?>(path), new State<OpenText?>(text));

    /// <summary>Gets its number. No other one has it, also after the next start.</summary>
    public int Id { get; }

    /// <summary>Gets the text, or <see langword="null"/> while nobody has seen it, and after it was closed.</summary>
    public OpenText? Text => _text.Value;

    /// <summary>Gets the path of its file, or <see langword="null"/> for a new text.</summary>
    public string? Path => _text.Value is { } text ? text.Path : _path.Value;

    /// <summary>Gets its name.</summary>
    public string Name => _text.Value is { } text ? text.Name : System.IO.Path.GetFileName(_path.Value) ?? "";

    /// <summary>Gets what kind of file it is.</summary>
    public FileKind Kind => FileKind.Get(Path ?? "");

    /// <summary>Gets whether there is something to show: a new text that was closed is gone.</summary>
    public bool IsThere => _text.Value is not null || _path.Value is not null;

    /// <summary>Gets where the caret was in each view of it, by the number of the view.</summary>
    public Dictionary<int, (int Line, int Column)> Places { get; } = [];

    /// <summary>It has a text from now on.</summary>
    internal void Fill(OpenText text) => _text.Value = text;

    /// <summary>Its text was closed. The file is still known, for somebody who opens it again.</summary>
    internal void Empty()
    {
        _path.Value = Path;
        _text.Value = null;
    }

    /// <summary>Its file has another path. One with a text knows that already.</summary>
    internal void MoveTo(string path) => _path.Value = path;
}
