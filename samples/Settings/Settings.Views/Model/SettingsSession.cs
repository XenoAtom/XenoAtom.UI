// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Words;

namespace Settings.Model;

/// <summary>A change that can be taken back.</summary>
/// <param name="Group">The group.</param>
/// <param name="Edits">What has changed.</param>
/// <param name="Inverse">What brings the old values back.</param>
public sealed record UndoStep(GroupEditor Group, IReadOnlyList<SettingEdit> Edits, IReadOnlyList<SettingEdit> Inverse)
{
    /// <summary>Gets the paths of the passwords that were saved with it. They cannot be brought back, but they go away with their entry.</summary>
    internal IReadOnlyList<string> Passwords { get; init; } = [];
}

/// <summary>A setting that a search has found.</summary>
/// <param name="Group">The group.</param>
/// <param name="Setting">The setting, or <see langword="null"/> for the group itself.</param>
/// <param name="Title">The title.</param>
/// <param name="Place">Where it is, such as the title of the group.</param>
public sealed record FoundSetting(GroupEditor Group, Setting? Setting, string Title, string Place);

/// <summary>All settings of a source while the view is open, with what can be taken back.</summary>
public sealed partial class SettingsSession : IDisposable
{
    private const int MaxFound = 20;

    // How long a change stays unseen at most when nobody has told of it.
    private static readonly TimeSpan s_step = TimeSpan.FromSeconds(2);

    private readonly BindableList<UndoStep> _undo = [];
    private readonly BindableList<UndoStep> _redo = [];
    private readonly CancellationTokenSource _end = new();
    private bool _isUndoing;
    private bool _isWatched;
    private bool _isStepping;

    /// <summary>Initializes a new instance of the <see cref="SettingsSession"/> class.</summary>
    /// <param name="source">Where the settings come from.</param>
    /// <param name="words">The words of the view.</param>
    /// <param name="timeProvider">The clock, as in <c>Application.TimeProvider</c>.</param>
    public SettingsSession(ISettingsSource source, SettingsWords words, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(timeProvider);
        (Source, Words, TimeProvider) = (source, words, timeProvider);
    }

    /// <summary>Occurs when a change is saved that somebody can take back.</summary>
    public event Action<UndoStep>? Saved;

    /// <summary>Occurs with a text that somebody has to know at once, also who does not see the page.</summary>
    public event Action<GroupEditor, string>? NoticeGiven;

    /// <summary>Occurs when the source has said what counts for a group now.</summary>
    public event Action<GroupEditor>? StateChanged;

    /// <summary>Gets or sets who decides whether the answer to a question counts, at the moment when it is given. By default each one does.</summary>
    public Func<bool>? AcceptsAnswer { get; set; }

    /// <summary>Gets the source.</summary>
    public ISettingsSource Source { get; }

    /// <summary>Gets or sets the words. Everything that shows one follows.</summary>
    [Bindable]
    public partial SettingsWords Words { get; set; }

    /// <summary>Gets the groups, in the order of the source.</summary>
    public BindableList<GroupEditor> Groups { get; } = [];

    /// <summary>Gets why the source cannot say which groups there are, or <see langword="null"/>.</summary>
    [Bindable]
    public partial string? Failure { get; private set; }

    /// <summary>Gets whether the groups are read now.</summary>
    [Bindable]
    public partial bool IsLoading { get; private set; }

    /// <summary>Gets or sets whether somebody can see the settings. Otherwise no timer runs, and only the source itself tells of a change.</summary>
    public bool IsWatched
    {
        get => _isWatched;
        set
        {
            if (value && !_isWatched)
            {
                Source.Refresh();
            }

            _isWatched = value;
            Step();
        }
    }

    /// <summary>Gets whether there is something that is not saved.</summary>
    public bool IsChanged => Groups.Any(static group => group.IsChanged);

    /// <summary>Gets the change that <see cref="UndoAsync"/> takes back, or <see langword="null"/>.</summary>
    public UndoStep? NextUndo => _undo.Count == 0 ? null : _undo[^1];

    /// <summary>Gets the change that <see cref="RedoAsync"/> makes again, or <see langword="null"/>.</summary>
    public UndoStep? NextRedo => _redo.Count == 0 ? null : _redo[^1];

    /// <summary>Gets the clock.</summary>
    internal TimeProvider TimeProvider { get; }

