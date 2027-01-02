// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Writes down why something was measured or drawn, while somebody listens: the input, the values that its handler has written, and what had to run again.
/// It keeps the last 1,000 entries.
/// </summary>
/// <remarks>
/// <code>
/// using var listening = AppInspector.Get(app).Changes.Listen();
/// // Later
/// Console.WriteLine(AppInspector.Get(app).Changes);
/// </code>
/// <para>
/// All methods belong to the UI thread. A value is told after somebody has read it, because before this its change has no effect. The value of a secret is
/// never told, and neither is the one of a <c>State</c> that a secret visual follows or has read.
/// </para>
/// </remarks>
public sealed class ChangeLog
{
    /// <summary>The number of entries that are kept.</summary>
    internal const int Capacity = 1000;

    private readonly Application _application;
    private Recorder? _recorder;
    private int _listeners;

    internal ChangeLog(Application application) => _application = application;

    /// <summary>Gets who writes, while somebody listens.</summary>
    internal ChangeRecorder? CurrentRecorder => _recorder;

    /// <summary>Gets the number of the newest entry, or 0. It can become smaller by one, when nobody needs this entry.</summary>
    internal long LastNumber => _recorder?.LastNumber ?? 0;

    /// <summary>Called on the UI thread when it begins to work on an input, an action of a tool or a window. Who listens must not throw.</summary>
    internal event Action? WorkBegan;

    /// <summary>Starts the log, unless somebody listens already.</summary>
    /// <returns>Dispose it on the UI thread to stop listening. The last one ends the log and frees its memory.</returns>
    /// <exception cref="InvalidOperationException">
    /// The calling thread is not the UI thread, the application has ended, or the thread has another <see cref="ChangeListener"/>.
    /// </exception>
    public IDisposable Listen()
    {
        _application.Dispatcher.VerifyAccess();
        if (_listeners == 0)
        {
            var recorder = new Recorder(this, _application);
            recorder.Start();
            _application.Changes = _recorder = recorder;
            _application.Ended += Stop;
            _application.SceneIsReady += recorder.EndTurn;
        }

        Interlocked.Increment(ref _listeners);
        return new Listener(this);
    }

    /// <summary>Gets what has happened, the oldest entry first.</summary>
    /// <returns>The entries. There are none when nobody listens.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public ImmutableArray<ChangeEntry> GetEntries() => GetEntries(after: 0);

    /// <summary>Gets what has happened since an entry, the oldest one first.</summary>
    /// <param name="after">The <see cref="ChangeEntry.Number"/> of the last entry that the caller knows.</param>
    /// <returns>The entries.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public ImmutableArray<ChangeEntry> GetEntries(long after)
    {
        _application.Loop.Dispatcher?.VerifyAccess();
        return _recorder?.GetEntries(after) ?? [];
    }

    /// <summary>Gets why a visual has run again: its runs, and for each one the changes that have led to it.</summary>
    /// <param name="target">The visual. For what was drawn it is also the root of its group, see <see cref="VisualDetails.Group"/>.</param>
    /// <returns>The entries, the oldest one first.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public ImmutableArray<ChangeEntry> Explain(NodeRef target) => FindRuns(GetEntries(), target, group: default);

    /// <summary>Gets why a visual and the group with which it is recorded have run again, with the scenes that came of it.</summary>
    /// <param name="target">The visual.</param>
    /// <param name="group">The root of its group.</param>
    /// <param name="window">Its window.</param>
    /// <returns>The entries, the oldest one first.</returns>
    internal ImmutableArray<ChangeEntry> Explain(NodeRef target, NodeRef group, NodeRef window) => Explain(GetEntries(), target, group, window);

    /// <summary>Gets the same from entries that somebody has kept.</summary>
    internal static ImmutableArray<ChangeEntry> Explain(ImmutableArray<ChangeEntry> entries, NodeRef target, NodeRef group, NodeRef window)
    {
        var runs = FindRuns(entries, target, group);
        var found = ImmutableArray.CreateBuilder<ChangeEntry>();
        var next = 0;
        foreach (var scene in entries.Where(entry => entry.Kind == ChangeKind.Scene && entry.Target == window))
        {
            var start = next;
            while (next < runs.Length && runs[next].Number < scene.Number)
            {
                found.Add(runs[next++]);
            }

            if (next > start)
            {
                found.Add(scene);
            }
        }

        found.AddRange(runs.AsSpan()[next..]);
        return found.DrainToImmutable();
    }

