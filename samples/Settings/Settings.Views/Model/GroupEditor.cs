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
    private TaskCompletionSource? _ended;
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

    /// <summary>Gets what somebody has to know or to decide. That some values are wrong ends with the last of them.</summary>
    public GroupNotice? Notice => Given is { Kind: GroupNoticeKind.CheckValues } && !GetErrors().Any() ? null : Given;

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

    [Bindable]
    private partial GroupNotice? Given { get; set; }

    /// <summary>Gets the change that is on its way, or that got lost there, until somebody knows what has become of it.</summary>
    [Bindable]
    private partial Change? Open { get; set; }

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

        Close();
        HasTriedToSave = false;
        if (Given?.Kind != GroupNoticeKind.Unreachable)
        {
            Given = null;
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

        Given = null;
        Watch();
        if (Open is { } open)
        {
            // The same id is the same change, so the source does it once.
            await SendChangeAsync(open);
            await SaveWaitingAsync();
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

        Given = null;
        return SaveAsync();
    }

    /// <summary>Takes the values of somebody else for the settings that both have changed. The other changes stay.</summary>
    public void TakeTheirs()
    {
        foreach (var setting in GetAll().Where(static setting => setting.IsConflict).ToArray())
        {
            setting.TakeTheirs();
        }

        Given = null;
        Commit();
    }

    /// <summary>Waits until nothing is saved, tried or taken back any more.</summary>
    /// <returns>A task that ends then.</returns>
    public async Task WaitForEndAsync()
    {
        while (IsSaving)
        {
            // The next one can begin at once, so what waits goes on after that.
            _ended ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await _ended.Task;
        }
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

        IsAnswerRejected = false;
        try
        {
            await _session.Source.ConfirmAsync(id, _end.Token);
        }
        catch (Exception exception) when (exception is SettingsException or OperationCanceledException)
        {
            // The stream of the save says how it ends. Without an answer, the old values come back.
        }
    }

    /// <summary>Forgets each password that somebody has written and not saved. One that is on its way goes there once, and is not sent again after a lost answer.</summary>
    public void ForgetPasswords()
    {
        foreach (var setting in GetAll().OfType<SecretSetting>())
        {
            setting.Input?.Clear();
        }

        if (Open is { Passwords.Count: > 0 } open)
        {
            open.IsSentOnce = true;
            if (!IsSaving)
            {
                Close();
            }
        }
    }

    /// <summary>Ends all work with the source.</summary>
    public void Dispose()
    {
        _end.Cancel();
        ForgetPasswords();
        Close();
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

    /// <summary>Gets what is on its way for a setting or an entry, or <see langword="null"/>.</summary>
    internal SettingEdit? GetSent(string path) => Open?.Sent.GetValueOrDefault(path);

    /// <summary>Gets the password that is on its way for a setting, or <see langword="null"/>.</summary>
    internal Secret? GetSentPassword(string path) => Open?.Passwords.FirstOrDefault(password => password.Path == path)?.Text;

    /// <summary>Gets whether a value of the source is the one that was sent, so that nobody else has changed it.</summary>
    internal bool IsSent(SettingValue value) => GetSent(value.Path) is { } sent && (sent.Kind == SettingEditKind.Set ? sent.Value == value.Value : value.Origin != SettingOrigin.Here);

    /// <summary>Takes a change back, or makes it again.</summary>
    /// <param name="edits">What is sent.</param>
    /// <param name="present">What counts now. When it does not any more, somebody else has changed it since, and to write over theirs is no undo.</param>
    /// <param name="saved">Called when it is saved, also when that is only known after another try.</param>
    /// <param name="outdated">Called when it cannot be done any more.</param>
    internal async Task StepAsync(IReadOnlyList<SettingEdit> edits, IReadOnlyList<SettingEdit> present, Action saved, Action outdated)
    {
        if (IsSaving || !IsReady)
        {
            return;
        }

        Close();
        Watch();
        await SendChangeAsync(new Change(edits, [], Check, saved));

        GroupNotice? Check()
        {
            if (HasValues(present))
            {
                return null;
            }

            outdated();
            return new GroupNotice(GroupNoticeKind.Failed, Words.CannotUndo);
        }
    }

    /// <summary>Saves what somebody has changed at once while something else was on its way.</summary>
    internal Task SaveWaitingAsync() => _savesAgain && Notice is null ? SaveAsync() : Task.CompletedTask;

    private async Task WatchAsync()
    {
        string? reason = null;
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

        }
        catch (OperationCanceledException) when (_end.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception) when (exception is SettingsException or FormatException)
        {
            reason = exception.Message;
        }
        finally
        {
            _isWatching = false;
        }

        // What a save says is more important. Its button tries both again.
        Give(Notice ?? new GroupNotice(GroupNoticeKind.Unreachable, reason));
        _newState?.TrySetResult();
    }

    private void Apply(SettingsState state)
    {
        if (Given?.Kind == GroupNoticeKind.Unreachable)
        {
            Given = null;
        }

        // While values are only tried, those that are saved stay the ones to compare with. So nothing is lost when the old ones come back.
        if (!state.IsTrial || _values is null)
        {
            _values = new StateValues(state);
            foreach (var setting in Settings)
            {
                setting.Apply(_values);
            }

            if (Notice is not { Kind: GroupNoticeKind.Lost } && GetAll().Any(static setting => setting.IsConflict))
            {
                Give(new GroupNotice(GroupNoticeKind.Conflict));
            }
            else if (Given?.Kind == GroupNoticeKind.Conflict && !GetAll().Any(static setting => setting.IsConflict))
            {
                Given = null;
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

        Given = notice;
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
        Close();

        // The stream can have ended since, and without it nobody hears what the save has changed.
        Watch();
        foreach (var setting in GetAll())
        {
            setting.ForgetRefusal();
        }

        if (await SaveChangesAsync(skipsRefused: false) == Outcome.Refused && SavesAtOnce)
        {
            // What is right does not wait for what is wrong.
            await SaveChangesAsync(skipsRefused: true);
        }
    }

    private async Task<Outcome> SaveChangesAsync(bool skipsRefused)
    {
        var builder = new SaveBuilder { SkipsRefused = skipsRefused };
        foreach (var setting in Settings)
        {
            setting.Collect(builder);
        }

        if (!builder.IsEmpty)
        {
            var step = new UndoStep(this, builder.Undoable, builder.Inverse);
            return await SendChangeAsync(new Change(builder.Edits, builder.Passwords, CheckConflict, () => _session.AddUndo(step)));
        }

        if (!SavesAtOnce)
        {
            // What is written is the same as what is there, such as a text with another space.
            Discard();
        }

        return Outcome.Saved;

        GroupNotice? CheckConflict() => GetAll().Any(static setting => setting.IsConflict) ? new GroupNotice(GroupNoticeKind.Conflict) : null;
    }

    /// <summary>Sends a change until its end is known. When somebody else has changed something meanwhile, the same edits are sent again, and nothing that was written since.</summary>
    private async Task<Outcome> SendChangeAsync(Change change)
    {
        Open = change;
        Progress = SaveProgress.Working;
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                if (change.Request is null)
                {
                    if (change.Passwords.Count == 0 && HasValues(change.Edits))
                    {
                        // It has come through before an answer got lost, or somebody else has done the same.
                        Finish(change);
                        return Outcome.Saved;
                    }

                    if (change.Check() is { } notice)
                    {
                        Close();
                        Give(notice);
                        return Outcome.Failed;
                    }

                    change.Request = new SaveRequest(Guid.NewGuid().ToString("N"), Name, State!.View, change.Edits, change.Passwords);
                }

                if (await SendAsync(change, change.Request) is not Outcome.Conflict and var outcome)
                {
                    return outcome;
                }

                if (attempt == MaxAttempts || !await WaitForNewStateAsync(change.Request.View))
                {
                    Close();
                    Give(Notice ?? new GroupNotice(GroupNoticeKind.Failed, Words.SourceChangesTooOften));
                    return Outcome.Failed;
                }

                change.Request = null;
            }
        }
        finally
        {
            Progress = SaveProgress.None;
            _ended?.TrySetResult();
            _ended = null;
        }
    }

    private async Task<Outcome> SendAsync(Change change, SaveRequest request)
    {
        Given = null;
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
                        // The next change, and undo, are made on what this one has left. Without it, the page would still show the old values as those that count.
                        Progress = SaveProgress.Working;
                        if (!await WaitForNewStateAsync(request.View))
                        {
                            return Lose(Given?.Reason);
                        }

                        Finish(change);
                        return Outcome.Saved;
                    case SaveStage.Undone:
                        Close();
                        Give(new GroupNotice(GroupNoticeKind.Undone, step.Message));
                        return Outcome.Failed;
                    case SaveStage.Refused:
                        Refuse(step.Problems, step.Message);
                        Close();
                        return Outcome.Refused;
                }
            }

            return Lose(null);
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
            return Lose(exception.Message);
        }
        catch (SettingsException exception)
        {
            Close();
            Give(new GroupNotice(GroupNoticeKind.Failed, exception.Message));
            return Outcome.Failed;
        }
        finally
        {
            _confirmId = null;
            Progress = SaveProgress.Working;
        }

        Outcome Lose(string? reason)
        {
            // It stays open, so that the same change can be asked for again.
            if (change.IsSentOnce)
            {
                Close();
            }

            if (!_end.IsCancellationRequested)
            {
                Give(new GroupNotice(GroupNoticeKind.Lost, reason));
            }

            return Outcome.Failed;
        }
    }

    private void Finish(Change change)
    {
        foreach (var password in change.Passwords)
        {
            (Find(password.Path) as SecretSetting)?.Finish(password.Text);
        }

        Close();
        HasTriedToSave = false;
        change.Saved();
    }

    private void Refuse(IReadOnlyList<SettingProblem> problems, string? message)
    {
        var rest = new List<string>();
        var old = new List<string>();
        foreach (var problem in problems)
        {
            // A problem of something that nobody can see here, such as a member of a list, stands at what has it.
            var path = problem.Path;
            while (path.Length > 0 && Find(path) is not (ValueSetting or ListSetting or SecretSetting))
            {
                path = SettingPath.GetParent(path);
            }

            if (path.Length == 0)
            {
                rest.Add(problem.Text);
            }
            else if (!Find(path)!.Refuse(problem.Text))
            {
                old.Add(problem.Text);
            }
        }

        if (rest.Count == 0 && message is not null)
        {
            rest.Add(message);
        }

        if (rest.Count == 0 && old.Count < problems.Count)
        {
            Give(new GroupNotice(GroupNoticeKind.CheckValues));
        }
        else if (rest.Count > 0 || !_savesAgain)
        {
            // When all that was wrong is another value by now, somebody still has to know why nothing is saved.
            rest.AddRange(old);
            Give(new GroupNotice(GroupNoticeKind.Failed, rest.Count == 0 ? null : string.Join(' ', rest)));
        }
    }

    private async Task<bool> WaitForNewStateAsync(string view)
    {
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
        }
    }

    /// <summary>Gets whether the values of the source are those that a change has made.</summary>
    private bool HasValues(IReadOnlyList<SettingEdit> edits) => _values is { } values && edits.All(edit => values.Has(edit));

    private void Close()
    {
        if (Open is { } open)
        {
            foreach (var password in open.Passwords)
            {
                password.Text.Dispose();
            }

            Open = null;
        }
    }

    private enum Outcome
    {
        Saved,
        Refused,
        Conflict,
        Failed,
    }

    /// <summary>A change on its way to the source.</summary>
    /// <param name="edits">The edits.</param>
    /// <param name="passwords">The passwords. They are wiped when it is closed.</param>
    /// <param name="check">Gets why it cannot be sent now, or <see langword="null"/>. It is asked again when somebody else has changed something.</param>
    /// <param name="saved">Called when it is saved.</param>
    private sealed class Change(IReadOnlyList<SettingEdit> edits, IReadOnlyList<SettingPassword> passwords, Func<GroupNotice?> check, Action saved)
    {
        public IReadOnlyList<SettingEdit> Edits { get; } = edits;

        public IReadOnlyList<SettingPassword> Passwords { get; } = passwords;

        /// <summary>Gets the edits by the paths of their settings, also of those in an entry that is sent as a whole.</summary>
        public Dictionary<string, SettingEdit> Sent { get; } = edits.SelectMany(static edit => edit.GetAll()).ToDictionary(static edit => edit.Path, StringComparer.Ordinal);

        public Func<GroupNotice?> Check { get; } = check;

        public Action Saved { get; } = saved;

        /// <summary>Gets or sets what was sent last, or <see langword="null"/> when it has to be sent anew.</summary>
        public SaveRequest? Request { get; set; }

        /// <summary>Gets or sets whether nobody wants the passwords to be sent again.</summary>
        public bool IsSentOnce { get; set; }
    }
}
