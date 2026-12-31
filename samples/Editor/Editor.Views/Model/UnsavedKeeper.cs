// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Views;
using XenoAtom.UI;
using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>Keeps each text that has changes while somebody writes, so that a crash loses two seconds at most.</summary>
/// <remarks>It writes the whole text and not the edits: a list of edits is worth nothing when the file below it has changed.</remarks>
internal sealed class UnsavedKeeper : IDisposable
{
    // The first change waits this long, and so does each further one while somebody writes on.
    private static readonly TimeSpan s_pause = TimeSpan.FromSeconds(1);

    private readonly EditorSession _session;
    private readonly UnsavedStore _store;
    private readonly Dispatcher _dispatcher = Dispatcher.Current;
    private readonly Dictionary<OpenText, Entry> _entries = [];
    private readonly Follower<OpenText[]> _follower;
    private bool _hasFailed;

    public UnsavedKeeper(EditorSession session, UnsavedStore store)
    {
        (_session, _store) = (session, store);
        _follower = new Follower<OpenText[]>(() => [.. session.Texts], Follow).Start();
    }

    /// <summary>Says that a text comes from the store, so it is there already.</summary>
    public void Adopt(OpenText text, KeptText kept)
    {
        var entry = GetEntry(text);
        (entry.Id, entry.IsThere) = (kept.Id, true);
        if (!text.IsChanged)
        {
            Work(entry);
        }
    }

    /// <summary>Gets the id under which a text is kept, or <see langword="null"/> when it is not.</summary>
    public string? GetId(OpenText text) => _entries.TryGetValue(text, out var entry) && entry.IsThere ? entry.Id : null;

    /// <summary>Keeps all that is not kept yet, without a pause.</summary>
    /// <returns>The texts with changes that could not be kept.</returns>
    public async Task<IReadOnlyList<OpenText>> FlushAsync()
    {
        var lost = new List<OpenText>();
        foreach (var entry in _entries.Values.ToArray())
        {
            await entry.Last;
            Work(entry);
            if (!await entry.Last && entry.Text.IsChanged)
            {
                lost.Add(entry.Text);
            }
        }

        return lost;
    }

    /// <summary>The same when the window has gone and nobody can wait for a task of this thread.</summary>
    public void Flush(TimeSpan patience)
    {
        var tasks = new List<Task>();
        foreach (var entry in _entries.Values)
        {
            Work(entry);
            tasks.Add(entry.Last);
        }

        Task.WaitAll([.. tasks], patience);
    }

    public void Dispose()
    {
        _follower.Dispose();
        foreach (var entry in _entries.Values)
        {
            entry.Follower?.Dispose();
        }
    }

    private Entry GetEntry(OpenText text)
    {
        if (!_entries.TryGetValue(text, out var entry))
        {
            _entries[text] = entry = new Entry(text);
            entry.Follower = new Follower<(int, bool, string?, bool, TextFormat, FileStamp?)>(() => (text.Document.Version, text.IsChanged, text.Path, text.IsInWork, text.Document.Format, text.BaseStamp), state => OnChanged(entry, state.Item2)).Start();
        }

        return entry;
    }

    private void Follow(OpenText[] texts)
    {
        foreach (var text in texts)
        {
            GetEntry(text);
        }

        foreach (var (text, entry) in _entries.Where(entry => !texts.Contains(entry.Key)).ToArray())
        {
            // The tab was closed, and the user has said what becomes of the changes.
            _entries.Remove(text);
            entry.Follower?.Dispose();
            entry.IsClosed = true;
            Work(entry);
        }
    }

    private void OnChanged(Entry entry, bool isChanged)
    {
        if (!entry.Text.IsInWork)
        {
            entry.Before = isChanged && !entry.Text.Document.IsLoading ? entry.Text.Document.CurrentSnapshot : null;
        }

        if (!isChanged)
        {
            // A text that was saved must not come back at the next start.
            Work(entry);
        }
        else if (!entry.IsWaiting)
        {
            entry.IsWaiting = true;
            WorkLater(entry);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void WorkLater(Entry entry)
    {
        await Task.Delay(entry.Pause, _session.Time);
        await entry.Last;
        entry.IsWaiting = false;
        if (!_session.HasEnded && !entry.IsClosed)
        {
            Work(entry);
        }
    }

    /// <summary>Writes the text or deletes what was kept, behind what it did before.</summary>
    private void Work(Entry entry)
    {
        using var untracked = Run.Untracked();
        var (text, before) = (entry.Text, entry.Last);

        // A text in work takes the place of what is selected, and that can come back. So what was there before counts, until there is a result.
        var isInWork = text.IsInWork;
        if (entry.IsClosed || !(isInWork ? entry.Before is not null : text.IsChanged))
        {
            entry.Written = null;
            if (entry.IsThere)
            {
                entry.IsThere = false;
                entry.Last = DiskThread.Run(() =>
                {
                    before.Wait();
                    try
                    {
                        _store.Delete(entry.Id);
                    }
                    catch (Exception exception) when (DiskThread.IsFromDisk(exception))
                    {
                        // The next start shows a text that is saved already. That is better than one that is lost.
                    }

                    return true;
                });
            }

            return;
        }

        var document = text.Document;
        var key = (Text: isInWork ? entry.Before! : document.CurrentSnapshot, text.Path, document.Format, text.BaseStamp);
        if (document.IsLoading || (key == entry.Written && entry.Last is not { IsCompletedSuccessfully: true, Result: false }))
        {
            return;
        }

        var kept = new KeptText(entry.Id, text.Path, text.Name, key.BaseStamp, key.Format, key.Text);
        entry.IsThere = true;
        entry.Written = key;
        entry.Last = DiskThread.Run(() =>
        {
            before.Wait();
            var start = TimeProvider.System.GetTimestamp();
            var isKept = true;
            try
            {
                _store.Write(kept);
            }
            catch (Exception exception) when (DiskThread.IsFromDisk(exception))
            {
                isKept = false;
                DiskThread.Tell(_dispatcher, static failure => failure.Keeper.OnFailed(failure.Message), (Keeper: this, exception.Message));
            }

            // A text of 100 MB must not keep the disk busy all the time.
            var time = TimeProvider.System.GetElapsedTime(start) * 10;
            entry.Pause = time > s_pause ? time : s_pause;
            return isKept;
        });
    }

    private void OnFailed(string message)
    {
        if (!_hasFailed)
        {
            // Once is enough. It is tried again with the next change.
            _hasFailed = true;
            _session.Say($"Changes that are not saved cannot be kept for a crash. {message}");
        }
    }

    private sealed class Entry(OpenText text)
    {
        public OpenText Text => text;

        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public Run? Follower { get; set; }

        /// <summary>Gets or sets the text with changes as it was when no input method had hidden a part of it, or <see langword="null"/> when it had none.</summary>
        public TextSnapshot? Before { get; set; }

        /// <summary>Gets or sets what the last write was about.</summary>
        public (TextSnapshot, string?, TextFormat, FileStamp?)? Written { get; set; }

        /// <summary>Gets or sets the last work on the disk. It says whether that was done, and never fails.</summary>
        public Task<bool> Last { get; set; } = Task.FromResult(true);

        public TimeSpan Pause { get; set; } = s_pause;

        public bool IsThere { get; set; }

        public bool IsWaiting { get; set; }

        public bool IsClosed { get; set; }
    }
}