    private static ImmutableArray<ChangeEntry> FindRuns(ImmutableArray<ChangeEntry> entries, NodeRef target, NodeRef group)
    {
        var wanted = new HashSet<long>();
        for (var i = entries.Length - 1; i >= 0; i--)
        {
            var entry = entries[i];
            var isRun = entry.Kind == ChangeKind.Run && (entry.Target == target || (entry.Run == RunKind.Record && !group.IsNone && entry.Target == group));
            if (isRun || wanted.Contains(entry.Number))
            {
                wanted.Add(entry.Number);
                wanted.Add(entry.Cause);
            }
        }

        return [.. entries.Where(entry => wanted.Contains(entry.Number))];
    }

    /// <summary>Writes each scene, and below it what has led to it.</summary>
    /// <returns>The lines.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public override string ToString() => Write(GetEntries());

    /// <summary>Writes entries as text: each scene, and below it what has led to it.</summary>
    /// <param name="entries">The entries, the oldest one first.</param>
    /// <returns>The lines.</returns>
    public static string Write(ImmutableArray<ChangeEntry> entries) => ChangeWriter.Write(entries.IsDefault ? [] : entries);

    /// <summary>Gets what a run does.</summary>
    internal static RunKind GetKind(Run run) => Describe(run).Kind;

    private static (RunKind Kind, Visual? Visual) Describe(Run run) => run switch
    {
        MeasureRun measure => (RunKind.Measure, measure.Visual),
        ArrangeRun arrange => (RunKind.Arrange, arrange.Visual),
        RecordRun record => (RunKind.Record, record.Root),
        BuildRun build => (RunKind.Build, build.Structure),
        GroupRun group => (RunKind.Group, group.Window),
        _ => (RunKind.None, null),
    };

    private void Leave()
    {
        // After the end of the application its thread can come here once more.
        _application.Loop.Dispatcher?.VerifyAccess();
        if (Interlocked.Decrement(ref _listeners) == 0)
        {
            Stop();
        }
    }

    /// <summary>Lets the thread go, which can get another application.</summary>
    private void Stop()
    {
        _application.Ended -= Stop;
        if (_recorder is { } recorder)
        {
            _application.SceneIsReady -= recorder.EndTurn;
            recorder.Stop();
        }

        _application.Changes = _recorder = null;
    }

    private sealed class Listener(ChangeLog log) : IDisposable
    {
        private ChangeLog? _log = log;

        public void Dispose() => Interlocked.Exchange(ref _log, null)?.Leave();
    }

    /// <summary>An entry as it is kept. A number becomes text when somebody reads the log.</summary>
    private struct Entry
    {
        public long Number;
        public long Cause;
        public ChangeKind Kind;
        public NodeRef Target;
        public string Subject;
        public string? Id;
        public string? Name;
        public object? Old;
        public object? New;
        public bool HasOld;
        public bool IsSecret;

        // The values of the app that this one was made from, to find them again when one of them turns out to be a secret. The app can still lose them.
        public (OwnerName Owner, BindingAccessor Property)[]? Behind;
        public RunKind Run;
        public int Window;
        public RunKind Writer;
        public NodeRef WriterTarget;
        public bool IsRepeat;
        public int Visuals;
        public long Scene;
        public TimeSpan Time;

        // What is needed to ask the visual whether it is a secret. It is empty once this is done, so that the log keeps nothing of the app alive.
        public Visual? WrittenVisual;
        public Binding Value;
        public Run? Woken;
    }

    /// <summary>
    /// Writes the entries. It hears of a write while it goes on, and then a control can have one half of its state from before. So no code of a control runs
    /// until the handler is done, see <see cref="Ask"/>.
    /// </summary>
    private sealed class Recorder(ChangeLog log, Application application) : ChangeRecorder
    {
        private static readonly object s_same = new();

