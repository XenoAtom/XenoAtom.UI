// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Words;

namespace Settings.Model;

/// <summary>What a group tells about its last save or its source. It stays until it is solved.</summary>
public enum GroupNoticeKind
{
    /// <summary>Some values are wrong. The notice leads to them.</summary>
    CheckValues,

    /// <summary>Somebody else has changed the same settings.</summary>
    Conflict,

    /// <summary>The save did not work, and nothing has happened.</summary>
    Failed,

    /// <summary>The connection was lost during the save, and nobody knows what has become of it.</summary>
    Lost,

    /// <summary>The source has put the old values back.</summary>
    Undone,

    /// <summary>The source cannot be read.</summary>
    Unreachable,
}

/// <summary>A notice of a group.</summary>
/// <param name="Kind">What it is about.</param>
/// <param name="Reason">What the source says, or <see langword="null"/>.</param>
public sealed record GroupNotice(GroupNoticeKind Kind, string? Reason = null);

/// <summary>How far the save of a group is.</summary>
public enum SaveProgress
{
    /// <summary>Nothing is saved now.</summary>
    None,

    /// <summary>The source works on it.</summary>
    Working,

    /// <summary>The new values are tried, and somebody has to keep them.</summary>
    NeedsConfirmation,
}

/// <summary>A group of settings while somebody changes it: it reads the source, saves, and keeps what is not saved through every failure.</summary>
/// <remarks>All of it belongs to the UI thread.</remarks>
public sealed partial class GroupEditor : IDisposable
{
    // How often a save is tried again by itself when somebody else has changed other settings meanwhile.
    private const int MaxAttempts = 4;

    // The time that is left changes in such steps. A screen reader says each, and the second that a person has to see a question begins again with each.
    private const int SecondsStep = 5;

    private static readonly TimeSpan s_newStateTimeout = TimeSpan.FromSeconds(10);

    private readonly SettingsSession _session;
    private readonly CancellationTokenSource _end = new();
    private StateValues? _values;
    private TaskCompletionSource? _newState;
    private SaveRequest? _open;
    private UndoStep? _openUndo;
    private string? _confirmId;
    private bool _isWatching;
    private bool _savesAgain;

    internal GroupEditor(SettingsSession session, SettingsGroup group)
    {
        _session = session;
        Name = group.Name;
        Section = group.Section;
    }

    /// <summary>Gets the name, such as <c>melody.network</c>.</summary>
    public string Name { get; }

    /// <summary>Gets to what the group belongs, or <see langword="null"/>.</summary>
    public string? Section { get; }

    /// <summary>Gets what the group has, or <see langword="null"/> until the source has said it.</summary>
    [Bindable]
    public partial SettingsSchema? Schema { get; private set; }

    /// <summary>Gets the settings, in the order of the schema. They are the same objects as long as the group is there.</summary>
    [Bindable]
    public partial IReadOnlyList<Setting> Settings { get; private set; } = [];

    /// <summary>Gets what counts now, or <see langword="null"/> until the source has said it.</summary>
    [Bindable]
    public partial SettingsState? State { get; private set; }

    /// <summary>Gets what somebody has to know or to decide.</summary>
    [Bindable]
    public partial GroupNotice? Notice { get; private set; }

    /// <summary>Gets how far the save is.</summary>
    [Bindable]
    public partial SaveProgress Progress { get; private set; }

    /// <summary>Gets whether somebody has answered the question before the answer could count.</summary>
    [Bindable]
    public partial bool IsAnswerRejected { get; private set; }

    /// <summary>Gets about how many seconds are left to keep the new values. It goes down in steps of 5.</summary>
    [Bindable]
    public partial int SecondsLeft { get; private set; }

    /// <summary>Gets whether somebody has tried to save, so that a missing value is an error now.</summary>
    [Bindable]
    public partial bool HasTriedToSave { get; private set; }

    /// <summary>Gets whether the schema and the first values are there.</summary>
    public bool IsReady => Schema is not null && State is not null;

