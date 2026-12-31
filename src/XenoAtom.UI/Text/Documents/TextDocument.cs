// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Text;

/// <summary>A text of any size, with the steps that have made it. An editor shows it, and the application keeps it.</summary>
/// <remarks>
/// <para>
/// A change takes the same time in a small text and in one of 100 MB, and so does <see cref="Undo"/>, whatever the step was. Several editors can show one document.
/// </para>
/// <para>
/// It belongs to the UI thread as soon as something there has read it. A function that reads it, such as <see cref="LineCount"/>, runs again after a change. For work on another thread, take
/// <see cref="CurrentSnapshot"/>.
/// </para>
/// <para>
/// <see cref="Open(FileGrant, CancellationToken)"/> reads a file while its first page is shown already, and <see cref="SaveAsync(FileGrant, CancellationToken)"/> writes it. <see cref="Format"/> keeps how the file was written.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var document = new TextDocument("one\ntwo\n");
/// document.Replace(4, 3, "three");
/// document.Undo();
///
/// // All of it is one step of undo.
/// using (document.BeginStep())
/// {
///     document.Insert(0, "// ");
///     document.Insert(document.Length, "\n");
/// }
/// </code>
/// </example>
public sealed partial class TextDocument
{
    /// <summary>Somebody who has stopped for this long begins something new.</summary>
    internal static readonly TimeSpan LongestPause = FieldDocument.LongestPause;

    // Each step keeps some nodes, about 2 KB, and the text that has gone.
    private const int MaxSteps = 10_000;

    // Who has not looked for so many changes reads all of it again.
    private const int MaxChanges = 4096;

    // What is longer than this gets chunks of its own.
    private const int LongText = 1024;
    private const int LargestOpenChunk = 1 << 14;

    // Who reads the text reads this number, and so hears of a change. It says only that something has changed: a run that cannot write must be found before a node has changed, and some hear of it
    // at once. What they read in this moment is the old text with its old version, and then they hear of it once more when the new one is there.
    private readonly State<int> _textNews = new(0);
    private bool _isTextRead;

    // The same for what has nothing to do with the text: whether it is saved, how the file is written, whether it is still read.
    private readonly State<int> _infoNews = new(0);
    private bool _isInfoRead;

    private TextNode? _root;
    private int _version;

    private TextNode? _savedRoot;

    // Who can change nodes in place. A new number when somebody else has got the root. Documents share nodes, also on other threads, so no two of them have the same number.
    private static long s_lastOwner;
    private long _owner = GetNewOwner();
    private TextSnapshot? _snapshot;
    private TextChunk? _open;
    private TextFormat _format;
    private TextFormat _savedFormat;

    // The changes from _firstChange on. A change gives the text the next version.
    private readonly List<TextChange> _changes = [];
    private int _firstChange;

    // The steps, the oldest first. Those from _done on were taken back.
    private readonly List<Step> _steps = [];
    private int _done;
    private bool _isStepOpen;

    // What was taken back before the last step was made. It can be done again only when that step is gone as if it had never been.
    private readonly List<Step> _undone = [];

    // The step that is made now.
    private int _depth;
    private bool _extends;
    private Step? _step;
    private readonly List<TextChange> _stepChanges = [];

    /// <summary>Initializes a new instance of the <see cref="TextDocument"/> class without a text.</summary>
    public TextDocument()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TextDocument"/> class.</summary>
    /// <param name="text">The text. A new line gets the line break that is most at its start, as when a file is read.</param>
    public TextDocument(ReadOnlySpan<char> text)
    {
        _root = _savedRoot = new TextSnapshot(text).Root;
        _format = _savedFormat = _format with { LineBreak = TextChunk.FindUsualLineBreak(text[..Math.Min(text.Length, TextChunk.MaxLength)]) };
    }

    /// <summary>Initializes a new instance of the <see cref="TextDocument"/> class with what a file has.</summary>
    /// <param name="content">The text and how it was written.</param>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
    public TextDocument(TextContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        (_root, _format) = (content.Snapshot.Root, content.Format);
        (_savedRoot, _savedFormat) = (_root, _format);
    }

    /// <summary>Gets the number of characters of .NET.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public int Length => TextNode.GetLength(Read());