        private readonly Entry[] _entries = new Entry[Capacity];
        private readonly WriteListener _listener = new();
        private readonly SecretValues _secrets = new();
        private readonly ConditionalWeakTable<object, OwnerName> _names = [];

        // What the text of each label was made from. When the next text comes, its runs have read something else.
        private readonly ConditionalWeakTable<Visual, (OwnerName Owner, BindingAccessor Property)[]> _labels = [];

        // The same for a property whose source has gone. It still has the last value of it, until somebody writes another one.
        private readonly ConditionalWeakTable<object, Dictionary<string, (OwnerName Owner, BindingAccessor Property)[]>> _left = [];

        // The runs that were woken in this turn, and the last entry of each.
        private readonly Dictionary<Run, long> _runs = [];
        private long _last;

        // The input or the action of a tool that is handled now. It gets an entry when it changes something.
        private Window? _inputWindow;
        private InputEvent _input;
        private Visual? _inputTarget;
        private bool _isInputSecret;
        private bool _isText;
        private (string Name, NodeRef Target, string Subject, string? Id) _tool;
        private long _cause;

        // The keys that went down in a secret. Another visual can get the focus before they go up.
        private readonly HashSet<Key> _secretKeys = [];
        private long _secretInputs;

        // What the UI thread works on, for another thread. It has no values and no keys, so it needs no search for secrets.
        private readonly Lock _activityLock = new();
        private (ChangeEntry What, long Start)? _activity;
        private readonly ConditionalWeakTable<Window, StrongBox<long>> _lastCauses = [];
        private long? _lastCause;

        // The write that is told now.
        private object? _old;
        private (OwnerName Owner, BindingAccessor Property)[] _behindOld = [];
        private bool _hadSource;
        private bool _hasOld;
        private long _write;
        private bool _isWriteKept;
        private long _firstChange;
        private bool _hasChange;
        private bool _hasScene;

        // What nobody has asked yet: the visuals that have come, and the entries after this one. The answers are kept while it asks.
        private readonly List<(Visual Visual, Visual? Parent)> _attached = [];
        private readonly Dictionary<Visual, bool> _answers = [];
        private Func<Visual, bool>? _isSecret;
        private Func<Visual, bool>? _askOnce;
        private long _lastAsked;
        private bool _isAsking;
        private bool _hasNewSecrets;

        private TimeProvider Clock => application.TimeProvider;

        public long LastNumber => _last;

        public void Start()
        {
            _secrets.Find(application);
            foreach (var window in application.SystemWindows)
            {
                FindLabels(window);
                foreach (var layer in window.Layers)
                {
                    FindLabels(layer);
                }
            }

            _listener.Recorder = this;
            _listener.Start();

            void FindLabels(Visual visual)
            {
                // One that waits for the layout shows a text from before, and nobody knows what this one was made from.
                if (visual is TextBlock label && !label.GetRuns().Any(static run => run.IsInvalid))
                {
                    _labels.Add(label, GetBehind(new Binding<ShownText>(label, label.Bind.Layout.Accessor)));
                }

                foreach (var child in visual.UntrackedChildren)
                {
                    FindLabels(child);
                }
            }
        }

        public void Stop() => _listener.Stop();

        public override void BeginInput(Window window, in InputEvent input)
        {
            EndInput();
            (_inputWindow, _input) = (window, input);
            _inputTarget = input.IsPointer ? window.FindTarget(input.Target) : window.FocusedVisual;
            if (input.Kind is InputEventKind.KeyDown or InputEventKind.KeyUp)
            {
                // A handler can move the focus before it changes something.
                var isInSecret = _inputTarget is { } target && SnapshotBuilder.IsSecret(target);
                var isHeld = _secretKeys.Contains(input.Key) && (input.Kind == InputEventKind.KeyUp || input.IsRepeat);
                _isInputSecret = isInSecret || isHeld;
                CountSecretInput();
                _ = _isInputSecret && input.Kind == InputEventKind.KeyDown ? _secretKeys.Add(input.Key) : _secretKeys.Remove(input.Key);
            }

            TellCause(window);
        }