    /// <summary>Gets whether a change is saved at once. Where it can break something, or has a password, somebody has to say when.</summary>
    public bool SavesAtOnce => Schema?.Risk == SettingRisk.None && !Settings.Any(static setting => setting is SecretSetting || setting.Node.Members.Any(static member => member.Shape == SettingShape.Secret));

    /// <summary>Gets whether nothing can be changed now.</summary>
    public bool IsReadOnly => State?.IsReadOnly ?? true;

    /// <summary>Gets why the source can keep no password, or <see langword="null"/>.</summary>
    public string? NoPasswords => State?.NoPasswords;

    /// <summary>Gets whether there is something that is not saved.</summary>
    public bool IsChanged => Settings.Any(static setting => setting.IsChanged);

    /// <summary>Gets whether a save runs.</summary>
    public bool IsSaving => Progress != SaveProgress.None;

    /// <summary>Gets the words.</summary>
    internal SettingsWords Words => _session.Words;

    /// <summary>Gets all settings, also those of entries and lists.</summary>
    /// <returns>The settings.</returns>
    public IEnumerable<Setting> GetAll() => Settings.SelectMany(static setting => setting.GetAll());

    /// <summary>Gets the settings with an error that is said now.</summary>
    /// <returns>The settings.</returns>
    public IEnumerable<Setting> GetErrors() => GetAll().Where(static setting => setting.Error is not null);

    /// <summary>Finds a setting.</summary>
    /// <param name="path">Its path.</param>
    /// <returns>The setting, or <see langword="null"/>.</returns>
    public Setting? Find(string path) => GetAll().FirstOrDefault(setting => setting.Path == path);

    /// <summary>Saves what is changed, when the group saves at once. The controls call it when somebody has finished a value.</summary>
    public void Commit()
    {
        if (SavesAtOnce && IsChanged)
        {
            _ = SaveAsync();
        }
    }

    /// <summary>Saves what is changed. What does not work becomes a <see cref="Notice"/>, and nothing that somebody has written is lost.</summary>
    /// <returns>A task that ends when the save has ended.</returns>
    public async Task SaveAsync()
    {
        if (IsSaving)
        {
            // In a group that saves at once, the next change waits for its turn.
            _savesAgain = SavesAtOnce;
            return;
        }

        if (!IsReady)
        {
            return;
        }

        if (!SavesAtOnce)
        {
            HasTriedToSave = true;
            if (GetAll().Any(static setting => setting.Problem is not null))
            {
                Give(new GroupNotice(GroupNoticeKind.CheckValues));
                return;
            }
        }

        CloseOpen();
        do
        {
            _savesAgain = false;
            await SaveChangesAsync();
        }
        while (_savesAgain && Notice is null);
    }

    /// <summary>Forgets what is not saved.</summary>
    public void Discard()
    {
        foreach (var setting in Settings)
        {
            setting.Discard();
        }

        CloseOpen();
        HasTriedToSave = false;
        if (Notice?.Kind != GroupNoticeKind.Unreachable)
        {
            Notice = null;
        }
    }

    /// <summary>Tries again what did not work: to read the source, to save, or to hear what has become of a save.</summary>
    /// <returns>A task that ends when it has ended.</returns>
    public async Task RetryAsync()
    {
        if (IsSaving)
        {
            return;
        }

        Notice = null;
        Watch();
        if (_open is { } open)
        {
            // The same id is the same change, so the source does it once.
            if (await SendAsync(open) == Outcome.Conflict)
            {
                // It never came to the source, and somebody else was faster.
                CloseOpen();
                await SaveAsync();
            }
        }
        else if (IsReady && IsChanged)
        {
            await SaveAsync();
        }
    }

    /// <summary>Keeps what was written here, and saves it over the values of somebody else.</summary>
    /// <returns>A task that ends when the save has ended.</returns>
    public Task KeepMineAsync()
    {
        foreach (var setting in GetAll())
        {
            setting.KeepMine();
        }

        Notice = null;
        return SaveAsync();
    }

