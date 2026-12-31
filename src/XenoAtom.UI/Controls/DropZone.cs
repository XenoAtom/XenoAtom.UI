// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A place for files or other things that somebody drops. It says what it takes, and what happens with what is dragged now.</summary>
/// <remarks>
/// <para>With <see cref="TakeFiles(Action{FileList}, ReadOnlySpan{FileDialogFilter})"/> it also has a button that opens the dialog of the system, for somebody who does not drag.</para>
/// <para>While <see cref="ShowsContent"/> is set, it shows its <see cref="Content"/>, and its own words are in one line below it.</para>
/// <para>What somebody drags out of a list in its <see cref="Content"/> is in it already, so it does not take it again.</para>
/// <para>With <see cref="IsOverlay"/> it takes no room for itself, and is there only during a drag. So a whole window can be one.</para>
/// </remarks>
public sealed partial class DropZone : Control, IDropWatcher
{
    // How long it says that all is done, and how long a fault covers a content that somebody goes on to use.
    private static readonly TimeSpan s_doneTime = TimeSpan.FromSeconds(2.2);
    private static readonly TimeSpan s_faultTime = TimeSpan.FromSeconds(6);

    private readonly TextBlock _title;
    private readonly TextBlock _hint;
    private readonly Button _choose;
    private readonly ProgressBar _bar;
    private readonly Body _body;
    private ImmutableArray<FileDialogFilter> _filters = [];
    private Func<FileList, Task?>? _takeFiles;
    private UITimer? _done;

    // The work that runs now. What comes before all of it has ended belongs together: how many things have begun, how many are there, and why one has failed.
    private int _running;
    private int _begun;
    private int _added;

    // How many things of the app the drop has that comes now.
    private int _dropped;

    // Why the last work has failed, until something else is dropped, or for a moment over a content. A drag shows its own words meanwhile.
    private string? _failure;

    // Say for each target whether it takes something, before it is over the zone, or null when it does not know it.
    private readonly List<Func<DragData, bool?>> _offers = [];

    // What it says of files that do not fit, and the language of it.
    private (UIStrings Language, string Words)? _only;