        public override void BeginText(Window window)
        {
            EndInput();
            (_inputWindow, _inputTarget, _input) = (window, window.FocusedVisual, default);
            _isText = true;
            _isInputSecret = _inputTarget is { } target && SnapshotBuilder.IsSecret(target);
            CountSecretInput();
            TellCause(window);
        }

        public override long SecretInputs => Volatile.Read(ref _secretInputs);

        private void CountSecretInput() => Volatile.Write(ref _secretInputs, _secretInputs + (_isInputSecret ? 1 : 0));

        public override void EndInput()
        {
            Ask();
            (_inputWindow, _inputTarget, _isInputSecret, _isText) = (null, null, false, false);
            _tool = default;
            _cause = 0;
            SetActivity(null);
        }

        public override void BeginTool(string name, Visual visual)
        {
            EndInput();
            _tool = (name, visual.GetNodeRef(), SnapshotBuilder.GetTypeName(visual), visual.Id);
            TellCause(visual.SystemWindow);
        }

        public override void BeginUpdate()
        {
            EndInput();
            SetActivity(new ChangeEntry { Kind = ChangeKind.Tool, Subject = "", Name = "the layout and the drawing of a window" });
        }

        public override (string Text, TimeSpan Time)? GetActivity()
        {
            lock (_activityLock)
            {
                return _activity is var (what, start) ? (what.ToString(), Clock.GetElapsedTime(start)) : null;
            }
        }

        private void SetActivity(ChangeEntry? what)
        {
            lock (_activityLock)
            {
                _activity = what is { } value ? (value, Clock.GetTimestamp()) : null;
            }

            if (what is not null)
            {
                log.WorkBegan?.Invoke();
            }
        }

        public override TimeSpan? GetTimeSinceCause(Window window)
            => (_lastCauses.TryGetValue(window, out var last) ? last.Value : _lastCause) is { } start ? Clock.GetElapsedTime(start) : null;

        private void TellCause(Window? window)
        {
            var now = Clock.GetTimestamp();
            _lastCause = now;
            if (window is not null)
            {
                _lastCauses.GetOrCreateValue(window).Value = now;
            }

            var entry = new Entry { Subject = "" };
            WriteCause(ref entry, hasKey: false);
            SetActivity(Format(entry));
        }

        /// <summary>All windows have run what was woken. Another window can still be hidden, and nobody asks for its runs then.</summary>
        public void EndTurn()
        {
            Ask();
            SetActivity(null);
            _runs.Clear();
            if (_hasScene)
            {
                (_hasScene, _hasChange) = (false, false);
            }
        }

        public override void Measured(Run run, Visual visual, SizeF64? old, SizeF64 now)
        {
            if (_runs.TryGetValue(run, out var number) && TryGet(number, out var index))
            {
                ref var entry = ref _entries[index];
                (entry.Old, entry.HasOld) = (old == now ? s_same : old, old is not null);
                entry.New = now;
            }

            FollowSecret(visual);
        }

        public override void Attached(Visual visual) => _attached.Add((visual, visual.Parent));

        public override void Arranged(Visual visual) => FollowSecret(visual);

        public override void Recorded(Run run, int visuals)
        {
            if (_runs.TryGetValue(run, out var number) && TryGet(number, out var index))
            {
                _entries[index].Visuals = visuals;
            }

            if (run is RecordRun group && _secrets.AddGroup(group.Root))
            {
                HideSecrets();
                HideKeys();
            }
        }

        public override void Published(Window window, long scene)
        {
            DropWrite();
            ref var entry = ref Add(ChangeKind.Scene, cause: 0);
            SetTarget(ref entry, window);
            entry.Scene = scene;
            entry.Time = _hasChange ? Clock.GetElapsedTime(_firstChange) : TimeSpan.Zero;
            _hasScene = true;
        }