    /// <summary>Takes the values of somebody else for the settings that both have changed. The other changes stay.</summary>
    public void TakeTheirs()
    {
        foreach (var setting in GetAll().Where(static setting => setting.IsConflict).ToArray())
        {
            if (setting is EntrySetting { IsNew: true } entry && Find(SettingPath.GetParent(entry.Path)) is DictionarySetting owner)
            {
                owner.Entries.Remove(entry);
            }
            else
            {
                setting.Discard();
            }
        }

        Notice = null;
        Commit();
    }

    /// <summary>Keeps the values that are tried now.</summary>
    /// <returns>A task that ends when the source knows it.</returns>
    public async Task ConfirmAsync()
    {
        if (Progress != SaveProgress.NeedsConfirmation || _confirmId is not { } id)
        {
            return;
        }

        // Before the first await, because it asks about the key or the click that is handled now.
        if (_session.AcceptsAnswer?.Invoke() == false)
        {
            IsAnswerRejected = true;
            _session.Tell(this, Words.LookFirst);
            return;
        }

        try
        {
            await _session.Source.ConfirmAsync(id, _end.Token);
        }
        catch (Exception exception) when (exception is SettingsException or OperationCanceledException)
        {
            // The stream of the save says how it ends. Without an answer, the old values come back.
        }
    }

    /// <summary>Forgets each password that somebody has written and not saved.</summary>
    public void ForgetPasswords()
    {
        foreach (var setting in GetAll().OfType<SecretSetting>())
        {
            setting.Input?.Clear();
        }

        if (!IsSaving && _open?.Passwords.Count > 0)
        {
            CloseOpen();
        }
    }

    /// <summary>Ends all work with the source.</summary>
    public void Dispose()
    {
        _end.Cancel();
        ForgetPasswords();
        CloseOpen();
    }

    /// <summary>Makes the editor of a setting.</summary>
    internal static Setting Create(GroupEditor group, SettingNode node, string path) => node.Shape switch
    {
        SettingShape.List => new ListSetting(group, node, path),
        SettingShape.Dictionary => new DictionarySetting(group, node, path),
        SettingShape.Secret => new SecretSetting(group, node, path),
        _ => new ValueSetting(group, node, path, node.Default ?? SettingJson.Null),
    };

    /// <summary>Begins to read the source, when it is not read already.</summary>
    internal void Watch()
    {
        if (!_isWatching)
        {
            _isWatching = true;
            _ = WatchAsync();
        }
    }

    /// <summary>Sends edits that are not in the settings, for undo.</summary>
    /// <returns><see langword="true"/> if they are saved.</returns>
    internal async Task<bool> SendEditsAsync(IReadOnlyList<SettingEdit> edits)
    {
        if (IsSaving || State is null)
        {
            return false;
        }

        CloseOpen();
        Expect(true);

        for (var attempt = 1; ; attempt++)
        {
            var request = new SaveRequest(CreateId(), Name, State.View, edits, []);
            switch (await SendAsync(request))
            {
                case Outcome.Saved:
                    return true;
                case Outcome.Conflict when attempt < MaxAttempts && await WaitForNewStateAsync(request.View):
                    continue;
                default:
                    // Undo can be asked for again. It has no id that has to stay.
                    CloseOpen();
                    Expect(false);
                    return false;
            }
        }

        void Expect(bool isExpected)
        {
            foreach (var edit in edits)
            {
                Find(edit.Path)?.Expect(isExpected);
            }
        }
    }

    /// <summary>Gets whether each value is still the one that a change has made.</summary>
    internal bool HasValues(IReadOnlyList<SettingEdit> edits)
        => edits.All(edit => edit.Kind != SettingEditKind.Set || edit.Value!.StartsWith('{') || _values?.Get(edit.Path)?.Value == edit.Value);

    /// <summary>Says that a change cannot be taken back any more.</summary>
    internal void TellOutdated() => Give(Notice ?? new GroupNotice(GroupNoticeKind.Failed, Words.CannotUndo));

    private static string CreateId() => Guid.NewGuid().ToString("N");