    /// <summary>Gets the number of lines. There is always one. <c>\n</c>, <c>\r\n</c> and <c>\r</c> end a line, and nothing else does.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public int LineCount => TextNode.GetLineCount(Read());

    /// <summary>Gets a number that is larger after each change of the text.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public int Version
    {
        get
        {
            ReadText();
            return _version;
        }
    }

    /// <summary>Gets the text as it is now, for another thread or for later. This is fast for a text of any size.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public TextSnapshot CurrentSnapshot
    {
        get
        {
            var root = Read();
            if (_snapshot is null)
            {
                _snapshot = new TextSnapshot(root, _version) { Document = this };
                _owner = GetNewOwner();
            }

            return _snapshot;
        }
    }

    /// <summary>Gets or sets how the text is written in a file. It says also what a new line gets. When this <see cref="LineBreak"/> changes in a step, <see cref="Undo"/> brings the old one back.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread, or the current run cannot change it.</exception>
    public TextFormat Format
    {
        get
        {
            ReadInfo();
            return _format;
        }
        set
        {
            _infoNews.VerifyAccess();
            if (_format != value)
            {
                BeginInfoChange();
                _format = value;
                EndInfoChange();
            }
        }
    }

    /// <summary>
    /// Gets whether the text or its encoding is another one than after it was read, or after <see cref="MarkSaved()"/>. <see cref="Undo"/> can come back to the text.
    /// </summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public bool IsModified
    {
        get
        {
            ReadInfo();

            // The line break of the format is only for new lines, so the file has the same bytes with another one.
            return !ReferenceEquals(Read(), _savedRoot) || _format with { LineBreak = _savedFormat.LineBreak } != _savedFormat;
        }
    }

    /// <summary>Gets whether there is a step for <see cref="Undo"/>.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public bool CanUndo => Version >= 0 && _done > 0 && !IsLoading;

    /// <summary>Gets whether there is a step for <see cref="Redo"/>.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public bool CanRedo => Version >= 0 && _done < _steps.Count && !IsLoading;

    /// <summary>Gets how many steps can be taken back.</summary>
    internal int UndoCount => _done;

    internal TextNode? Root => _root;

