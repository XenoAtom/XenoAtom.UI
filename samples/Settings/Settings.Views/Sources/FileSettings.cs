// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Settings.Model;
using Settings.Words;

namespace Settings.Sources;

/// <summary>A group whose values are in a file.</summary>
/// <param name="Schema">The JSON Schema.</param>
/// <param name="Path">The file. It does not have to be there.</param>
/// <param name="Section">To what the group belongs, or <see langword="null"/>.</param>
public sealed record SettingsFile(string Schema, string Path, string? Section = null);

/// <summary>Settings in files of this computer, one for each group: a JSON object with the paths of the settings that were set. What is not there has its default.</summary>
/// <remarks>
/// An editor or another program can change a file at any time. A save is refused as a conflict when the file is not the one that was read, and replaces it as a whole, so
/// nobody ever reads half of it. Programs that use this class save one after the other, for which an empty file <c>.lock</c> stays beside each. An editor does not
/// know it, and can lose what it writes in the same moment. The system can tell of a change late or never, so <see cref="Refresh"/> reads the files again.
/// A value that is wrong does not count, and what the schema does not know stays in the file.
/// Comments in the file are read over, and the next save writes it without them.
/// </remarks>
public sealed class FileSettings : ISettingsSource
{
    private static readonly JsonWriterOptions s_options = new() { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // How often something is tried while another program has the file, and how long it waits in between.
    private const int MaxAttempts = 100;

    private static readonly TimeSpan s_pause = TimeSpan.FromMilliseconds(20);

    private readonly List<(SettingsFile File, SettingsSchema Schema)> _files = [];
    private readonly List<(string Path, ChannelWriter<bool> Changes)> _watchers = [];

    /// <summary>Initializes a new instance of the <see cref="FileSettings"/> class.</summary>
    /// <param name="files">The groups.</param>
    public FileSettings(params ReadOnlySpan<SettingsFile> files)
    {
        foreach (var file in files)
        {
            _files.Add((file, SettingsSchema.Parse(file.Schema)));
        }
    }

    /// <summary>Gets what lets the system tell of a file: it gets the path, and what to call. A test has one that loses news.</summary>
    internal Func<string, Action, IDisposable> Listen { get; init; } = CreateWatcher;

    /// <summary>Reads what counts for a group now.</summary>
    /// <param name="group">The name of the group.</param>
    /// <returns>The state.</returns>
    /// <exception cref="SettingsException">The file is there and cannot be read.</exception>
    public SettingsState Read(string group)
    {
        var (file, schema) = Find(group);
        var text = Run(() => ReadText(file.Path));
        var values = Parse(text, out var isBroken);
        var problems = new List<SettingProblem>();
        foreach (var (path, value) in values.ToArray())
        {
            if (schema.Root.Members.FirstOrDefault(node => node.Name == path) is not { } node)
            {
                // Entries and what a later version has written.
                continue;
            }

            var error = node.Shape is SettingShape.Secret or SettingShape.Dictionary or SettingShape.Unknown ? SettingsWords.English.InvalidValue
                : node.Shape switch
                {
                    SettingShape.Boolean when SettingJson.ReadBoolean(value) is null && value != SettingJson.Null => SettingsWords.English.InvalidValue,
                    SettingShape.Text or SettingShape.Choice when SettingJson.ReadText(value) is null && value != SettingJson.Null => SettingsWords.English.InvalidValue,
                    SettingShape.List when !value.StartsWith('[') => SettingsWords.English.InvalidValue,
                    _ => SettingRules.Check(node, value, SettingsWords.English, out _),
                };
            if (error is not null)
            {
                problems.Add(new SettingProblem(path, $"{file.Path}: {error}"));
                values.Remove(path);
            }
        }

        return new SettingsState(GetView(text), SettingEdits.CreateValues(schema, values))
        {
            Problems = problems,
            Notice = isBroken ? $"{file.Path} is no JSON, so the defaults count. The next change begins a new file, and keeps this one beside it." : null,
            NoPasswords = "A file keeps no password.",
        };
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<SettingsGroup>> ListAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<SettingsGroup>>([.. _files.Select(static item => new SettingsGroup(item.Schema.Name, item.File.Section))]);

    /// <inheritdoc/>
    public Task<string> DescribeAsync(string group, CancellationToken cancellationToken = default) => Task.FromResult(Find(group).File.Schema);

    /// <inheritdoc/>
    public async IAsyncEnumerable<SettingsState> WatchAsync(string group, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var path = Find(group).File.Path;
        var changes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
        using var watcher = Run(() => Listen(path, () => changes.Writer.TryWrite(true)));
        lock (_watchers)
        {
            _watchers.Add((path, changes.Writer));
        }

        try
        {
            string? view = null;
            do
            {
                // Everything that has come until now is in what is read next.
                changes.Reader.TryRead(out _);
                var state = await TryPatientlyAsync(() => Read(group), cancellationToken).ConfigureAwait(false);
                if (state.View != view)
                {
                    view = state.View;
                    yield return state;
                }
            }
            while (await changes.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false));
        }
        finally
        {
            lock (_watchers)
            {
                _watchers.Remove((path, changes.Writer));
            }
        }
    }

    /// <inheritdoc/>
    public void Refresh() => Tell(null);

    /// <inheritdoc/>
    public async IAsyncEnumerable<SaveStep> SaveAsync(SaveRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Passwords.Count > 0)
        {
            throw new SettingsException(SettingsFailure.Failed, "A file keeps no password.");
        }

        var path = Find(request.Group).File.Path;
        using (await LockAsync(path, cancellationToken).ConfigureAwait(false))
        {
            var next = await TryPatientlyAsync(() => Write(request), cancellationToken).ConfigureAwait(false);

            // Another program sees the old file or the new one, and never a part.
            await TryPatientlyAsync(() =>
            {
                File.Move(next, path, overwrite: true);
                return true;
            }, cancellationToken).ConfigureAwait(false);
        }

        // The system can tell of the new file late, or never.
        Tell(path);
        yield return new SaveStep(SaveStage.Saved);
    }