    private async Task WatchAsync()
    {
        try
        {
            if (Schema is null)
            {
                var schema = SettingsSchema.Parse(await _session.Source.DescribeAsync(Name, _end.Token));
                Settings = [.. schema.Root.Members.Where(static node => node.ReplacedBy is null).Select(node => Create(this, node, node.Name))];
                Schema = schema;
            }

            await foreach (var state in _session.Source.WatchAsync(Name, _end.Token))
            {
                Apply(state);
            }

            Fail(null);
        }
        catch (OperationCanceledException) when (_end.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is SettingsException or FormatException)
        {
            Fail(exception.Message);
        }
        finally
        {
            _isWatching = false;
        }

        void Fail(string? reason)
        {
            // What a save says is more important. Its button tries both again.
            Give(Notice ?? new GroupNotice(GroupNoticeKind.Unreachable, reason));
            _newState?.TrySetResult();
        }
    }

    private void Apply(SettingsState state)
    {
        if (Notice?.Kind == GroupNoticeKind.Unreachable)
        {
            Notice = null;
        }

        // While values are only tried, those that are saved stay the ones to compare with. So nothing is lost when the old ones come back.
        if (!state.IsTrial || _values is null)
        {
            _values = new StateValues(state);
            foreach (var setting in Settings)
            {
                setting.Apply(_values);
            }

            if (Notice is null && GetAll().Any(static setting => setting.IsConflict))
            {
                Give(new GroupNotice(GroupNoticeKind.Conflict));
            }
            else if (Notice?.Kind == GroupNoticeKind.Conflict && !GetAll().Any(static setting => setting.IsConflict))
            {
                Notice = null;
            }
        }

        State = state;
        _session.TellState(this);
        _newState?.TrySetResult();
    }

    private void Give(GroupNotice notice)
    {
        if (notice == Notice)
        {
            return;
        }

        Notice = notice;
        var text = notice.Kind switch
        {
            GroupNoticeKind.CheckValues => Words.GetErrorCount(GetErrors().Count()),
            GroupNoticeKind.Conflict => Words.ConflictText,
            GroupNoticeKind.Lost => Words.SaveLost,
            GroupNoticeKind.Undone => Words.SaveUndone,
            GroupNoticeKind.Unreachable => Words.SourceIsAway,
            _ => Words.SaveFailed,
        };
        _session.Tell(this, notice.Reason is { } reason ? Words.GetReason(text, reason) : text);
    }

    private async Task SaveChangesAsync()
    {
        for (var attempt = 1; ; attempt++)
        {
            if (GetAll().Any(static setting => setting.IsConflict))
            {
                Give(new GroupNotice(GroupNoticeKind.Conflict));
                return;
            }

            var builder = new SaveBuilder();
            foreach (var setting in Settings)
            {
                setting.Collect(builder);
            }

            if (builder.IsEmpty)
            {
                // What is written is the same as what is there, such as a text with another space.
                if (!SavesAtOnce)
                {
                    Discard();
                }

                return;
            }

            var request = new SaveRequest(CreateId(), Name, State!.View, builder.Edits, builder.Passwords);
            switch (await SendAsync(request, new UndoStep(this, builder.Edits, builder.Inverse)))
            {
                case Outcome.Conflict when attempt < MaxAttempts && await WaitForNewStateAsync(request.View):
                    // Somebody else has changed something, perhaps another setting. The next round sees it.
                    CloseOpen();
                    continue;
                case Outcome.Conflict:
                    CloseOpen();
                    Give(Notice ?? new GroupNotice(GroupNoticeKind.Failed, Words.SourceChangesTooOften));
                    return;
                default:
                    return;
            }
        }
    }

