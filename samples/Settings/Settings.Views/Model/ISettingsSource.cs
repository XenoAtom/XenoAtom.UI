// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Settings.Model;

/// <summary>Where settings come from and go to: files, a machine, or a fake in a test.</summary>
/// <remarks>
/// It has the shape of the settings service of Melody, so that one only translates. All methods are called on the UI thread, and can answer on another one.
/// Each can throw a <see cref="SettingsException"/>.
/// </remarks>
public interface ISettingsSource
{
    /// <summary>Lists the groups, in the order in which they are shown.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The groups.</returns>
    Task<IReadOnlyList<SettingsGroup>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Describes a group.</summary>
    /// <param name="group">The name of the group.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The JSON Schema, see <see cref="SettingsSchema"/>.</returns>
    Task<string> DescribeAsync(string group, CancellationToken cancellationToken = default);

    /// <summary>Gives the values of a group now, and again each time something of it changes. A slow reader can miss some, but never the last ones.</summary>
    /// <param name="group">The name of the group.</param>
    /// <param name="cancellationToken">Ends the stream.</param>
    /// <returns>The states.</returns>
    IAsyncEnumerable<SettingsState> WatchAsync(string group, CancellationToken cancellationToken = default);

    /// <summary>Asks for a look at what is watched, and does not wait for it. It is called from time to time, only while somebody can see the settings. A source that hears of every change has nothing to do.</summary>
    void Refresh();

    /// <summary>Changes a group. All edits count together, or none. The change goes on when the caller goes away.</summary>
    /// <param name="request">The change. A second request with the same id is the same change, so somebody can ask again after a lost answer.</param>
    /// <param name="cancellationToken">Ends the stream, and not the change.</param>
    /// <returns>What happens. The last step is <see cref="SaveStage.Saved"/>, <see cref="SaveStage.Undone"/> or <see cref="SaveStage.Refused"/>.</returns>
    IAsyncEnumerable<SaveStep> SaveAsync(SaveRequest request, CancellationToken cancellationToken = default);

    /// <summary>Says that the new values work, while a change is at <see cref="SaveStage.NeedsConfirmation"/>. Without it, the old values come back.</summary>
    /// <param name="id">The id of the change.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>A task that ends when the source knows it. The stream of the change tells when the values are saved.</returns>
    Task ConfirmAsync(string id, CancellationToken cancellationToken = default);
}

/// <summary>A group of settings.</summary>
/// <param name="Name">Its name, such as <c>melody.network</c>.</param>
/// <param name="Section">To what it belongs, such as a machine. Groups with the same section stand together. <see langword="null"/> when there is only one.</param>
public sealed record SettingsGroup(string Name, string? Section = null);

/// <summary>What counts for a group now.</summary>
/// <param name="View">The name of this state. It is another one as soon as something changes, and a request says with it what somebody has seen.</param>
/// <param name="Values">Each value that counts, also the defaults.</param>
public sealed record SettingsState(string View, IReadOnlyList<SettingValue> Values)
{
    /// <summary>Gets what was set and does not count, with the reason. An empty path is about the whole group.</summary>
    public IReadOnlyList<SettingProblem> Problems { get; init; } = [];

    /// <summary>Gets whether <see cref="Values"/> are only tried now, and nobody knows yet whether they stay.</summary>
    public bool IsTrial { get; init; }

    /// <summary>Gets something else that a person has to know, or <see langword="null"/>.</summary>
    public string? Notice { get; init; }

    /// <summary>Gets whether nothing can be changed now. <see cref="Notice"/> says why.</summary>
    public bool IsReadOnly { get; init; }

    /// <summary>Gets why the source can keep no password, or <see langword="null"/>.</summary>
    public string? NoPasswords { get; init; }
}

/// <summary>A value of a setting.</summary>
/// <param name="Path">The path, see <see cref="SettingPath"/>.</param>
/// <param name="Value">The value in JSON. A password is <see cref="SettingJson.Secret"/>, and nobody can read its text.</param>
/// <param name="Origin">Who has set it.</param>
public sealed record SettingValue(string Path, string Value, SettingOrigin Origin);

/// <summary>Who has set a value.</summary>
public enum SettingOrigin
{
    /// <summary>Nobody. It is the default.</summary>
    Default,

    /// <summary>Whoever has set up the machine. A change on the machine counts more.</summary>
    Image,