    /// <inheritdoc/>
    public Task ConfirmAsync(string id, CancellationToken cancellationToken = default) => Task.CompletedTask;

    private static string GetView(string? text) => text is null ? "none" : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static string? ReadText(string path)
    {
        try
        {
            // Another program can put a new file in its place meanwhile.
            using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            return reader.ReadToEnd();
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static Dictionary<string, string> Parse(string? text, out bool isBroken)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        isBroken = false;
        if (text is not null)
        {
            try
            {
                using var document = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    values[property.Name] = SettingJson.Normalize(property.Value);
                }
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException)
            {
                isBroken = true;
                values.Clear();
            }
        }

        return values;
    }

    private static FileSystemWatcher CreateWatcher(string path, Action tell)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(folder);
        var watcher = new FileSystemWatcher(folder, Path.GetFileName(path));
        watcher.Changed += Tell;
        watcher.Created += Tell;
        watcher.Deleted += Tell;
        watcher.Renamed += Tell;
        watcher.Error += (_, _) => tell();
        watcher.EnableRaisingEvents = true;
        return watcher;

        void Tell(object sender, FileSystemEventArgs e) => tell();
    }

    /// <summary>Lets those who watch read a file again, or each one its own for <see langword="null"/>. Who finds nothing new says nothing.</summary>
    private void Tell(string? path)
    {
        lock (_watchers)
        {
            foreach (var watcher in _watchers)
            {
                if (path is null || watcher.Path == path)
                {
                    watcher.Changes.TryWrite(true);
                }
            }
        }
    }

    /// <summary>Writes the new values beside the file.</summary>
    /// <returns>The path of the new file.</returns>
    private string Write(SaveRequest request)
    {
        var (file, schema) = Find(request.Group);
        var text = ReadText(file.Path);
        if (GetView(text) != request.View)
        {
            throw new SettingsException(SettingsFailure.Conflict, $"{file.Path} was changed.");
        }

        var values = SettingEdits.Apply(schema, Parse(text, out var isBroken), [.. request.Edits], []);
        if (isBroken)
        {
            File.Copy(file.Path, $"{file.Path}.broken", overwrite: true);
        }

        var next = $"{file.Path}.new";
        using var stream = File.Create(next);
        using var writer = new Utf8JsonWriter(stream, s_options);
        writer.WriteStartObject();
        foreach (var (path, value) in values.OrderBy(static value => value.Key, StringComparer.Ordinal))
        {
            writer.WritePropertyName(path);
            writer.WriteRawValue(value);
        }

        writer.WriteEndObject();
        writer.Flush();
        stream.Flush(flushToDisk: true);
        return next;
    }

    /// <summary>Waits until no other program saves the file. The system ends the lock also when a program crashes.</summary>
    private static async Task<IDisposable> LockAsync(string path, CancellationToken cancellationToken)
    {
        // A folder that cannot be made does not get better with time.
        Run(() => Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!));
        return await TryPatientlyAsync(() => new FileStream($"{path}.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 0), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Works with a file that another program can have open now. On Windows nobody can read or replace it then, and the system says that it is in use or that it is denied.</summary>
    private static async Task<T> TryPatientlyAsync<T>(Func<T> work, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await Task.Run(() => Run(work), cancellationToken).ConfigureAwait(false);
            }
            catch (SettingsException exception) when (attempt < MaxAttempts && (exception.InnerException is IOException || (OperatingSystem.IsWindows() && exception.InnerException is UnauthorizedAccessException)))
            {
                await Task.Delay(s_pause, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static T Run<T>(Func<T> work)
    {
        try
        {
            return work();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new SettingsException(SettingsFailure.Failed, exception.Message, exception);
        }
    }

    private (SettingsFile File, SettingsSchema Schema) Find(string group)
        => _files.Find(item => item.Schema.Name == group) is { File: not null } found ? found : throw new SettingsException(SettingsFailure.Failed, $"There is no group {group}.");
}
