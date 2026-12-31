// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI;
using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>What is open: the folder, and the texts. It knows no window.</summary>
public sealed class EditorSession : IDisposable
{
    private const int MostFolders = 12;
    private const int MostFiles = 20;

    private readonly State<WorkFolder?> _folder = new(null);
    private readonly State<EditorOptions> _options = new(new EditorOptions());
    private int _newTexts;

    /// <summary>Initializes a new instance of the <see cref="EditorSession"/> class.</summary>
    /// <param name="disk">The disk.</param>
    /// <param name="time">The clock.</param>
    public EditorSession(IDisk disk, TimeProvider time) => (Disk, Time) = (disk, time);

    /// <summary>Called with a message for the user.</summary>
    public event Action<string>? Told;

    /// <summary>Gets the disk.</summary>
    public IDisk Disk { get; }

    /// <summary>Gets the clock.</summary>
    public TimeProvider Time { get; }

    /// <summary>Gets the open folder, or <see langword="null"/>.</summary>
    public WorkFolder? Folder => _folder.Value;

    /// <summary>Gets the open texts.</summary>
    public BindableList<OpenText> Texts { get; } = [];

    /// <summary>Gets the folders that were open, the newest first.</summary>
    public BindableList<RecentFolder> Recent { get; } = [];

    /// <summary>Gets or sets what the user has chosen.</summary>
    public EditorOptions Options
    {
        get => _options.Value;
        set => _options.Value = value;
    }

    /// <summary>Gets whether the window has gone.</summary>
    public bool HasEnded { get; private set; }

    /// <summary>Opens a folder in the place of the one that is open.</summary>
    /// <param name="path">Its path.</param>
    public WorkFolder OpenFolder(string path)
    {
        _folder.Peek()?.Dispose();
        var folder = _folder.Value = new WorkFolder(Disk, path, Time);
        Remember(new RecentFolder(path) { Opened = Time.GetUtcNow() }, static (old, now) => old with { Opened = now.Opened });
        Learn(folder);
        return folder;
    }

    /// <summary>Closes the folder.</summary>
    public void CloseFolder()
    {
        _folder.Peek()?.Dispose();
        _folder.Value = null;
    }

    /// <summary>Opens a file. One that is open already is the same text.</summary>
    /// <param name="path">Its path.</param>
    public OpenText Open(string path)
    {
        if (Find(path) is { } open)
        {
            return open;
        }

        var text = new OpenText(this, path, "", TextDocument.Open(Disk.GetFile(path)));
        Texts.Add(text);
        return text;
    }

    /// <summary>Finds an open text by its path, or <see langword="null"/>.</summary>
    /// <param name="path">The path.</param>
    public OpenText? Find(string path)
    {
        foreach (var text in Texts)
        {
            if (text.Path == path)
            {
                return text;
            }
        }

        return null;
    }

    /// <summary>Makes a text that has no file yet.</summary>
    public OpenText Create()
    {
        var text = new OpenText(this, null, ++_newTexts == 1 ? "New text" : $"New text {_newTexts}", new TextDocument());
        Texts.Add(text);
        return text;
    }

    /// <summary>Somebody works in a file, so it is the first of the last ones.</summary>
    /// <param name="text">The text.</param>
    public void Touch(OpenText text)
    {
        if (Folder is { } folder && text.Path is { } path && folder.GetWay(path) is { } way && Recent.FirstOrDefault(recent => recent.Path == folder.Path) is { } recent && (recent.Files is not [var last, ..] || last != way))
        {
            Recent[Recent.IndexOf(recent)] = recent with { Files = [way, .. recent.Files.Where(file => file != way).Take(MostFiles - 1)] };
        }
    }

    /// <summary>Looks at the files of all open texts.</summary>
    public void CheckTexts()
    {
        foreach (var text in Texts.ToArray())
        {
            _ = text.CheckAsync();
        }
    }

    /// <summary>Tells the user something.</summary>
    /// <param name="text">The text.</param>
    public void Say(string text)
    {
        if (!HasEnded)
        {
            Told?.Invoke(text);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        HasEnded = true;
        _folder.Peek()?.Dispose();
    }

    private void Remember(RecentFolder folder, Func<RecentFolder, RecentFolder, RecentFolder> join)
    {
        if (Recent.FirstOrDefault(recent => recent.Path == folder.Path) is { } old)
        {
            Recent.Remove(old);
            folder = join(old, folder);
        }

        Recent.Insert(0, folder);
        while (Recent.Count > MostFolders)
        {
            Recent.RemoveAt(Recent.Count - 1);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Learn(WorkFolder folder)
    {
        // The tree comes first: it is what somebody looks at.
        await folder.Loading;
        await folder.Files.ReadAsync();
        if (!HasEnded && _folder.Peek() == folder && folder.Files.IsThere && Recent.FirstOrDefault(recent => recent.Path == folder.Path) is { } recent)
        {
            Recent[Recent.IndexOf(recent)] = recent with { Branch = folder.Branch, FileCount = folder.Files.Files.Length, Shares = folder.Files.Shares };
        }
    }
}