    private async Task<Outcome> SendAsync(SaveRequest request, UndoStep? undo = null)
    {
        // It stays open until its end is known, so that the same change can be asked for again.
        _open = request;
        _openUndo = undo ?? _openUndo;
        Notice = null;
        Progress = SaveProgress.Working;
        try
        {
            await foreach (var step in _session.Source.SaveAsync(request, _end.Token))
            {
                switch (step.Stage)
                {
                    case SaveStage.Working:
                        Progress = SaveProgress.Working;
                        break;
                    case SaveStage.NeedsConfirmation:
                        _confirmId = request.Id;
                        var isNew = Progress != SaveProgress.NeedsConfirmation;
                        IsAnswerRejected &= !isNew;
                        SecondsLeft = (int)Math.Ceiling(step.Left.TotalSeconds / SecondsStep) * SecondsStep;
                        Progress = SaveProgress.NeedsConfirmation;
                        if (isNew)
                        {
                            _session.Tell(this, $"{Words.TrialQuestion} {Words.KeepSettings}");
                        }

                        break;
                    case SaveStage.Saved:
                        // The next change, and undo, are made on what this one has left.
                        await WaitForNewStateAsync(request.View);
                        FinishSaved(request);
                        return Outcome.Saved;
                    case SaveStage.Undone:
                        CloseOpen();
                        Give(new GroupNotice(GroupNoticeKind.Undone, step.Message));
                        return Outcome.Failed;
                    case SaveStage.Refused:
                        CloseOpen();
                        Refuse(step.Problems, step.Message);
                        return Outcome.Failed;
                }
            }

            Give(new GroupNotice(GroupNoticeKind.Lost));
            return Outcome.Failed;
        }
        catch (OperationCanceledException) when (_end.IsCancellationRequested)
        {
            return Outcome.Failed;
        }
        catch (SettingsException exception) when (exception.Failure == SettingsFailure.Conflict)
        {
            return Outcome.Conflict;
        }
        catch (SettingsException exception) when (exception.Failure == SettingsFailure.Lost)
        {
            Give(new GroupNotice(GroupNoticeKind.Lost, exception.Message));
            return Outcome.Failed;
        }
        catch (SettingsException exception)
        {
            CloseOpen();
            Give(new GroupNotice(GroupNoticeKind.Failed, exception.Message));
            return Outcome.Failed;
        }
        finally
        {
            Progress = SaveProgress.None;
            _confirmId = null;
        }
    }

    private void FinishSaved(SaveRequest request)
    {
        foreach (var password in request.Passwords)
        {
            Find(password.Path)?.Discard();
        }

        var undo = _openUndo;
        CloseOpen();
        HasTriedToSave = false;
        if (undo is not null)
        {
            _session.AddUndo(undo);
        }
    }

    private void Refuse(IReadOnlyList<SettingProblem> problems, string? message)
    {
        var rest = new List<string>();
        foreach (var problem in problems)
        {
            // A problem of something that nobody can see here, such as a member of a list, stands at what has it.
            var path = problem.Path;
            while (path.Length > 0 && Find(path) is not (ValueSetting or ListSetting or SecretSetting))
            {
                path = SettingPath.GetParent(path);
            }

            if (path.Length > 0)
            {
                Find(path)!.Refuse(problem.Text);
            }
            else
            {
                rest.Add(problem.Text);
            }
        }

        if (rest.Count == 0 && message is not null)
        {
            rest.Add(message);
        }

        Give(rest.Count == 0 && problems.Count > 0 ? new GroupNotice(GroupNoticeKind.CheckValues) : new GroupNotice(GroupNoticeKind.Failed, rest.Count == 0 ? null : string.Join(' ', rest)));
    }

    private async Task<bool> WaitForNewStateAsync(string view)
    {
        Progress = SaveProgress.Working;
        try
        {
            while (State!.View == view || State.IsTrial)
            {
                if (!_isWatching)
                {
                    return false;
                }

                // Its end is the last thing that a new state does, so what waits can go on there, on the UI thread.
                _newState = new TaskCompletionSource();
                await _newState.Task.WaitAsync(s_newStateTimeout, _session.TimeProvider, _end.Token);
            }

            return true;
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            return false;
        }
        finally
        {
            _newState = null;
            Progress = SaveProgress.None;
        }
    }

    private void CloseOpen()
    {
        if (_open is { } open)
        {
            foreach (var password in open.Passwords)
            {
                password.Text.Dispose();
            }
        }

        (_open, _openUndo) = (null, null);
    }

    private enum Outcome
    {
        Saved,
        Conflict,
        Failed,
    }
}