    /// <summary>Reads which groups there are, and begins to read each.</summary>
    /// <returns>A task that ends when the groups are known. A failure is in <see cref="Failure"/>.</returns>
    public async Task LoadAsync()
    {
        if (IsLoading || Groups.Count > 0)
        {
            return;
        }

        IsLoading = true;
        Failure = null;
        try
        {
            var groups = await Source.ListAsync(_end.Token);
            _end.Token.ThrowIfCancellationRequested();
            foreach (var group in groups)
            {
                Groups.Add(new GroupEditor(this, group));
            }

            foreach (var group in Groups)
            {
                group.Watch();
            }
        }
        catch (OperationCanceledException) when (_end.IsCancellationRequested)
        {
        }
        catch (SettingsException exception)
        {
            Failure = exception.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Takes the last change back. This is a change like each other one, so the source can ask whether the values work.</summary>
    /// <returns>A task that ends when it has ended. What goes wrong is a notice of the group.</returns>
    public Task UndoAsync() => StepAsync(_undo, _redo, isUndo: true);

    /// <summary>Makes the change again that was taken back last.</summary>
    /// <returns>A task that ends when it has ended.</returns>
    public Task RedoAsync() => StepAsync(_redo, _undo, isUndo: false);

    /// <summary>Finds settings by their title, their help and their name.</summary>
    /// <param name="text">What somebody has written. Each word has to be somewhere.</param>
    /// <returns>The settings. Those with the text in the title come first.</returns>
    public IReadOnlyList<FoundSetting> Search(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return [];
        }

        var found = new List<(int Rank, FoundSetting Item)>();
        foreach (var group in Groups)
        {
            var title = Words.GetGroupTitle(group);
            Add(group, null, title, group.Section ?? "", $"{Words.GetGroupHelp(group)} {group.Name}");
            foreach (var setting in group.GetAll())
            {
                // A row of a list has the title of the list.
                if (setting is not EntrySetting && group.Find(setting.Path) == setting)
                {
                    var entry = SettingPath.GetParent(setting.Path) is { Length: > 0 } parent ? $"{title} · {SettingPath.Split(parent)[^1]}" : title;
                    Add(group, setting, Words.GetTitle(setting), entry, $"{Words.GetHelp(setting)} {setting.Node.Name}");
                }
            }
        }

        return [.. found.OrderBy(static item => item.Rank).Take(MaxFound).Select(static item => item.Item)];

        void Add(GroupEditor group, Setting? setting, string title, string place, string rest)
        {
            var compare = Words.Language.CompareInfo;
            if (parts.All(part => Contains(title, part)))
            {
                found.Add((compare.IsPrefix(title, parts[0], System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) ? 0 : 1, new FoundSetting(group, setting, title, place)));
            }
            else if (parts.All(part => Contains(title, part) || Contains(rest, part) || Contains(place, part)))
            {
                found.Add((2, new FoundSetting(group, setting, title, place)));
            }

            bool Contains(string where, string part) => compare.IndexOf(where, part, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
        }
    }

    /// <summary>Ends all work with the source, and wipes all passwords.</summary>
    public void Dispose()
    {
        _end.Cancel();
        foreach (var group in Groups)
        {
            group.Dispose();
        }
    }

    internal void TellState(GroupEditor group) => StateChanged?.Invoke(group);

    internal void Tell(GroupEditor group, string text) => NoticeGiven?.Invoke(group, text);

    internal void AddUndo(UndoStep step)
    {
        // A password cannot be brought back, so a change with nothing else is no step.
        if (step.Inverse.Count > 0)
        {
            _undo.Add(step);
            _redo.Clear();
        }

        Saved?.Invoke(step);
    }

    /// <summary>Lets the source look for changes that nobody has told, while somebody can see the settings.</summary>
    private async void Step()
    {
        if (_isStepping)
        {
            return;
        }

        _isStepping = true;
        while (_isWatched && !_end.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(s_step, TimeProvider, _end.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (_isWatched)
            {
                Source.Refresh();
            }
        }

        _isStepping = false;
    }

    private async Task StepAsync(BindableList<UndoStep> from, BindableList<UndoStep> to, bool isUndo)
    {
        if (_isUndoing || from.Count == 0 || from[^1].Group.IsSaving)
        {
            return;
        }

        _isUndoing = true;
        var step = from[^1];
        try
        {
            await step.Group.StepAsync(step, isUndo, () =>
            {
                from.Remove(step);
                to.Add(step);
            }, () => from.Remove(step));
        }
        finally
        {
            _isUndoing = false;
        }

        await step.Group.SaveWaitingAsync();
    }
}
