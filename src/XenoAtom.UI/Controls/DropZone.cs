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
    // How long it says that all is done.
    private static readonly TimeSpan s_doneTime = TimeSpan.FromSeconds(2.2);

    private readonly TextBlock _title;
    private readonly TextBlock _hint;
    private readonly Button _choose;
    private readonly ProgressBar _bar;
    private readonly Body _body;
    private ImmutableArray<FileDialogFilter> _filters = [];
    private Func<FileList, Task?>? _takeFiles;
    private UITimer? _done;
    private int _running;

    // Say for all targets why something is not taken, before it is over the zone.
    private readonly List<Func<DragData, string?>> _refusals = [];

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

    /// <summary>Gets or sets what it shows while <see cref="ShowsContent"/> is set, such as a list of what was dropped.</summary>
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
    /// <param name="take">Called with those that fit the filters.</param>
    /// <param name="filters">What it takes. Without any it takes all files.</param>
    /// <returns>This control.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="take"/> is <see langword="null"/>.</exception>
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
            filters);
    }

    /// <summary>Takes files, from another app, from the dialog of the system and from the clipboard, and shows that it works until all is done.</summary>
    /// <param name="take">Called with those that fit the filters. It can set <see cref="Progress"/> while it runs.</param>
    /// <param name="filters">What it takes. Without any it takes all files.</param>
    /// <returns>This control.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="take"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">It takes files already.</exception>
    public DropZone TakeFiles(Func<FileList, Task> take, params ReadOnlySpan<FileDialogFilter> filters)
    {
        ArgumentNullException.ThrowIfNull(take);
        return Add(take, filters);
    }

    private DropZone Add(Func<FileList, Task?> take, ReadOnlySpan<FileDialogFilter> filters)
    {
        if (_takeFiles is not null)
        {
            throw new InvalidOperationException($"{this} takes files already.");
        }

        (_takeFiles, _filters, CanChoose) = (take, [.. filters], true);
        _refusals.Add(data => data.Find<FileList>() is { } found && Filter(found).Count > 0 ? null : "");
        DragParts.Get(this).AddTarget(new ZoneTarget<FileList>(
            this,
            (e, files) =>
            {
                if (files is not null && Filter(files).Count == 0)
                {
                    e.Refuse(UIStrings.Of(this).GetOnly(string.Join(", ", _filters.Select(static filter => filter.Name))));
                }
            },
            (_, files) =>
            {
                var some = Filter(files);
                Finish(take(some), some.Count);
            }), this);
        return this;
    }

    /// <summary>Takes something of the app that somebody drags with <c>Drag</c> or <c>DragItems</c>, or a text.</summary>
    /// <typeparam name="TData">What it takes.</typeparam>
    /// <param name="take">Called with what was dropped.</param>
    /// <returns>This control.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="take"/> is <see langword="null"/>.</exception>
    public DropZone Take<TData>(Action<TData> take)
        where TData : class
        => Take(take, static _ => null);

    /// <summary>Takes something of the app that somebody drags with <c>Drag</c> or <c>DragItems</c>, or a text.</summary>
    /// <typeparam name="TData">What it takes.</typeparam>
    /// <param name="take">Called with what was dropped.</param>
    /// <param name="refuse">Says in a few words why it does not take it, such as "Only pictures", or returns <see langword="null"/> when it does. It is called for each move of the pointer.</param>
    /// <returns>This control.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public DropZone Take<TData>(Action<TData> take, Func<TData, string?> refuse)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(refuse);
        _refusals.Add(data => data.Find<TData>() is { } found ? refuse(found) : "");
        DragParts.Get(this).AddTarget(new ZoneTarget<TData>(
            this,
            (e, data) =>
            {
                if (data is not null && refuse(data) is { } reason)
                {
                    e.Refuse(reason);
                }
            },
            (_, data) =>
            {
                var count = Math.Max(1, Bind.Count.Peek());
                take(data);
                Finish(null, count);
            }), this);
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
                State = DropZoneState.Rest;
            }

            return;
        }

        if (stage == DropStage.Offered && data is not null && _refusals.Count > 0 && _refusals.TrueForAll(refuse => refuse(data) is not null))
        {
            // It would not take it, so it does not ask for it.
            State = DropZoneState.Rest;
            return;
        }

        _done?.Stop();
        Count = data is null ? 0 : _takeFiles is not null && data.Find<FileList>() is { } files ? Filter(files).Count : data.Rows?.Count ?? 1;
        Reason = reason;
        State = stage switch
        {
            DropStage.Over => DropZoneState.Over,
            DropStage.Refused => DropZoneState.Refused,
            _ => DropZoneState.Offered,
        };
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
            // A list that was not made yet has only new rows.
            if (_body.Held is { SystemWindow: not null } held && (watched ?? FindList(held)) is { } list)
            {
                var (first, count) = findNew?.Invoke() ?? (list.RowCount - 1, 1);
                if (first >= 0)
                {
                    list.Rows.MarkLanded(first, count);
                }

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
        (semantics.Role, semantics.Name, semantics.Help) = (Role.Group, Title, Hint);
        semantics.States |= State == DropZoneState.Working ? SemanticStates.Busy : SemanticStates.None;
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

    private FileList Filter(FileList files)
    {
        var filters = _filters;
        return filters.IsEmpty || files.All(Fits) ? files : new FileList(files.Where(Fits));

        bool Fits(FileGrant file) => filters.Any(filter => filter.Extensions.IsEmpty || filter.Extensions.Any(extension => file.Name.EndsWith("." + extension.TrimStart('.'), StringComparison.OrdinalIgnoreCase)));
    }

    private async Task Choose()
    {
        FileList files;
        try
        {
            files = await FileDialog.OpenSeveralAsync(this, _filters.AsSpan());
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Fail(exception);
            return;
        }

        // A dialog of the system can let somebody choose another kind of file.
        if (files.Count > 0 && Filter(files) is { Count: > 0 } some)
        {
            await FinishAsync(_takeFiles!(some), some.Count);
        }
    }

    private void Finish(Task? work, int count) => _ = FinishAsync(work, count);

    /// <summary>Shows the work until it ends, and then that it is done.</summary>
    /// <param name="work">The work, or <see langword="null"/> when it is done already.</param>
    /// <param name="count">How many things it is about.</param>
    private async Task FinishAsync(Task? work, int count)
    {
        _done?.Stop();
        if (work is not null)
        {
            _running++;
            (Count, State) = (count, DropZoneState.Working);
            try
            {
                await work;
            }
            catch (OperationCanceledException)
            {
                State = DropZoneState.Rest;
                return;
            }
            catch (Exception exception)
            {
                Fail(exception);
                return;
            }
            finally
            {
                _running--;
            }

            if (_running > 0)
            {
                // More has come meanwhile, and is not done yet.
                return;
            }
        }

        (Count, State) = (count, DropZoneState.Done);
        SystemWindow?.Announce(UIText.FillCount(UIStrings.Of(this).GetAddedCount(count), count));
        _done ??= new UITimer(s_doneTime, () => State = DropZoneState.Rest);
        _done.Start();
    }

    private void Fail(Exception exception)
    {
        (Reason, State) = (exception.Message, DropZoneState.Failed);
        SystemWindow?.Announce(exception.Message, isUrgent: true);
    }

    private sealed class ZoneTarget<TData>(DropZone owner, Action<DropEvent, TData?> over, Action<DropEvent, TData> drop) : DropTarget<TData>(over, drop)
        where TData : class
    {
        public override bool TryFind(DragData? data, out object? content)
        {
            content = null;
            return !owner.IsOwn(data) && base.TryFind(data, out content);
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