    /// <summary>A person or a program, here. It can be taken back.</summary>
    Here,

    /// <summary>Something that counts more than a change here, such as the command line of the kernel. It cannot be changed.</summary>
    Fixed,
}

/// <summary>What is wrong with a value.</summary>
/// <param name="Path">The setting, or an empty text for the whole group.</param>
/// <param name="Text">What is wrong and what works.</param>
public sealed record SettingProblem(string Path, string Text);

/// <summary>What to do with a setting.</summary>
public enum SettingEditKind
{
    /// <summary>Gives it a value. An entry of a dictionary gets all its members.</summary>
    Set,

    /// <summary>Removes an entry of a dictionary.</summary>
    Remove,

    /// <summary>Takes back what was set here, so that the default counts again.</summary>
    Reset,
}

/// <summary>A change of one setting.</summary>
/// <param name="Path">The setting or the entry.</param>
/// <param name="Kind">What to do with it.</param>
/// <param name="Value">The value in JSON for <see cref="SettingEditKind.Set"/>.</param>
public sealed record SettingEdit(string Path, SettingEditKind Kind, string? Value = null)
{
    /// <summary>Gets this change, and those of the settings in an entry that gets all its members.</summary>
    internal IEnumerable<SettingEdit> GetAll()
    {
        yield return this;
        if (Kind == SettingEditKind.Set && Value!.StartsWith('{'))
        {
            using var entry = System.Text.Json.JsonDocument.Parse(Value);
            foreach (var member in entry.RootElement.EnumerateObject())
            {
                yield return new SettingEdit(SettingPath.Append(Path, member.Name), SettingEditKind.Set, SettingJson.Normalize(member.Value));
            }
        }
    }
}

/// <summary>A password that somebody has typed.</summary>
/// <param name="Path">The setting.</param>
/// <param name="Text">The text.</param>
public sealed record SettingPassword(string Path, Secret Text);

/// <summary>A change of a group.</summary>
/// <param name="Id">A new id for each change.</param>
/// <param name="Group">The name of the group.</param>
/// <param name="View"><see cref="SettingsState.View"/> of the values that somebody has seen.</param>
/// <param name="Edits">What changes.</param>
/// <param name="Passwords">The passwords that change. They count after the edits.</param>
public sealed record SaveRequest(string Id, string Group, string View, IReadOnlyList<SettingEdit> Edits, IReadOnlyList<SettingPassword> Passwords);

/// <summary>How far a change is.</summary>
public enum SaveStage
{
    /// <summary>It is checked or tried.</summary>
    Working,

    /// <summary>The new values count, and somebody has to say that they work, see <see cref="ISettingsSource.ConfirmAsync"/>.</summary>
    NeedsConfirmation,

    /// <summary>The new values are saved.</summary>
    Saved,

    /// <summary>The old values are back.</summary>
    Undone,

    /// <summary>Something is wrong with the values, and nothing has happened.</summary>
    Refused,
}

/// <summary>A step of a change.</summary>
/// <param name="Stage">How far it is.</param>
/// <param name="Message">Why the old values are back, or what is done now. <see langword="null"/> when there is nothing to say.</param>
public sealed record SaveStep(SaveStage Stage, string? Message = null)
{
    /// <summary>Gets how much time is left to confirm.</summary>
    public TimeSpan Left { get; init; }

    /// <summary>Gets what is wrong, when it is refused.</summary>
    public IReadOnlyList<SettingProblem> Problems { get; init; } = [];
}

/// <summary>Why a source cannot do something.</summary>
public enum SettingsFailure
{
    /// <summary>It does not work now. The message says why.</summary>
    Failed,

    /// <summary>Somebody else has changed the group since the view of the request. Nothing has happened.</summary>
    Conflict,

    /// <summary>Another change is at work. Nothing has happened.</summary>
    Busy,

    /// <summary>The connection is gone. Nobody knows what has become of the change.</summary>
    Lost,
}

/// <summary>A source cannot do something.</summary>
/// <param name="failure">Why.</param>
/// <param name="message">The reason for a person.</param>
/// <param name="innerException">What has led to it, or <see langword="null"/>.</param>
public sealed class SettingsException(SettingsFailure failure, string message, Exception? innerException = null) : Exception(message, innerException)
{
    /// <summary>Gets why.</summary>
    public SettingsFailure Failure { get; } = failure;
}