        public void OnWriting(Binding value, Run? writer)
        {
            // The app can have read a secret since the last frame, which follows this value only now.
            if (writer is null && SecretValues.CanTell(value))
            {
                _hasNewSecrets |= _secrets.AddKnown();
            }

            _hasOld = ReactiveInspector.TryGetValue(value, out _old);
            _hadSource = !ReactiveInspector.GetOrigin(value).Source.IsEmpty;

            // The write can be another source for a property, and then nobody knows any more what it has followed.
            if (_old is not ShownText)
            {
                _behindOld = GetBehind(value);
            }
            else if (_labels.TryGetValue((Visual)value.Owner, out var behind))
            {
                _behindOld = behind;
            }
            else
            {
                _hasOld = _old is ShownText { Lines: null };
            }
        }

        public void OnWritten(Binding value, Run? writer)
        {
            var (old, hasOld, behindOld) = (_old, _hasOld, _behindOld);
            (_old, _hasOld, _behindOld) = (null, false, []);

            DropWrite();
            var hasNew = ReactiveInspector.TryGetValue(value, out var now);
            if (_hadSource && behindOld.Length > 0 && ReactiveInspector.GetOrigin(value).Source.IsEmpty)
            {
                _left.GetValue(value.Owner, static _ => [])[value.Accessor.Name] = behindOld;
            }
            else if (_left.TryGetValue(value.Owner, out var left))
            {
                left.Remove(value.Accessor.Name);
            }

            var behind = GetBehind(value);
            if (now is ShownText)
            {
                _labels.AddOrUpdate((Visual)value.Owner, behind);
            }

            // A label can show a secret openly. The log does not tell it, also not when the label shows something else from now on.
            behind = behindOld.Length == 0 || behindOld.AsSpan().SequenceEqual(behind) ? behind : [.. behind, .. behindOld];
            var isSecret = _secrets.IsKnown(value.Owner, value.Accessor.Name) || IsAnySecret(behind);

            // Another text is what the user sees of a change, also when its group waits already because of something else.
            _isWriteKept = writer is null || now is ShownText;
            if (_isWriteKept)
            {
                Touch();
            }

            ref var entry = ref Add(ChangeKind.Write, writer is null ? GetCause() : _runs.GetValueOrDefault(writer));
            _write = entry.Number;
            entry.Name = value.Accessor.Name;
            entry.IsSecret = isSecret;
            entry.Value = value;
            if (value.Owner is Visual visual)
            {
                SetTarget(ref entry, visual);
                entry.WrittenVisual = visual;
            }
            else
            {
                entry.Subject = GetName(value).Text;
            }

            entry.Behind = behind;
            (entry.Old, entry.HasOld) = isSecret ? (null, false) : (Keep(old), hasOld);
            entry.New = hasNew && !isSecret ? Keep(now) : null;
            if (writer is not null)
            {
                (entry.Writer, var by) = Describe(writer);
                entry.WriterTarget = by?.SystemWindow is null ? default : by.GetNodeRef();
            }
        }

        public void OnWoken(Run run, in RunInvalidation reason)
        {
            var isWrite = !reason.Source.IsEmpty && _write > 0;
            if (!isWrite)
            {
                DropWrite();
            }

            // Also what the layout writes counts now.
            _isWriteKept = true;
            Touch();

            var (kind, visual) = Describe(run);

            // A run can also wake another one itself, as each measure does with the arrange.
            var cause = isWrite ? _write : reason.Writer is { } by ? _runs.GetValueOrDefault(by) : GetCause();
            ref var entry = ref Add(ChangeKind.Run, cause);
            entry.Run = kind;
            entry.IsRepeat = reason.Writer is { } writer && kind != RunKind.None && writer.Order > run.Order;
            if (visual is not null)
            {
                SetTarget(ref entry, visual);
                _runs[run] = entry.Number;

                // It can follow this value, and nobody has known it yet.
                entry.Woken = isWrite ? run : null;
            }
            else
            {
                entry.Subject = run.ToString() ?? "";
            }
        }

