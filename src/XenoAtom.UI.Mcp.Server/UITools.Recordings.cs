// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Text;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp.Recordings;

namespace XenoAtom.UI.Mcp.Server;

// What a person does in the window of the inspector: record, open a recording, choose a frame, and point at a node.
partial class UITools
{
    private const int MaxRecordings = 5;
    private const int MaxTextLines = 5_000;

    // A pointer on its way to somewhere else does not point.
    private static readonly TimeSpan s_timeToPoint = TimeSpan.FromMilliseconds(400);

    private readonly List<Recorder> _recorders = [];
    private readonly List<(InspectedAppEntry Entry, RecordedApp App)> _recordings = [];
    private int _lastRecording;

    private async Task<string> RecordAppAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        return arguments.GetRequiredText("action") switch
        {
            "start" => await StartRecordingAsync(arguments, cancellationToken).ConfigureAwait(false),
            "film" => await StartFilmAsync(arguments, cancellationToken).ConfigureAwait(false),
            "texts" => await WriteTextsAsync(arguments, cancellationToken).ConfigureAwait(false),
            "save" => await SaveRecordingAsync(arguments, cancellationToken).ConfigureAwait(false),
            "open" => await OpenRecordingAsync(arguments, cancellationToken).ConfigureAwait(false),
            "close" => await CloseRecordingAsync(arguments, cancellationToken).ConfigureAwait(false),
            var other => throw new UIToolException($"There is no action \"{other}\". The actions are start, film, texts, save, open and close."),
        };
    }

    private async Task<string> StartRecordingAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        var (entry, app) = await ConnectToAsync(arguments, cancellationToken).ConfigureAwait(false);
        if (app is RecordedApp)
        {
            throw new UIToolException("This is a recording already.");
        }

        lock (_lock)
        {
            if (_recorders.Find(recorder => recorder.Entry.Key == entry.Key) is { } running)
            {
                return $"{entry.Name} is recorded since {WriteTime(running.Start)} already. save writes the file, and close ends it without one.";
            }

            CheckRecorders();
        }

        var recorder = await Recorder.StartAsync(entry, app, cancellationToken).ConfigureAwait(false);
        lock (_lock)
        {
            // Another call can have been faster.
            if (_recorders.Exists(other => other.Entry.Key == entry.Key) || _recorders.Count >= MaxRecordings)
            {
                recorder.Stop();
                CheckRecorders();
                return $"{entry.Name} is recorded already.";
            }

            _recorders.Add(recorder);
        }

        return $"{entry.Name} is recorded now. Do what you want to have in the recording, then call ui_record with save and a path.";

        void CheckRecorders()
        {
            if (_recorders.Count >= MaxRecordings)
            {
                throw new UIToolException($"{MaxRecordings} apps are recorded already: {string.Join(", ", _recorders.Select(static recorder => $"\"{recorder.Entry.Key}\" ({recorder.Entry.Name})"))}. Save or close one.");
            }
        }
    }

    private async Task<string> WriteTextsAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        var parts = GetParts(arguments, RecordingTexts.Names | RecordingTexts.Values | RecordingTexts.Messages);
        var most = arguments.GetCount("lines", 100, MaxTextLines);
        var (draft, recorder) = await CreateDraftAsync(arguments, cancellationToken).ConfigureAwait(false);
        var text = new StringBuilder($"{Write(draft.Recording)} are there.\n");
        Add(RecordingTexts.Names, "names, the ids of nodes and the names of states", draft.Names);
        Add(RecordingTexts.Values, "values, what was shown or typed, and pressed keys", draft.Values);
        Add(RecordingTexts.Messages, "messages, exceptions and warnings", draft.Messages);
        text.Append("The types of the visuals and the name of the app are always in a file.");
        return WriteEnd(text, recorder).ToString();

        void Add(RecordingTexts part, string name, IReadOnlyList<string> lines)
        {
            if (!parts.HasFlag(part))
            {
                return;
            }

            text.Append(CultureInfo.InvariantCulture, $"{lines.Count} {name}{(lines.Count == 0 ? "" : ":")}\n");
            foreach (var line in lines.Take(most))
            {
                text.Append("  ").Append(line.ReplaceLineEndings(" ")).Append('\n');
            }

            if (lines.Count > most)
            {
                text.Append(CultureInfo.InvariantCulture, $"  … {lines.Count - most} more. Give more lines to see them all.\n");
            }
        }
    }

    private async Task<string> SaveRecordingAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        var path = Path.GetFullPath(arguments.GetRequiredText("path"));
        var parts = GetParts(arguments, RecordingTexts.Names);
        var overwrite = arguments.GetFlag("overwrite");
        if (Directory.Exists(path) || !Directory.Exists(Path.GetDirectoryName(path)))
        {
            throw new UIToolException($"{path} is no file in a folder that is there. Nothing was written.");
        }

        if (Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            return await SaveFilmAsync(arguments, path, cancellationToken).ConfigureAwait(false);
        }

        const string GoesOn = "and a recording goes on";
        VerifyIsNew(path, overwrite, GoesOn);
        var (draft, recorder) = await CreateDraftAsync(arguments, cancellationToken).ConfigureAwait(false);
        var recording = draft.Create(parts, draft);
        var bytes = await Task.Run(() => RecordingFile.Write(recording), cancellationToken).ConfigureAwait(false);
        await WriteFileAsync(path, bytes, overwrite, GoesOn).ConfigureAwait(false);
        var texts = new List<string>();
        var left = new List<string>();
        Add(RecordingTexts.Names, "names", draft.Names.Count);
        Add(RecordingTexts.Values, "values", draft.Values.Count);
        Add(RecordingTexts.Messages, "messages", draft.Messages.Count);
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"Saved {Write(recording)} into {path}, {(bytes.Length + 1023) / 1024} KB.\n");
        text.Append("Texts of the app in it: ").Append(texts.Count == 0 ? "none" : string.Join(", ", texts)).Append('.');
        text.Append(left.Count == 0 ? "" : $" Left out: {string.Join(", ", left)}. include takes them.");
        WriteEnd(text, recorder);
        if (recorder is not null)
        {
            Remove(recorder);
            text.Append("\nThe recording has ended.");
        }

        return text.ToString();

        void Add(RecordingTexts part, string name, int count)
        {
            if (count > 0)
            {
                (parts.HasFlag(part) ? texts : left).Add(string.Create(CultureInfo.InvariantCulture, $"{count} {name}"));
            }
        }
    }

    private async Task<string> OpenRecordingAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        var path = Path.GetFullPath(arguments.GetRequiredText("path"));
        var recording = await Task.Run(
            () =>
            {
                using var file = File.OpenRead(path);
                return RecordingFile.Read(file);
            },
            cancellationToken).ConfigureAwait(false);
        InspectedAppEntry entry;
        lock (_lock)
        {
            if (_recordings.Count >= MaxRecordings)
            {
                throw new UIToolException($"{MaxRecordings} recordings are open already: {string.Join(", ", _recordings.Select(static open => $"\"{open.Entry.Key}\""))}. Close one.");
            }

            entry = new InspectedAppEntry(string.Create(CultureInfo.InvariantCulture, $"recording-{++_lastRecording}"), recording.App, $"the recording {path}");
            _recordings.Add((entry, new RecordedApp(recording)));
        }

        var windows = recording.Frames.Select(static frames => $"[{frames.Window}]").Concat(recording.Windows.Select(static window => $"[{window.Window}]")).Distinct().ToArray();
        return $"{entry.Name}, app: \"{entry.Key}\". It has {Write(recording)}{(windows.Length > 0 ? $", of {string.Join(", ", windows)}" : "")}.\nui_explain tells what it did, with frames \"late\" which frames were late, and ui_tree what was there at the end.";
    }

    private async Task<string> CloseRecordingAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        if (FindFilm(arguments.GetText("app")) is { } film)
        {
            lock (_lock)
            {
                _films.Remove(film);
            }

            await film.StopAsync().ConfigureAwait(false);
            return $"The film of {film.Entry.Name} has ended. Nothing was written.";
        }

        if (FindRecorder(arguments.GetText("app")) is { } recorder)
        {
            Remove(recorder);
            return $"The recording of {recorder.Entry.Name} has ended. Nothing was written.";
        }

        if ((await FindAsync(arguments.GetText("app"), cancellationToken).ConfigureAwait(false)) is [var entry])
        {
            lock (_lock)
            {
                if (_recordings.RemoveAll(open => open.Entry.Key == entry.Key) > 0)
                {
                    return $"{entry.Key} is closed.";
                }
            }
        }

        throw new UIToolException("Nothing is recorded there, and no recording is open under this name. app_list shows both.");
    }

    /// <summary>Reads what a file would have: from a recording that runs, or once from the app.</summary>
    private async Task<(RecordingDraft Draft, Recorder? Recorder)> CreateDraftAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        // The app can have ended since, and then nothing else knows it.
        if (FindRecorder(arguments.GetText("app")) is { } recorder)
        {
            return (await recorder.CreateDraftAsync(cancellationToken).ConfigureAwait(false), recorder);
        }

        var (entry, app) = await ConnectToAsync(arguments, cancellationToken).ConfigureAwait(false);
        return app is RecordedApp
            ? throw new UIToolException("This is a recording already. Copy its file to give it to somebody.")
            : (await Recorder.ReadAsync(entry, app, cancellationToken).ConfigureAwait(false), null);
    }

    /// <summary>Finds a recording that runs, also of an app that has ended. Without a name it is the only one.</summary>
    private Recorder? FindRecorder(string? name)
    {
        lock (_lock)
        {
            var found = _recorders.FindAll(recorder => name is null || recorder.Entry.Key == name);
            if (found.Count == 0)
            {
                found = _recorders.FindAll(recorder => recorder.Entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            }

            return found.Count <= 1 ? found.FirstOrDefault() : throw new UIToolException($"Several apps are recorded. Say which one with \"app\": {string.Join(", ", found.Select(static recorder => $"\"{recorder.Entry.Key}\" ({recorder.Entry.Name})"))}.");
        }
    }

    private void Remove(Recorder recorder)
    {
        lock (_lock)
        {
            _recorders.Remove(recorder);
        }

        recorder.Stop();
    }

    private IReadOnlyList<InspectedAppEntry> GetRecordings()
    {
        lock (_lock)
        {
            return [.. _recordings.Select(static open => open.Entry)];
        }
    }

    private Task<IInspectedApp> ConnectToAsync(InspectedAppEntry entry, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (_recordings.Find(open => open.Entry.Key == entry.Key).App is { } recording)
            {
                return Task.FromResult<IInspectedApp>(recording);
            }
        }

        return IntroduceAsync(apps.ConnectAsync(entry.Key, cancellationToken), cancellationToken);
    }

    /// <summary>Adds the open recordings to the list of the apps, and says what is recorded.</summary>
    private void WriteRecordings(StringBuilder text)
    {
        lock (_lock)
        {
            foreach (var (entry, _) in _recordings)
            {
                text.Append(CultureInfo.InvariantCulture, $"\n{entry.Name}, app: \"{entry.Key}\", {entry.Description}");
            }

            foreach (var film in _films)
            {
                text.Append(CultureInfo.InvariantCulture, $"\n{film.Entry.Name} (\"{film.Entry.Key}\") is filmed.{(film.End is { } end ? $" {end} ui_record can still save it." : "")}");
            }

            foreach (var recorder in _recorders)
            {
                text.Append(CultureInfo.InvariantCulture, $"\n{recorder.Entry.Name} (\"{recorder.Entry.Key}\") is recorded since {WriteTime(recorder.Start)}.{(recorder.End is { } end ? $" {end} ui_record can still save it." : "")}");
            }
        }
    }

    private static RecordingTexts GetParts(UIToolArguments arguments, RecordingTexts missing)
    {
        if (!arguments.Has("include"))
        {
            return missing;
        }

        var parts = RecordingTexts.None;
        foreach (var name in arguments.GetTexts("include"))
        {
            parts |= name switch
            {
                "names" => RecordingTexts.Names,
                "values" => RecordingTexts.Values,
                "messages" => RecordingTexts.Messages,
                _ => throw new UIToolException($"\"include\" cannot have \"{name}\". It can have names, values and messages."),
            };
        }

        return parts;
    }

    private static StringBuilder WriteEnd(StringBuilder text, Recorder? recorder) => recorder?.End is { } end
        ? text.Append('\n').Append(end).Append(" Its values and messages are gone, because nobody can say any more whether one is a secret now. The tree is the one from the start of the recording.")
        : text;

    private static string Write(Recording recording)
        => $"{FrameWriter.Count(recording.Frames.Sum(static frames => frames.Frames.Count), "frame")}, {FrameWriter.Count(recording.Changes.Count, "change")}, {FrameWriter.Count(recording.Messages.Count, "message")} and {FrameWriter.Count(recording.Nodes.Count, "node")}";

    private static string WriteTime(DateTimeOffset time) => time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>Lists frames, or tells all about one.</summary>
    private async Task<string> ExplainFramesAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        const int DefaultLines = 60;
        var kind = arguments.GetText("frames");
        var scene = arguments.GetText("frame") is null ? (int?)null : arguments.GetCount("frame", 0, int.MaxValue);
        if (kind is not (null or "late" or "all") || (kind is not null && scene is not null))
        {
            throw new UIToolException("Give either \"frame\", a number, or \"frames\", which is late or all.");
        }

        if (arguments.GetNumber("seconds") is <= 0)
        {
            throw new UIToolException("\"seconds\" must be more than 0.");
        }

        var lines = arguments.GetCount("lines", DefaultLines, ExplainQuery.LargestMaxLines);
        var (entry, app) = await ConnectToAsync(arguments, cancellationToken).ConfigureAwait(false);
        var window = (await app.ProbeAsync(new ProbeRequest(arguments.GetText("node")), cancellationToken).ConfigureAwait(false)).Window
            ?? throw new UIToolException("There is no window.");
        Recorder? recorder;
        lock (_lock)
        {
            recorder = _recorders.Find(recorder => recorder.Entry.Key == entry.Key);
        }

        if (recorder is { End: null })
        {
            return await recorder.UseAsync(window, WriteAsync, cancellationToken).ConfigureAwait(false);
        }

        var run = new AppRun(new RunningApp(entry.Key, entry.Name, 0, default, ""), cancellationToken) { Client = app };
        try
        {
            var history = run.GetHistory(window);
            await run.ReadFramesAsync(history).ConfigureAwait(false);
            return await WriteAsync(run, history).ConfigureAwait(false);
        }
        finally
        {
            run.End();
        }

        async Task<string> WriteAsync(AppRun run, FrameHistory history)
        {
            if (scene is not { } number)
            {
                // Without a limit all of them count that are there.
                var seconds = arguments.GetNumber("seconds") ?? FrameWriter.GetLength(history);
                return string.Join('\n', FrameWriter.WriteList(history, seconds, kind == "late", lines));
            }

            var causes = await run.ReadCausesAsync(window, number, static () => true).ConfigureAwait(false);
            if (FrameWriter.WriteScene(history, number, causes, lines) is { } answer)
            {
                return string.Join('\n', answer);
            }

            var known = history.Frames.Where(static frame => !frame.Frame.IsOfPopup).Select(static frame => frame.Frame.Scene).ToArray();
            throw new UIToolException(known.Length == 0
                ? $"No frame of [{window}] is known."
                : string.Create(CultureInfo.InvariantCulture, $"Frame {number} of [{window}] is not known. It was replaced before it was drawn, or was too long ago. Known are frames from {known.Min()} to {known.Max()}."));
        }
    }

    private async Task<string> FindAtAsync(UIToolArguments arguments, Place place, CancellationToken cancellationToken)
    {
        var app = await ConnectAsync(arguments, cancellationToken).ConfigureAwait(false);
        var window = arguments.GetText("window");
        var node = (await app.PickAsync(new PickRequest([place], window), cancellationToken).ConfigureAwait(false)).Nodes is [{ } found] ? found : null;
        var visual = (await app.PickAsync(new PickRequest([place], window, IsVisual: true), cancellationToken).ConfigureAwait(false)).Nodes is [{ } innermost] ? innermost : null;
        return (node ?? visual) is null ? "Nothing is there: the place is outside of the window." : WriteFound(node, visual);
    }

    private async Task<string> FindUnderPointerAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        var seconds = arguments.GetText("timeout") is null ? 0 : arguments.GetCount("timeout", 0, (int)WaitQuery.MaxSeconds);
        var app = await ConnectAsync(arguments, cancellationToken).ConfigureAwait(false);
        if (await WaitForPointerAsync(app, TimeSpan.FromSeconds(seconds), cancellationToken).ConfigureAwait(false) is not { } target)
        {
            return seconds == 0
                ? "The pointer is over no window of the app. Ask the user to point at the node, and call this again with a timeout."
                : "The time is over, and the pointer has not rested on a node of the app.";
        }

        // The innermost one is often a panel or the text in a button. What a person means is the nearest one that they perceive.
        var visual = (await app.GetTreeAsync(new TreeQuery(target, IsVisual: true, MaxNodes: 1), cancellationToken).ConfigureAwait(false)).Nodes is [var innermost, ..] ? innermost : null;
        var (page, nodes) = await app.ReadTreeAsync(new TreeQuery(MaxNodes: MaxSearchedNodes, Open: [], Reveal: target), cancellationToken).ConfigureAwait(false);
        return WriteFound(nodes.Find(node => node.Node == page.Revealed), visual);
    }

    /// <summary>Waits until the pointer rests on a node. Without time it tells the one that is there now.</summary>
    private static async Task<string?> WaitForPointerAsync(IInspectedApp app, TimeSpan time, CancellationToken cancellationToken)
    {
        using var end = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var states = app.WatchAsync(new WatchRequest(HasPointer: true), end.Token).GetAsyncEnumerator(end.Token);
        Task<bool>? next = null;
        try
        {
            var start = Stopwatch.GetTimestamp();
            var (target, since) = (default(string), start);
            while (true)
            {
                next ??= states.MoveNextAsync().AsTask();
                if (time > TimeSpan.Zero)
                {
                    // The app also tells of other changes, so it counts how long the node is the same, and not how long nothing is heard.
                    var left = time - Stopwatch.GetElapsedTime(start);
                    var rest = target is null ? left : s_timeToPoint - Stopwatch.GetElapsedTime(since);
                    if (rest <= TimeSpan.Zero || left <= TimeSpan.Zero)
                    {
                        return rest <= TimeSpan.Zero ? target : null;
                    }

                    if (await Task.WhenAny(next, Task.Delay(rest < left ? rest : left, end.Token)).ConfigureAwait(false) != next)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        continue;
                    }
                }

                if (!await next.ConfigureAwait(false))
                {
                    return null;
                }

                next = null;
                if (states.Current.PointerTarget != target)
                {
                    (target, since) = (states.Current.PointerTarget, Stopwatch.GetTimestamp());
                }

                if (time == TimeSpan.Zero)
                {
                    return target;
                }
            }
        }
        finally
        {
            await end.CancelAsync().ConfigureAwait(false);
            if (next is not null)
            {
                // An enumerator cannot be closed while it moves.
                await ((Task)next).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }

            await states.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static string WriteFound(NodeInfo? node, NodeInfo? visual)
    {
        var text = new StringBuilder();
        if (node is not null)
        {
            text.Append(node.Line).Append(", ").Append(Write(node.Bounds));
        }

        if (visual is not null && visual.Number != node?.Number)
        {
            text.Append(text.Length > 0 ? "\n" : "").Append("the innermost visual there: ").Append(visual.Line).Append(", ").Append(Write(visual.Bounds));
        }

        return text.Length > 0 ? text.ToString() : "The node is not there any more.";
    }
}