    /// <summary>Gets a character. For more than one, <see cref="CopyTo"/> is much faster.</summary>
    /// <param name="index">Its place.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not in the text.</exception>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public char this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)Length, nameof(index));
            return TextNode.GetCharacter(_root!, index);
        }
    }

    /// <inheritdoc cref="TextSnapshot.CopyTo"/>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public void CopyTo(int start, Span<char> destination)
    {
        var root = Read();
        TextNode.VerifyRange(root, start, destination.Length);
        if (!destination.IsEmpty)
        {
            TextNode.CopyTo(root!, start, destination);
        }
    }

    /// <inheritdoc cref="TextSnapshot.GetText(int, int)"/>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public string GetText(int start, int length) => TextNode.GetText(Read(), start, length);

    /// <inheritdoc cref="TextSnapshot.GetText(DocumentLine)"/>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public string GetText(DocumentLine line) => TextNode.GetText(Read(), line.Start, line.Length);

    /// <inheritdoc cref="TextSnapshot.GetLine"/>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public DocumentLine GetLine(int index) => TextNode.GetLine(Read(), index);

    /// <inheritdoc cref="TextSnapshot.GetLineIndex"/>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public int GetLineIndex(int position)
    {
        var root = Read();
        TextNode.VerifyRange(root, position, 0);
        return root is null ? 0 : TextNode.GetLineIndex(root, position);
    }

    /// <inheritdoc cref="TextSnapshot.ReadLines"/>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public DocumentLineReader ReadLines(int first) => new(Read(), first);

    /// <summary>Gets all of the text as one string. For a large text this takes a lot of memory.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => TextNode.GetText(Read(), 0, TextNode.GetLength(_root));

    /// <summary>Puts a text into this one.</summary>
    /// <param name="position">The place.</param>
    /// <param name="text">The text.</param>
    /// <inheritdoc cref="Replace(int, int, ReadOnlySpan{char})" path="/exception"/>
    public void Insert(int position, ReadOnlySpan<char> text) => Replace(position, 0, text);

    /// <summary>Takes a part of the text away.</summary>
    /// <param name="start">Where it begins.</param>
    /// <param name="length">Its length.</param>
    /// <inheritdoc cref="Replace(int, int, ReadOnlySpan{char})" path="/exception"/>
    public void Remove(int start, int length) => Replace(start, length, default);

    /// <summary>Puts a text into the place of a part of this one. It is a step for <see cref="Undo"/>, or a part of the one that <see cref="BeginStep()"/> has begun.</summary>
    /// <param name="start">Where the part begins.</param>
    /// <param name="length">Its length.</param>
    /// <param name="text">The text. It stays as it is, also its line breaks.</param>
    /// <exception cref="ArgumentOutOfRangeException">The part is not in the text.</exception>
    /// <exception cref="ArgumentException">The text would have more than 2,147,483,647 characters.</exception>
    /// <exception cref="InvalidOperationException">
    /// The document belongs to another thread, its file is still read, or the current run cannot change it: it only reads, or has read the document before.
    /// </exception>
    public void Replace(int start, int length, ReadOnlySpan<char> text)
    {
        _textNews.VerifyAccess();
        VerifyIsReady();
        TextNode.VerifyRange(_root, start, length);
        if (length == 0 && text.IsEmpty)
        {
            return;
        }

        if ((long)TextNode.GetLength(_root) - length + text.Length > int.MaxValue)
        {
            throw new ArgumentException("The text would have more characters than an index can count.", nameof(text));
        }

        using (BeginStep())
        {
            Change(start, length, text);
        }
    }

    /// <summary>Makes all changes one step for <see cref="Undo"/>, until the returned value is disposed. Within another one it does nothing.</summary>
    /// <returns>What ends the step.</returns>
    /// <exception cref="InvalidOperationException">The document belongs to another thread, or its file is still read.</exception>
    public TextStep BeginStep()
    {
        BeginStep(EditKind.Other, default, default, default, 0);
        return new TextStep(this);
    }

    /// <summary>Replaces the whole text, forgets all steps, and takes it as saved.</summary>
    /// <param name="content">The text and how it was written.</param>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// The document belongs to another thread, its file is still read, a step is not ended, or the current run cannot change it: it only reads, or has read the document before.
    /// </exception>
    public void Load(TextContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        VerifyIsReady();
        BeginAgain(content);
    }

    /// <summary>Takes the last step back.</summary>
    /// <returns><see langword="false"/> when there is none.</returns>
    /// <exception cref="InvalidOperationException">
    /// The document belongs to another thread, its file is still read, a step is not ended, or the current run cannot change it: it only reads, or has read the document before.
    /// </exception>
    public bool Undo()
    {
        VerifyIsReady();
        return TryUndo(out _);
    }

    /// <summary>
    /// Takes the last step back as if it had never been. So <see cref="Redo()"/> does not bring it again, but what there was before it. It is for a step of the app that has failed, such as a
    /// replacement whose file cannot be written. Nothing may have changed since the step.
    /// </summary>
    /// <returns><see langword="false"/> when there is none.</returns>
    /// <exception cref="InvalidOperationException">
    /// The document belongs to another thread, its file is still read, a step is not ended, or the current run cannot change it: it only reads, or has read the document before.
    /// </exception>
    public bool TakeBack()
    {
        VerifyIsReady();
        return TryTakeBack(out _);
    }

    /// <summary>Does the step again that was taken back last.</summary>
    /// <returns><see langword="false"/> when there is none.</returns>
    /// <exception cref="InvalidOperationException">
    /// The document belongs to another thread, its file is still read, a step is not ended, or the current run cannot change it: it only reads, or has read the document before.
    /// </exception>
    public bool Redo()
    {
        VerifyIsReady();
        return TryRedo(out _);
    }

    /// <summary>Takes the text as it is now as the one that is saved, see <see cref="IsModified"/>.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread, or the current run cannot change it.</exception>
    public void MarkSaved() => MarkSaved(new TextContent(CurrentSnapshot, _format));

    /// <summary>Takes what the app has written itself as what is saved. The text and the <see cref="Format"/> that were changed meanwhile still are to be saved.</summary>
    /// <param name="content">What was written: a <see cref="CurrentSnapshot"/> of this document, with its format of then.</param>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The document belongs to another thread, or the current run cannot change it.</exception>
    public void MarkSaved(TextContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _textNews.VerifyAccess();

        // The next letter is a step of its own, so undo comes back to the text that is saved.
        _isStepOpen = false;
        var (root, format) = (content.Snapshot.Root, content.Format);
        if (!ReferenceEquals(_savedRoot, root) || _savedFormat != format)
        {
            BeginInfoChange();
            (_savedRoot, _savedFormat) = (root, format);
            EndInfoChange();
        }
    }

    /// <summary>Gets what has changed since a snapshot of this document, such as one that another thread has worked on.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="changes">The changes, one after the other. They are valid until the next one.</param>
    /// <returns><see langword="false"/> when the snapshot is not one of this document, or the document does not know the changes any more. Then all of the text has to be read again.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public bool TryGetChanges(TextSnapshot snapshot, out ReadOnlySpan<TextChange> changes)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (ReferenceEquals(snapshot.Document, this))
        {
            return TryGetChanges(snapshot.Version, out changes);
        }

        changes = default;
        return false;
    }

    /// <summary>Gets what has changed since the text had a version.</summary>
    /// <param name="version">The version from which to look.</param>
    /// <param name="changes">The changes, one after the other. They are valid until the next one.</param>
    /// <returns><see langword="false"/> when the document does not know them any more. Then all of the text has to be read again.</returns>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public bool TryGetChanges(int version, out ReadOnlySpan<TextChange> changes)
    {
        var count = Version - version;
        if (count < 0 || version < _firstChange)
        {
            changes = default;
            return false;
        }

        changes = CollectionsMarshal.AsSpan(_changes)[^count..];
        return true;
    }

    // ---- For an editor

    /// <summary>Begins a step. When it goes on with the last one, as the next letter of a word does, it becomes a part of it.</summary>
    /// <param name="kind">What the step does.</param>
    /// <param name="time">When.</param>
    /// <param name="before">The carets before it, for <see cref="Undo()"/>.</param>
    /// <param name="ranges">The parts that each letter replaces, in their order. Only for a kind that can go on.</param>
    /// <param name="textLength">What comes for each of them.</param>
    /// <param name="main">The index of the main caret.</param>
    internal void BeginStep(EditKind kind, TimeSpan time, ReadOnlySpan<EditorSelection> before, ReadOnlySpan<TextRange> ranges, int textLength, int main = 0)
    {
        _textNews.VerifyAccess();
        VerifyIsReady();
        if (_depth++ > 0)
        {
            return;
        }

        _extends = kind != EditKind.Other && CanExtend(kind, time, ranges, textLength);
        if (_extends)
        {
            return;
        }

        // From here on nobody changes the nodes of the root before.
        _owner = GetNewOwner();
        _step = new Step(_root, kind, new StepCarets(before.ToArray(), main)) { Time = time, OldLineBreak = _format.LineBreak };
    }

    /// <summary>Ends a step.</summary>
    /// <param name="after">The carets after it, for <see cref="Redo()"/>.</param>
    /// <param name="main">The index of the main one.</param>
    internal void EndStep(ReadOnlySpan<EditorSelection> after, int main = 0)
    {
        // An app can end its step a second time. Nothing is open then.
        if (_depth == 0 || --_depth > 0)
        {
            return;
        }

        if (_stepChanges.Count == 0 && (_step is null || _step.OldLineBreak == _format.LineBreak))
        {
            (_step, _extends) = (null, false);
            return;
        }

        var changes = CollectionsMarshal.AsSpan(_stepChanges);
        if (_extends)
        {
            _steps[_done - 1].Extend(changes, after, main);
        }
        else
        {
            _undone.Clear();
            _undone.AddRange(CollectionsMarshal.AsSpan(_steps)[_done..]);
            ForgetUndone();
            var step = _step!;
            (step.Changes, step.After, step.NewLineBreak) = (changes.ToArray(), new StepCarets(after.ToArray(), main), _format.LineBreak);
            _steps.Add(step);
            if (++_done > MaxSteps)
            {
                // Many at once: to take one away moves all others.
                _steps.RemoveRange(0, MaxSteps / 10);
                _done -= MaxSteps / 10;
            }

            _isStepOpen = step.Kind != EditKind.Other;
        }

        (_step, _extends) = (null, false);
        _stepChanges.Clear();
    }

    /// <summary>Lets the next letter begin another step, because a caret was moved.</summary>
    internal void CloseStep() => _isStepOpen = false;

    /// <summary>
    /// Changes the text as a part of the step that has made it, because the source of the text has answered with another one. So neither <see cref="Undo()"/> nor <see cref="Redo()"/> comes to the
    /// text that it has not taken. When nothing is left of the step, it is gone as if it had never been.
    /// </summary>
    /// <param name="start">Where the part begins that goes.</param>
    /// <param name="length">Its length.</param>
    /// <param name="text">What comes for it.</param>
    /// <param name="after">The carets after it, for <see cref="Redo()"/>.</param>
    /// <param name="main">The index of the main one.</param>
    internal void Answer(int start, int length, ReadOnlySpan<char> text, ReadOnlySpan<EditorSelection> after, int main)
    {
        _textNews.VerifyAccess();
        VerifyIsReady();
        TextNode.VerifyRange(_root, start, length);
        if (_depth > 0)
        {
            Change(start, length, text);
            return;
        }

        // Other steps can have the nodes of the text.
        _owner = GetNewOwner();
        Change(start, length, text);
        var change = _stepChanges[0];
        _stepChanges.Clear();

        // What was taken back began with the text that was not taken.
        ForgetUndone();
        if (_done == 0)
        {
            // It was the first text of all.
            return;
        }

        var step = _steps[_done - 1];
        var isOne = step.Changes.Length == 1;
        step.Changes = isOne ? [step.Changes[0].Join(change)] : [.. step.Changes, change];
        step.After = new StepCarets(after.ToArray(), main);
        _isStepOpen &= isOne;
        var whole = step.Changes[0];
        foreach (ref readonly var next in step.Changes.AsSpan(1))
        {
            whole = whole.Join(next);
        }

        if (whole.LengthDelta == 0 && TextNode.GetText(step.Root, whole.Start, whole.OldLength) == TextNode.GetText(_root, whole.Start, whole.NewLength))
        {
            // The same text. With its own nodes the document knows that it is the saved one.
            _root = step.Root;
            _steps.RemoveAt(--_done);
            _isStepOpen = false;
            BringUndoneBack();
        }
    }

    internal bool TryUndo(out StepCarets carets)
    {
        var isDone = Take(isUndo: true, out carets);
        _undone.Clear();
        return isDone;
    }

    internal bool TryTakeBack(out StepCarets carets)
    {
        if (!Take(isUndo: true, out carets))
        {
            return false;
        }

        ForgetUndone();
        BringUndoneBack();
        return true;
    }

    internal bool TryRedo(out StepCarets carets)
    {
        var isDone = Take(isUndo: false, out carets);
        _undone.Clear();
        return isDone;
    }

    // ---- The parts

    private static long GetNewOwner() => Interlocked.Increment(ref s_lastOwner);

    private TextNode? Read()
    {
        ReadText();
        return _root;
    }

    private void Change(int start, int length, ReadOnlySpan<char> text)
    {
        if (text.Length <= LongText)
        {
            var piece = Write(text);
            Change(start, length, text.IsEmpty ? default : new ReadOnlySpan<TextEntry>(in piece));
        }
        else
        {
            Change(start, length, TextChunk.CreatePieces(text));
        }
    }

    private void Change(int start, int length, ReadOnlySpan<TextEntry> pieces)
    {
        var (first, last) = (0, 0);
        if (_root is { } old)
        {
            // Before a \n that comes, a \r is only a half of a line break. So its line changes too.
            first = TextNode.GetLineIndex(old, start);
            last = length == 0 ? first : TextNode.GetLineIndex(old, start + length);
            first -= first > 0 && TextNode.GetCharacter(old, start - 1) == '\r' ? 1 : 0;
        }

        var (oldLength, oldLineCount) = (TextNode.GetLength(_root), TextNode.GetLineCount(_root));
        BeginTextChange();
        _root = TextNode.Replace(_root, start, length, pieces, _owner);
        var lineCount = last - first + 1;
        var change = new TextChange(start, length, TextNode.GetLength(_root) - oldLength + length, first, lineCount, lineCount + TextNode.GetLineCount(_root) - oldLineCount);
        Remember(change);
        _stepChanges.Add(change);
        EndTextChange();
    }

    private void ReadText()
    {
        _ = _textNews.Value;
        _isTextRead = true;
    }

    private void ReadInfo()
    {
        _ = _infoNews.Value;
        _isInfoRead = true;
    }

    /// <summary>Tells the runs that the text changes. It throws when it cannot, so it comes before the change.</summary>
    private void BeginTextChange()
    {
        _isTextRead = false;
        _textNews.Value = _textNews.Peek() + 1;
    }

    /// <summary>The new text is there. Who has read the old one meanwhile, such as an agent that follows the changes of an app, hears of it again.</summary>
    private void EndTextChange()
    {
        _snapshot = null;
        if (_isTextRead)
        {
            _textNews.Value = _textNews.Peek() + 1;
        }
    }

    /// <summary>The same for what has nothing to do with the text.</summary>
    private void BeginInfoChange()
    {
        _isInfoRead = false;
        _infoNews.Value = _infoNews.Peek() + 1;
    }

    private void EndInfoChange()
    {
        if (_isInfoRead)
        {
            _infoNews.Value = _infoNews.Peek() + 1;
        }
    }

    /// <summary>Remembers a change, which gives the text its next version.</summary>
    private void Remember(in TextChange change)
    {
        _version++;
        if (_changes.Count == MaxChanges)
        {
            _changes.RemoveRange(0, MaxChanges / 2);
            _firstChange += MaxChanges / 2;
        }

        _changes.Add(change);
    }

    /// <summary>Writes a short text behind the last one that was written.</summary>
    private TextEntry Write(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return default;
        }

        if (_open is null || _open.Room < text.Length)
        {
            _open = TextChunk.CreateOpen(Math.Max(text.Length, Math.Min((_open?.Length ?? 0) * 2, LargestOpenChunk)));
        }

        return _open.GetEntry(_open.Append(text), text.Length);
    }

    private bool CanExtend(EditKind kind, TimeSpan time, ReadOnlySpan<TextRange> ranges, int textLength)
    {
        if (!_isStepOpen || _done == 0 || _done < _steps.Count)
        {
            return false;
        }

        var step = _steps[_done - 1];
        if (step.Kind != kind || time - step.Time > LongestPause || step.Changes.Length != ranges.Length)
        {
            return false;
        }

        for (var i = 0; i < ranges.Length; i++)
        {
            var (last, range) = (step.Changes[i], ranges[i]);
            var goesOn = kind switch
            {
                EditKind.Typing => range.Length == 0 && range.Start == last.Start + last.NewLength,
                EditKind.Backspace => textLength == 0 && last.NewLength == 0 && range.End == last.Start,
                EditKind.Delete => textLength == 0 && last.NewLength == 0 && range.Start == last.Start,
                _ => false,
            };
            if (!goesOn)
            {
                return false;
            }
        }

        step.Time = time;
        return true;
    }

    private bool Take(bool isUndo, out StepCarets carets)
    {
        _textNews.VerifyAccess();
        if (_depth > 0)
        {
            throw new InvalidOperationException("A step of the document has begun and is not ended.");
        }

        if (isUndo ? _done == 0 : _done == _steps.Count)
        {
            carets = default;
            return false;
        }

        var step = _steps[isUndo ? _done - 1 : _done];
        var changesFormat = step.OldLineBreak != step.NewLineBreak;
        BeginTextChange();
        if (changesFormat)
        {
            BeginInfoChange();
        }

        if (isUndo)
        {
            for (var i = step.Changes.Length - 1; i >= 0; i--)
            {
                Remember(step.Changes[i].Invert());
            }
        }
        else
        {
            foreach (ref readonly var change in step.Changes.AsSpan())
            {
                Remember(change);
            }
        }

        // The step has the other text: the one before it, or the one after it when it was taken back.
        (_root, step.Root) = (step.Root, _root);
        _done += isUndo ? -1 : 1;
        _isStepOpen = false;
        if (changesFormat)
        {
            _format = _format with { LineBreak = isUndo ? step.OldLineBreak : step.NewLineBreak };
            EndInfoChange();
        }

        EndTextChange();
        carets = isUndo ? step.Before : step.After;
        return true;
    }

    /// <summary>The steps that were taken back cannot come again after another change.</summary>
    private void ForgetUndone() => _steps.RemoveRange(_done, _steps.Count - _done);

    /// <summary>The last step is gone, so what was taken back before it can be done again.</summary>
    private void BringUndoneBack()
    {
        _steps.AddRange(_undone);
        _undone.Clear();
    }

    /// <summary>After hot reload the app has made this document again, and somebody has written into the one from before. So this one goes on with its text and its steps.</summary>
    internal void TakeOver(TextDocument old)
    {
        BeginAgain(old._root, old._format);

        // Both have the nodes now, so nobody changes them in place.
        old._owner = GetNewOwner();
        (_savedRoot, _savedFormat) = (old._savedRoot, old._savedFormat);
        _steps.AddRange(old._steps);
        _done = old._done;

        // A step changes when it is taken back, so only one document can have it.
        old._steps.Clear();
        old._undone.Clear();
        (old._done, old._isStepOpen) = (0, false);
    }

    private void BeginAgain(TextContent content)
    {
        if (_depth > 0)
        {
            throw new InvalidOperationException("A step of the document has begun and is not ended.");
        }

        BeginAgain(content.Snapshot.Root, content.Format);
    }

    private void BeginAgain(TextNode? root, TextFormat format)
    {
        BeginInfoChange();
        BeginTextChange();
        (_root, _savedRoot, _format, _savedFormat, _open) = (root, root, format, format, null);
        _version++;
        _owner = GetNewOwner();
        _changes.Clear();
        _firstChange = _version;
        _steps.Clear();
        _undone.Clear();
        (_done, _isStepOpen) = (0, false);
        EndInfoChange();
        EndTextChange();
    }

    /// <summary>One step of undo.</summary>
    private sealed class Step(TextNode? root, EditKind kind, StepCarets before)
    {
        /// <summary>The text before the step, and after an undo the one after it.</summary>
        public TextNode? Root = root;

        public readonly EditKind Kind = kind;
        public readonly StepCarets Before = before;
        public StepCarets After;
        public TextChange[] Changes = [];
        public TimeSpan Time;

        /// <summary>What a new line has got before the step, and after it.</summary>
        public LineBreak OldLineBreak;
        public LineBreak NewLineBreak;

        /// <summary>Adds the next letter at each caret.</summary>
        public void Extend(ReadOnlySpan<TextChange> next, ReadOnlySpan<EditorSelection> after, int main)
        {
            // A change is told as if those before it were done. So the letters before it move it now.
            var (length, lines) = (0, 0);
            for (var i = 0; i < next.Length; i++)
            {
                var old = Changes[i];
                Changes[i] = (old with { Start = old.Start + length, FirstLineIndex = old.FirstLineIndex + lines }).Join(next[i]);
                length += next[i].LengthDelta;
                lines += next[i].LineDelta;
            }

            // The next letter needs no other array.
            var items = After.Length == after.Length ? After.Items! : new EditorSelection[after.Length];
            after.CopyTo(items);
            After = new StepCarets(items, main);
        }
    }
}

/// <summary>The carets before or after a step of a <see cref="TextDocument"/>. There are none when no editor has made it.</summary>
/// <param name="Items">The carets, in the order of the text.</param>
/// <param name="Main">The index of the main one.</param>
internal readonly record struct StepCarets(EditorSelection[]? Items, int Main)
{
    public ReadOnlySpan<EditorSelection> Span => Items;

    public int Length => Items?.Length ?? 0;

    public bool IsEmpty => Length == 0;
}

/// <summary>
/// Holds a step of undo open while an app makes several changes in a <see cref="TextDocument"/>. <see cref="TextDocument.BeginStep()"/> gives it, and a <see langword="using"/> ends it, also after
/// an exception.
/// </summary>
/// <example>
/// <code>
/// using (document.BeginStep())
/// {
///     document.Insert(0, "// Made by a tool\n");
///     document.Insert(document.Length, "\n");
/// }
/// </code>
/// </example>
public readonly struct TextStep : IDisposable
{
    private readonly TextDocument? _document;

    internal TextStep(TextDocument document) => _document = document;

    /// <summary>Ends the step. A second call does nothing, but within another step it ends that one.</summary>
    public void Dispose() => _document?.EndStep(default);
}