        public ImmutableArray<ChangeEntry> GetEntries(long after)
        {
            if (_isAsking)
            {
                // A function of the app that runs for an answer wants to read, and nobody knows yet what is a secret.
                return [];
            }

            // What a secret has begun to follow since the last look.
            DropWrite();
            _isAsking = true;
            try
            {
                _hasNewSecrets |= _secrets.Find(application);
            }
            finally
            {
                _isAsking = false;
            }

            Ask();
            HideSecrets();
            var first = Math.Max(Math.Max(after, 0), _last - Capacity) + 1;
            if (first > _last)
            {
                return [];
            }

            var entries = ImmutableArray.CreateBuilder<ChangeEntry>((int)(_last - first + 1));
            for (var number = first; number <= _last; number++)
            {
                // An entry that nobody needed has replaced the oldest one.
                if (TryGet(number, out var index))
                {
                    entries.Add(Format(_entries[index]));
                }
            }

            return entries.DrainToImmutable();
        }

        private static ChangeEntry Format(in Entry entry)
        {
            var now = entry.IsSecret || entry.Kind is not (ChangeKind.Write or ChangeKind.Run) || (entry.Kind == ChangeKind.Run && entry.New is null) ? null : Text(entry.New);
            return new ChangeEntry
            {
                Number = entry.Number,
                Cause = entry.Cause,
                Kind = entry.Kind,
                Target = entry.Target,
                Subject = entry.Subject,
                Id = entry.Id,
                Name = entry.Name,
                OldValue = entry.IsSecret || !entry.HasOld ? null : ReferenceEquals(entry.Old, s_same) ? now : Text(entry.Old),
                NewValue = now,
                IsSecret = entry.IsSecret,
                Run = entry.Run,
                Window = entry.Window,
                Writer = entry.Writer,
                WriterTarget = entry.WriterTarget,
                IsRepeat = entry.IsRepeat,
                Visuals = entry.Visuals,
                Scene = entry.Scene,
                Time = entry.Time,
            };
        }

        private static string Text(object? value) => value is Description description ? description.Text : SourceReader.GetText(value);

        /// <summary>Gets something that says what a value was, and keeps no object of the app alive.</summary>
        private static object? Keep(object? value)
        {
            switch (value)
            {
                case null or string or Enum or decimal or TimeSpan or DateTime or DateTimeOffset or SizeF64 or PointF64 or InsetsF64 or ThemeColor:
                    return value;
                case ShownText shown:
                    return shown.Lines?.Text.ToString();
                case not null when value.GetType().IsPrimitive:
                    return value;
            }

            try
            {
                // A struct of the app can have an object in it.
                return new Description(SourceReader.GetText(value));
            }
            catch (Exception)
            {
                // The app writes a value now, and must not fail because of its text.
                return new Description(SnapshotBuilder.GetTypeName(value));
            }
        }

        private static void SetTarget(ref Entry entry, Visual visual)
        {
            entry.Target = visual.SystemWindow is null ? default : visual.GetNodeRef();
            entry.Window = visual.SystemWindow?.Number ?? 0;
            entry.Subject = SnapshotBuilder.GetTypeName(visual);
            entry.Id = visual.Id;
        }

        private OwnerName GetName(Binding value)
        {
            if (!_names.TryGetValue(value.Owner, out var name))
            {
                // The name of an object is its type, and a value such as a State can have one of its own.
                var text = value.Owner is ReactiveValue ? value.ToString() : SnapshotBuilder.GetTypeName(value.Owner);
                name = new OwnerName(text, value.Owner);
                _names.Add(value.Owner, name);
            }

            return name;
        }

        /// <summary>
        /// Lets the entry of the last write go, when nothing runs because of it. The layout writes places and sizes all the time, and only those that wake
        /// something help to understand it.
        /// </summary>
        private void DropWrite()
        {
            if (!_isWriteKept && _write == _last && _last > 0)
            {
                _entries[_last % Capacity] = default;
                _last--;
                _lastAsked = Math.Min(_lastAsked, _last);
            }

            (_write, _isWriteKept) = (0, true);
        }

