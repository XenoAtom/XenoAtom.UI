// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Files.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Text;

namespace Editor.Views;

/// <summary>What is different in a file since the last commit.</summary>
internal sealed class DifferenceView : IOutlined
{
    private readonly EditorSession _session;
    private readonly State<string?> _news = new("Asking git…");
    private readonly State<TextDocument?> _document = new(null);
    private Difference? _difference;
    private int _asked;

    /// <summary>Initializes a new instance of the <see cref="DifferenceView"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="way">The way of the file in the open folder.</param>
    public DifferenceView(EditorContext context, string way)
    {
        (_session, Way, Name) = (context.Session, way, way[(way.LastIndexOf('/') + 1)..]);
        Kind = FileKind.Get(Name);
        Editor = new DifferenceEditor { Name = "Changes", Colorizer = new DifferenceColorizer(Kind.GetColorizer(Name)), TabSize = Kind.TabSize, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        var news = new TextBlock(() => _session.Changes is { Status: null, Error: { } error } ? VisibleText.OfLines(error) : _news.Value ?? "") { Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(16) };

        // It asks again when git has something new to say of the folder.
        Visual = new If(() => _news.Value is null, () => Editor, () => news) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Watch(() => (_session.Changes, _session.Changes?.Status), state => Ask(state.Item1, state.Item2));
    }

    /// <summary>Gets the way of the file in the open folder.</summary>
    public string Way { get; }

    /// <summary>Gets the lines.</summary>
    public DifferenceEditor Editor { get; }

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    /// <inheritdoc/>
    public string Name { get; }

    /// <inheritdoc/>
    public FileKind Kind { get; }

    /// <summary>Gets the file as it is on the disk, because git compares this one, or <see langword="null"/> when it is gone.</summary>
    public TextDocument? Document => _document.Value;

    /// <inheritdoc/>
    public int Line => Editor.NewLine;

    /// <summary>Goes to a line of the file, or to the next one after it that is shown.</summary>
    /// <param name="line">The line, from 1 on.</param>
    public void GoTo(int line)
    {
        if (_news.Peek() is null && _difference?.FindNew(line) is { } shown)
        {
            Editor.GoTo(shown);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Ask(GitChanges? changes, GitStatus? status)
    {
        var asked = ++_asked;
        if (changes is null || status is null)
        {
            // The one who asks git first can be this view, after an undo.
            _news.Value = "Asking git…";
            _ = changes?.RefreshAsync();
            return;
        }

        if (status.Changes.FirstOrDefault(change => change.Way == Way) is not { } change)
        {
            _news.Value = "This file is as in the last commit.";
            return;
        }

        string text;
        try
        {
            text = await changes.GetDifferenceAsync(change);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            if (asked == _asked)
            {
                _news.Value = VisibleText.OfLines(exception.Message);
            }

            return;
        }

        if (asked == _asked)
        {
            _difference = Difference.Read(text);
            Editor.Show(_difference);
            _document.Value = _session.Folder is { } folder && change.Kind != GitChangeKind.Deleted && Outline.Knows(Kind, Name) ? TextDocument.Open(_session.Disk.GetFile(folder.GetPath(Way))) : null;
            _news.Value = _difference.Lines.Length > 0 ? null
                : text.Contains("\nBinary files ", StringComparison.Ordinal) ? "Git shows no lines of this kind of file."
                : change.Kind == GitChangeKind.Renamed ? "The file has another name, and all lines are as before."
                : "Git sees no line that is different.";
        }
    }
}