    /// <summary>Initializes a new instance of the <see cref="DropZone"/> class.</summary>
    public DropZone()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        AddChild(_body = new Body(this));
        AddChild(_title = new TextBlock().TextAlign(() => ShowsContent && !IsOverlay ? TextAlign.Start : TextAlign.Center).Text(GetTitle));
        AddChild(_hint = new TextBlock { TextAlign = TextAlign.Center }.Text(GetHint));
        AddChild(_choose = new Button(new TextBlock().Text(() => UIStrings.Of(this).ChooseFiles)).Click(() => _ = Choose()).IsVisible(() => CanChoose && !IsOverlay && State is not DropZoneState.Working));
        AddChild(_bar = new ProgressBar().Value(() => Progress).IsVisible(() => !IsOverlay && State == DropZoneState.Working));
    }

    /// <summary>Initializes a new instance of the <see cref="DropZone"/> class.</summary>
    /// <param name="title">What somebody can do here, such as "Drop pictures here".</param>
    public DropZone(string? title) : this() => Title = title;

    /// <summary>Gets or sets what somebody can do here, such as "Drop pictures here". With <see cref="IsOverlay"/> it is seen only while something is above it, so it says what happens then, such as "Let go to open it".</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Title { get; set; }

    /// <summary>Gets or sets a quiet line below the title, such as "JPG or PNG, up to 20 MB".</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Hint { get; set; }

    /// <summary>Gets or sets the icon while nothing happens.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial IconData Icon { get; set; } = Icons.Upload;

    /// <summary>Gets or sets how much of the work is done, from 0 to 1, or <see langword="null"/> when nobody knows. It is shown while the work runs.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double? Progress { get; set; }

    /// <summary>Gets or sets whether there is something in it: then it shows <see cref="Content"/>, and its own words are small.</summary>
    [Bindable]
    public partial bool ShowsContent { get; set; }

    /// <summary>Gets or sets whether the content fills it all the time, as if the zone were not there. Its own words lie over the content only while something is dragged over it.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool IsOverlay { get; set; }

    /// <summary>Gets what it shows now.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial DropZoneState State { get; private set; }

    [Bindable(Kind = PropertyKind.Content)]
    private partial bool CanChoose { get; set; }

    // How many things are dragged or have been taken, or 0 when nobody knows, and why they are refused.
    [Bindable(Kind = PropertyKind.Content)]
    private partial int Count { get; set; }

    [Bindable(Kind = PropertyKind.Content)]
    private partial string? Reason { get; set; }

    /// <summary>Gets or sets what it shows while <see cref="ShowsContent"/> or <see cref="IsOverlay"/> is set, such as a list of what was dropped.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => _body.Held;
        set => _body.Hold(value);
    }

    /// <summary>Gets the visual with the content. A renderer gives it its place and draws it.</summary>
    public Visual ContentPart => _body;

    /// <summary>Gets the visual with the title, or with what happens now.</summary>
    public Visual TitlePart => _title;

    /// <summary>Gets the visual with the hint.</summary>
    public Visual HintPart => _hint;

    /// <summary>Gets the button that opens the dialog for files.</summary>
    public Visual ChoosePart => _choose;

    /// <summary>Gets the bar that shows how much of the work is done.</summary>
    public Visual ProgressPart => _bar;

    /// <summary>Takes files, from another app, from the dialog of the system and from the clipboard.</summary>
    /// <remarks>It asks for a copy, because the source of a move would remove the files. When the source allows only a move, it takes them all or none.</remarks>
    /// <param name="take">Called with those that fit the filters. The message of an exception is shown.</param>
    /// <param name="filters">What it takes. Without any it takes all files.</param>
    /// <returns>This control.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="take"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">One of <paramref name="filters"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">It takes files already.</exception>
    public DropZone TakeFiles(Action<FileList> take, params ReadOnlySpan<FileDialogFilter> filters)
    {
        ArgumentNullException.ThrowIfNull(take);
        return Add(
            files =>
            {
                take(files);
                return null;
            },
            filters,
            canMove: true);
    }

    /// <summary>Takes files, from another app, from the dialog of the system and from the clipboard, and shows that it works until all is done.</summary>
    /// <remarks>It asks for a copy, because the source of a move would remove the files before the work is done. What the source allows only to move is refused.</remarks>
    /// <param name="take">Called with those that fit the filters. It can set <see cref="Progress"/> while it runs. The message of an exception is shown.</param>
    /// <param name="filters">What it takes. Without any it takes all files.</param>
    /// <returns>This control.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="take"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">One of <paramref name="filters"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">It takes files already.</exception>
    public DropZone TakeFiles(Func<FileList, Task> take, params ReadOnlySpan<FileDialogFilter> filters)
    {
        ArgumentNullException.ThrowIfNull(take);
        return Add(take, filters, canMove: false);
    }

    /// <param name="take">Takes them, and returns the work that is left.</param>
    /// <param name="filters">What it takes.</param>
    /// <param name="canMove">Whether all is done when <paramref name="take"/> returns, so that the source can remove what it lets nobody copy.</param>
    private DropZone Add(Func<FileList, Task?> take, ReadOnlySpan<FileDialogFilter> filters, bool canMove)
    {
        if (_takeFiles is not null)
        {
            throw new InvalidOperationException($"{this} takes files already.");
        }

        foreach (var filter in filters)
        {
            if (filter is null)
            {
                throw new ArgumentException("A filter is null.", nameof(filters));
            }
        }

        (_takeFiles, _filters, CanChoose) = (take, [.. filters], true);
        _offers.Add(data => data.Find<FileList>() is { } found ? Takes(found, data.Allowed) && (canMove || (data.Allowed & DropEffect.Copy) != 0) : null);
        DragParts.Get(this).AddTarget(new ZoneTarget<FileList>(
            this,
            (e, files) =>
            {
                if (files is not null && !Takes(files, e.Allowed))
                {
                    e.Refuse(GetOnly());
                }
                else if (!canMove || (e.Allowed & DropEffect.Copy) != 0)
                {
                    e.Effect = DropEffect.Copy;
                }
            },
            (e, files) =>
            {
                var some = Filter(files);
                Begin(e, () => take(some), some.Count);
            }), this);
        return this;

        // Without a copy the source removes all of them, so it takes all or none.
        bool Takes(FileList files, DropEffect allowed) => CountFits(files) is > 0 and var count && (count == files.Count || (allowed & DropEffect.Copy) != 0);
    }

    /// <summary>Takes something of the app that somebody drags with <c>Drag</c> or <c>DragItems</c>, or a text.</summary>
    /// <typeparam name="TData">What it takes.</typeparam>
    /// <param name="take">Called with what was dropped. The message of an exception is shown.</param>
    /// <returns>This control.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="take"/> is <see langword="null"/>.</exception>
    public DropZone Take<TData>(Action<TData> take)
        where TData : class
        => Take(take, static _ => null);

    /// <summary>Takes something of the app that somebody drags with <c>Drag</c> or <c>DragItems</c>, or a text.</summary>
    /// <typeparam name="TData">What it takes.</typeparam>
    /// <param name="take">Called with what was dropped. The message of an exception is shown.</param>
    /// <param name="refuse">Says in a few words why it does not take it, such as "Only pictures", or returns <see langword="null"/> when it does. It is called for each move of the pointer.</param>
    /// <returns>This control.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public DropZone Take<TData>(Action<TData> take, Func<TData, string?> refuse)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(refuse);
        _offers.Add(data => data.Find<TData>() is { } found ? refuse(found) is null : null);
        DragParts.Get(this).AddTarget(new ZoneTarget<TData>(
            this,
            (e, data) =>
            {
                if (data is not null && refuse(data) is { } reason)
                {
                    e.Refuse(string.IsNullOrWhiteSpace(reason) ? UIStrings.Of(this).NotTaken : reason);
                }
            },
            (e, data) => Begin(
                e,
                () =>
                {
                    take(data);
                    return null;
                },
                _dropped)), this);
        return this;
    }

    /// <inheritdoc/>
    void IDropWatcher.OnDrag(DropStage stage, DragData? data, string? reason)
    {
        if (_running > 0)
        {
            return;
        }

        if (stage == DropStage.None)
        {
            if (Bind.State.Peek() is DropZoneState.Offered or DropZoneState.Over or DropZoneState.Refused)
            {
                Settle();
            }

            return;
        }

        if (stage == DropStage.Offered && data is not null && _offers.Count > 0 && !WouldTake(data))
        {
            // It would not take it, so it does not ask for it.
            Settle();
            return;
        }

        _done?.Stop();
        Count = data is null ? 0 : _takeFiles is not null && data.Find<FileList>() is { } files ? CountFits(files) : data.Rows?.Count ?? 1;
        Reason = reason;
        State = stage switch
        {
            DropStage.Over => DropZoneState.Over,
            DropStage.Refused => DropZoneState.Refused,
            _ => DropZoneState.Offered,
        };
    }

    /// <inheritdoc/>
    void IDropWatcher.OnRefused(string reason)
    {
        if (_running == 0)
        {
            (Reason, State) = (reason, DropZoneState.Refused);
            RestAfter(s_doneTime);
        }
    }

    /// <inheritdoc/>
    RectF64 IDropWatcher.FindWords() => new(_title.GetPositionInWindow(), _title.Bind.Size.Peek());

    /// <inheritdoc/>
    Func<RectF64?> IDropWatcher.WatchLanding()
    {
        var watched = _body.Held is null ? null : FindList(_body.Held);
        var findNew = watched?.WatchNew();
        return () =>
        {
            // In a list that was not made yet, the last row is new. In another one it can be that nothing has come, or comes later.
            if (_body.Held is { SystemWindow: not null } held && (watched ?? FindList(held)) is { RowCount: > 0 } list
                && (findNew is null ? (list.RowCount - 1, 1) : findNew()) is var (first, count))
            {
                list.Rows.MarkLanded(first, count);
                return list.FindInWindow(first);
            }

            var center = new RectF64(this.GetPositionInWindow(), Bind.Size.Peek()).Center;
            return new RectF64(center, center);
        };

        static ItemsView? FindList(Visual visual)
        {
            if (visual is ItemsView list)
            {
                return list;
            }

            foreach (var child in visual.UntrackedChildren)
            {
                if (FindList(child) is { } found)
                {
                    return found;
                }
            }

            return null;
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetDropZone(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        (semantics.Role, semantics.Name, semantics.Help) = ShowsWords ? (Role.Group, Title, Hint) : (Role.Group, null, null);
        semantics.States |= State == DropZoneState.Working ? SemanticStates.Busy : SemanticStates.None;
    }

    /// <summary>Gets whether its own words are there, and not only the content.</summary>
    private bool ShowsWords => !IsOverlay || State is DropZoneState.Over or DropZoneState.Refused or DropZoneState.Failed;

    /// <inheritdoc/>
    // They keep their places, so that the picture in the hand is off them from the first move on.
    internal override bool ShowsChild(Visual child)
        => ReferenceEquals(child, _title) ? ShowsWords : !ReferenceEquals(child, _hint) || (ShowsWords && (IsOverlay || !ShowsContent));

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        if (_done is { IsRunning: true })
        {
            _done.Stop();
            Rest();
        }
    }

    /// <summary>Gets whether something is dragged that is in the zone already.</summary>
    private bool IsOwn(DragData? data)
    {
        var visual = data?.Rows?.View;
        while (visual is not null && !ReferenceEquals(visual, this))
        {
            visual = visual.Parent;
        }

        return visual is not null;
    }

    private string? GetTitle()
    {
        var words = UIStrings.Of(this);
        return State switch
        {
            DropZoneState.Over when IsOverlay && Title is { Length: > 0 } title => title,
            DropZoneState.Over => Count > 0 ? UIText.FillCount(words.GetDropCount(Count), Count) : words.DropHere,
            DropZoneState.Refused => Reason ?? words.NotTaken,
            DropZoneState.Working => UIText.FillCount(words.GetAddingCount(Count), Count),
            DropZoneState.Done => UIText.FillCount(words.GetAddedCount(Count), Count),
            DropZoneState.Failed => Reason,
            _ => Title,
        };
    }

    private string? GetHint() => State is DropZoneState.Working or DropZoneState.Done ? null : Hint;

    /// <summary>Gets whether it takes something, as the first target that knows it says.</summary>
    private bool WouldTake(DragData data)
    {
        foreach (var offer in _offers)
        {
            if (offer(data) is { } takes)
            {
                return takes;
            }
        }

        return false;
    }

    private FileList Filter(FileList files) => CountFits(files) == files.Count ? files : new FileList(files.Where(Fits));

    /// <summary>Counts the files that fit the filters. It is asked for each move, so it makes nothing.</summary>
    private int CountFits(FileList files)
    {
        var count = 0;
        for (var i = 0; i < files.Count; i++)
        {
            count += Fits(files[i]) ? 1 : 0;
        }

        return count;
    }

    private bool Fits(FileGrant file)
    {
        var name = file.Name;
        foreach (var filter in _filters)
        {
            if (filter.Extensions.IsEmpty)
            {
                return true;
            }

            foreach (var extension in filter.Extensions)
            {
                var end = extension.AsSpan().TrimStart('.');
                if (name.Length > end.Length && name[name.Length - end.Length - 1] == '.' && name.AsSpan().EndsWith(end, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return _filters.IsEmpty;
    }

    /// <summary>Gets what it says of files that do not fit.</summary>
    private string GetOnly()
    {
        var language = UIStrings.Of(this);
        if (_only is not var (known, words) || !ReferenceEquals(known, language))
        {
            words = language.GetOnly(string.Join(", ", _filters.Select(static filter => filter.Name)));
            _only = (language, words);
        }

        return words;
    }

    private async Task Choose()
    {
        var window = SystemWindow;
        FileList files;
        try
        {
            files = await FileDialog.OpenSeveralAsync(this, _filters.AsSpan());
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Begin(null, () => Task.FromException(exception), 0);
            return;
        }

        // The zone can have gone meanwhile, and a dialog of the system can let somebody choose another kind of file.
        if (ReferenceEquals(SystemWindow, window) && files.Count > 0 && Filter(files) is { Count: > 0 } some)
        {
            Begin(null, () => _takeFiles!(some), some.Count);
        }
    }

    /// <summary>Lets the app take something, and shows it.</summary>
    /// <param name="e">The drop, or <see langword="null"/> for the dialog.</param>
    /// <param name="take">Takes it, and returns the work that is left, or <see langword="null"/> when all is done.</param>
    /// <param name="count">How many things it is about.</param>
    private void Begin(DropEvent? e, Func<Task?> take, int count)
    {
        _done?.Stop();
        if (_running == 0)
        {
            (_begun, _added, _failure) = (0, 0, null);
        }

        Task? work;
        try
        {
            work = take();
        }
        catch (Exception exception)
        {
            // The source keeps what nobody has got.
            e?.Effect = DropEffect.None;
            work = Task.FromException(exception);
        }

        if (work is null)
        {
            _added += count;
            End();
        }
        else
        {
            _ = WaitAsync(work, count);
        }
    }

    /// <summary>Shows some work until it ends.</summary>
    private async Task WaitAsync(Task work, int count)
    {
        _running++;
        _begun += count;
        (Count, State) = (_begun, DropZoneState.Working);
        try
        {
            await work;
            _added += count;
        }
        catch (OperationCanceledException)
        {
            // Somebody wanted it, so there is nothing to say.
        }
        catch (Exception exception)
        {
            _failure = exception.Message;
        }

        _running--;
        End();
    }

    /// <summary>Some work has ended. When it was the last one, the zone says what has come of all of it.</summary>
    private void End()
    {
        if (_running > 0)
        {
            return;
        }

        if (_failure is not null || _added == 0)
        {
            Settle();
            if (_failure is not null)
            {
                SystemWindow?.Announce(_failure, isUrgent: true);
            }

            return;
        }

        (Count, State) = (_added, DropZoneState.Done);
        SystemWindow?.Announce(UIText.FillCount(UIStrings.Of(this).GetAddedCount(_added), _added));
        RestAfter(s_doneTime);
    }

    /// <summary>Shows what there is without a drag and without work.</summary>
    private void Settle()
    {
        (Reason, State) = (_failure, _failure is null ? DropZoneState.Rest : DropZoneState.Failed);
        if (_failure is not null && Bind.IsOverlay.Peek())
        {
            RestAfter(s_faultTime);
        }
    }

    /// <summary>Shows for some time what it shows now.</summary>
    private void RestAfter(TimeSpan time)
    {
        if (SystemWindow is null)
        {
            Rest();
            return;
        }

        _done ??= new UITimer(time, Rest);
        _done.Interval = time;
        _done.Start();
    }

    /// <summary>The time is over. A fault stays, but not over a content that somebody uses.</summary>
    private void Rest()
    {
        _failure = Bind.IsOverlay.Peek() ? null : _failure;
        Settle();
    }

    private sealed class ZoneTarget<TData>(DropZone owner, Action<DropEvent, TData?> over, Action<DropEvent, TData> drop) : DropTarget<TData>(over, drop)
        where TData : class
    {
        public override bool TryFind(DragData? data, out object? content)
        {
            content = null;
            return !owner.IsOwn(data) && base.TryFind(data, out content);
        }

        public override void Drop(DropEvent e, DragData data, object content)
        {
            owner._dropped = data.Rows?.Count ?? 1;
            base.Drop(e, data, content);
        }
    }

    private sealed class Body(DropZone owner) : Structure
    {
        public Visual? Held { get; private set; }

        public void Hold(Visual? content)
        {
            if (ReferenceEquals(content, Held))
            {
                return;
            }

            if (content?.Parent is not null)
            {
                throw new InvalidOperationException($"{content} is in a visual already.");
            }

            Held = content;
            InvalidateContent();
        }

        /// <inheritdoc/>
        internal override void UpdateContent() => SetContent(owner.ShowsContent || owner.IsOverlay ? Held : null);
    }
}