        /// <summary>Gets the values that can be in another one, with a value of the app itself. They can turn out to be secrets later.</summary>
        private (OwnerName Owner, BindingAccessor Property)[] GetBehind(Binding value)
        {
            if (value.Owner is Visual && value.Accessor.Name != nameof(TextBlock.Layout) && ReactiveInspector.GetOrigin(value).Source.IsEmpty && !SecretValues.CanTell(value))
            {
                // Most writes are of this kind: a place, a size, or the pointer over a control.
                return [];
            }

            var behind = SecretValues.GetBehind(value);
            if (SecretValues.CanTell(value))
            {
                behind.Add(value);
            }

            var names = new List<(OwnerName, BindingAccessor)>(behind.Count);
            foreach (var one in behind)
            {
                names.Add((GetName(one), one.Accessor));
                if (_left.TryGetValue(one.Owner, out var left) && left.TryGetValue(one.Accessor.Name, out var before))
                {
                    names.AddRange(before);
                }
            }

            return [.. names];
        }

        private bool IsAnySecret((OwnerName Owner, BindingAccessor Property)[] values)
        {
            foreach (var (name, property) in values)
            {
                if (name.Target is { } owner && _secrets.IsKnown(owner, property.Name))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Asks each visual that has come, was written or was woken since the last time whether it is a secret, and hides what the entries tell of one. Nobody
        /// has read these entries yet.
        /// </summary>
        private void Ask()
        {
            if (_isAsking || (_lastAsked == _last && _attached.Count == 0 && !_hasNewSecrets))
            {
                // A function of the app that runs for an answer writes a value, or nothing has changed.
                return;
            }

            _isAsking = true;
            try
            {
                _secrets.AskKnown(_isSecret ??= IsSecret);
                for (var i = 0; i < _attached.Count; i++)
                {
                    // It can be gone again, and then only the one that had it can say that it was in a secret.
                    var (visual, parent) = _attached[i];
                    if (IsSecret(visual) || (parent is not null && IsSecret(parent)))
                    {
                        _hasNewSecrets |= _secrets.Add(visual);
                    }
                }

                var first = Math.Max(_lastAsked, _last - Capacity) + 1;
                for (var number = first; number <= _last; number++)
                {
                    AskEntry(number);
                }

                _lastAsked = _last;
                for (var number = first; number <= _last; number++)
                {
                    // The runs of a write come after it, and have asked for its value.
                    _entries[number % Capacity].Value = default;
                }

                if (_hasNewSecrets)
                {
                    _hasNewSecrets = false;
                    HideSecrets();
                    HideKeys();
                }
            }
            finally
            {
                _attached.Clear();
                _answers.Clear();
                _isAsking = false;
            }
        }

        private void AskEntry(long number)
        {
            if (!TryGet(number, out var index))
            {
                return;
            }

            ref var entry = ref _entries[index];
            var (written, woken, cause) = (entry.WrittenVisual, entry.Woken, entry.Cause);
            (entry.WrittenVisual, entry.Woken) = (null, null);
            if (written is not null && IsSecret(written))
            {
                // It can have followed another value before this write, and nobody has known it yet.
                _hasNewSecrets |= _secrets.Add(written);
                foreach (var (name, property) in SecretValues.CanTell(entry.Value) ? entry.Behind ?? [] : [])
                {
                    _hasNewSecrets |= name.Target is { } owner && _secrets.Add(owner, property);
                }

                Hide(ref entry);
            }

            if (woken is not null && Describe(woken).Visual is { } visual && IsSecret(visual))
            {
                // It follows the value of the write no more when the handler has given it another one.
                _hasNewSecrets |= _secrets.Add(visual);
                if (TryGet(cause, out var write) && _entries[write].Value is { IsEmpty: false } value)
                {
                    _hasNewSecrets |= _secrets.AddRead(woken, value);
                }
            }
        }

        /// <summary>Gets whether a visual is a secret, or belongs to one. Each visual is asked once.</summary>
        private bool IsSecret(Visual visual) => Secrets.Find(visual, _askOnce ??= AskOnce) is not null;

        private bool AskOnce(Visual visual)
        {
            if (!_answers.TryGetValue(visual, out var isSecret))
            {
                _answers[visual] = isSecret = Secrets.IsSecret(visual);
            }

            return isSecret;
        }

        private static void Hide(ref Entry entry) => (entry.Old, entry.New, entry.HasOld, entry.IsSecret) = (null, null, false, true);

        /// <summary>Looks at what a visual has read now, when it is a secret. This is between two runs of a frame.</summary>
        private void FollowSecret(Visual visual)
        {
            if (SnapshotBuilder.IsSecret(visual) && _secrets.Add(visual))
            {
                HideSecrets();
                HideKeys();
            }
        }

        /// <summary>Takes the values of secrets out of the log.</summary>
        private void HideSecrets()
        {
            for (var number = Math.Max(1, _last - Capacity + 1); number <= _last; number++)
            {
                ref var entry = ref _entries[number % Capacity];
                if (!entry.IsSecret && entry.Behind is { } behind && IsAnySecret(behind))
                {
                    Hide(ref entry);
                }
            }
        }

        /// <summary>Takes the keys out of the log that went to a visual whose value has become a secret. When the visual is gone, nobody knows what was typed there.</summary>
        private void HideKeys()
        {
            for (var number = Math.Max(1, _last - Capacity + 1); number <= _last; number++)
            {
                ref var entry = ref _entries[number % Capacity];
                if (entry.Kind == ChangeKind.Input && entry.Name?.IndexOf(' ', StringComparison.Ordinal) is > 0 and var end
                    && (AppInspector.Get(application).GetVisual(entry.Target) is not { } visual || _secrets.IsMadeFromOne(visual)))
                {
                    entry.Name = entry.Name[..end];
                }
            }
        }

        private void Touch()
        {
            if (!_hasChange)
            {
                (_firstChange, _hasChange) = (Clock.GetTimestamp(), true);
            }
        }

        /// <summary>Gets the entry of what is handled now.</summary>
        private long GetCause()
        {
            if (_cause != 0)
            {
                return _cause;
            }

            if (_tool.Name is not null || _inputWindow is not null)
            {
                ref var entry = ref Add(default, cause: 0);
                WriteCause(ref entry, hasKey: true);
                _cause = entry.Number;
            }

            return _cause;
        }

        /// <summary>Writes the input or the action of a tool that is handled now.</summary>
        private void WriteCause(ref Entry entry, bool hasKey)
        {
            if (_tool.Name is not null)
            {
                entry.Kind = ChangeKind.Tool;
                (entry.Name, entry.Target, entry.Subject, entry.Id) = _tool;
                return;
            }

            entry.Kind = ChangeKind.Input;
            entry.Name = _isText ? "TextInput" : Enum.GetName(_input.Kind);
            if (_inputTarget is { } target)
            {
                SetTarget(ref entry, target);
                if (hasKey && _input.Kind is InputEventKind.KeyDown or InputEventKind.KeyUp && !_isText && !_isInputSecret)
                {
                    entry.Name = $"{_input.Kind} {_input.Key}";
                }
            }
        }

        private bool TryGet(long number, out int index)
        {
            index = (int)(number % Capacity);
            return _entries[index].Number == number;
        }

        private ref Entry Add(ChangeKind kind, long cause)
        {
            var number = ++_last;
            ref var entry = ref _entries[number % Capacity];
            entry = new Entry { Number = number, Kind = kind, Cause = cause, Subject = "" };
            return ref entry;
        }

        /// <summary>What an object of the app was, as text.</summary>
        private sealed record Description(string Text);
    }

    /// <summary>The name of a value of the app. It does not keep the value alive.</summary>
    private sealed class OwnerName(string text, object owner) : WeakReference(owner)
    {
        public string Text => text;
    }

    /// <summary>Hears the writes of the UI thread.</summary>
    private sealed class WriteListener : ChangeListener
    {
        public Recorder Recorder { get; set; } = null!;

        protected override void OnWriting(Binding value, Run? writer) => Recorder.OnWriting(value, writer);

        protected override void OnWritten(Binding value, Run? writer) => Recorder.OnWritten(value, writer);

        protected override void OnWoken(Run run, in RunInvalidation reason) => Recorder.OnWoken(run, reason);
    }
}
