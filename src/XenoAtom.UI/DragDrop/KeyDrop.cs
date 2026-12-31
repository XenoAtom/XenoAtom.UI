// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.DragDrop;

/// <summary>
/// Cut, Copy and Paste on the sources and targets of drag and drop. The data of the app stays here, and the clipboard of the system gets its text and its files for other
/// applications, and a mark by which a paste knows that the clipboard has it still.
/// </summary>
internal sealed class KeyDrop(Application application)
{
    /// <summary>The format of the mark. Only this application knows it.</summary>
    internal const string Format = "application/x-xenoatom-ui-drag";

    private readonly DropEvent _event = new();

    // What the user has cut or copied last. The clipboard may still refuse it, and then the one before it counts again.
    private Entry? _copied;

    // What the clipboard has taken last.
    private Entry? _taken;

    // How often something was cut or copied.
    private int _copies;

    // The mark of what was cut and has gone to another place. The clipboard keeps its text for other applications, but here it is gone.
    private byte[]? _spent;

    public enum Command
    {
        None,
        Cut,
        Copy,
        Paste,
    }

    /// <summary>Finds the command of a key, as a field has it.</summary>
    public static Command Find(in KeyEvent e, KeyboardStyle style)
    {
        var primary = style == KeyboardStyle.Mac ? KeyModifiers.System : KeyModifiers.Control;
        return (e.Key, e.Modifiers) switch
        {
            (Key.X, var modifiers) when modifiers == primary => Command.Cut,
            (Key.C, var modifiers) when modifiers == primary => Command.Copy,
            (Key.V, var modifiers) when modifiers == primary => Command.Paste,
            _ when style == KeyboardStyle.Mac => Command.None,
            (Key.Delete, KeyModifiers.Shift) => Command.Cut,
            (Key.Insert, KeyModifiers.Control) => Command.Copy,
            (Key.Insert, KeyModifiers.Shift) => Command.Paste,
            _ => Command.None,
        };
    }

    /// <summary>Puts what a source gives into the clipboard.</summary>
    /// <returns>Whether the source has given something.</returns>
    public bool Copy(Window window, Func<DragData?> create, bool isCut)
    {
        if (window.Application?.Clipboard is not { } clipboard || create() is not { } data)
        {
            return false;
        }

        if (isCut && (data.Allowed & DropEffect.Move) == 0)
        {
            // It cannot go away from here.
            data.Ended?.Invoke(DropEffect.None);
            return false;
        }

        var mark = Guid.NewGuid().ToByteArray();
        var files = data.Find<FileList>();
        var content = new ClipboardData
        {
            Text = data.Find<string>() ?? data.RowsText,
            Files = files,
            IsCut = isCut && files is not null,
            [Format] = mark,
        };
        _copies++;
        _copied = new Entry(data, mark, isCut);
        Write(clipboard, content, _copied);
        return true;
    }

    /// <summary>Gives what is in the clipboard to the targets of a visual, or of those around it.</summary>
    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    public async void Paste(Window window, Visual start)
    {
        if (application.Clipboard is not { } clipboard)
        {
            return;
        }

        DragData? data;
        DropEffect effect;
        bool isFromOutside;
        try
        {
            (data, effect, isFromOutside) = await ReadAsync(clipboard);
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            // The system does not give it, for example because another program holds the clipboard, or the application ends.
            return;
        }

        // The system answers later: the window can have closed, a dialog can have opened, or the visual can have gone.
        if (data is not null && ReferenceEquals(start.SystemWindow, window) && window.Application is not null && window.CanUse(start))
        {
            Drop(window, start, data, effect, isFromOutside);
        }
    }

    private async ValueTask<(DragData? Data, DropEffect Effect, bool IsFromOutside)> ReadAsync(IPlatformClipboard clipboard)
    {
        // The system answers later, and until then the user can cut or copy something else.
        var (asked, copies) = (_copied, _copies);
        var mark = await clipboard.GetAsync(Format);
        if (IsSame(mark, _spent))
        {
            return (null, DropEffect.None, false);
        }

        if (_copied is { } copied && IsSame(mark, copied.Mark))
        {
            return (copied.Data, copied.IsCut ? DropEffect.Move : DropEffect.Copy, false);
        }

        if (asked is { } old && IsSame(mark, old.Mark))
        {
            // It is what the user saw when they pressed the key. A cut has ended with the next one.
            return (old.IsCut ? null : old.Data, DropEffect.Copy, false);
        }

        if (copies != _copies)
        {
            // It was of another application, and what comes now is what the user has cut or copied after the key. That would move twice.
            return (null, DropEffect.None, false);
        }

        // Another application has put something else there.
        Forget();
        var files = await clipboard.GetFilesAsync();
        if (files.Files.Count > 0)
        {
            return (new DragData(files.Files) { Allowed = files.IsCut ? DropEffect.Copy | DropEffect.Move : DropEffect.Copy }, files.IsCut ? DropEffect.Move : DropEffect.Copy, true);
        }

        if (copies != _copies)
        {
            return (null, DropEffect.None, false);
        }

        return await clipboard.GetTextAsync() is { Length: > 0 } text ? (new DragData(text) { Allowed = DropEffect.Copy }, DropEffect.Copy, true) : (null, DropEffect.None, true);
    }

    /// <summary>Finds who takes it, from the visual outwards, as a drag does at the place of the pointer.</summary>
    private void Drop(Window window, Visual start, DragData data, DropEffect effect, bool isFromOutside)
    {
        (Visual Visual, string Reason)? refusal = null;
        for (var visual = start; visual is not null; visual = DragParts.GetAround(visual))
        {
            if (visual.Input?.Drag is not DragParts { Targets: { Count: > 0 } targets } || !visual.IsEffectivelyEnabled || !ReferenceEquals(visual.SystemWindow, window) || !window.CanUse(visual))
            {
                continue;
            }

            for (var i = 0; i < targets.Count; i++)
            {
                if (!targets[i].TryFind(data, out var content) || content is null)
                {
                    continue;
                }

                // A copy of what the source does not let others copy stays where it is, also when it may move.
                _event.BeginPaste(visual, effect, data.Allowed, isFromOutside);
                if (_event.Effect == DropEffect.None)
                {
                    continue;
                }

                targets[i].Over(_event, data, content);
                if (_event.Effect == DropEffect.None || !ReferenceEquals(visual.SystemWindow, window))
                {
                    if (_event.Refusal is not { } reason)
                    {
                        continue;
                    }

                    // It is not taken as something else either, such as the text of a document.
                    refusal ??= (visual, reason);
                    break;
                }

                Take(window, targets[i], data, content);
                return;
            }
        }

        _event.End();
        if (refusal is var (refuser, words))
        {
            DragSession.TellRefusal(window, refuser, words);
        }
    }

    private void Take(Window window, DropTarget target, DragData data, object content)
    {
        // What was cut is somewhere else now. A copy can be pasted again.
        var cut = _copied is { IsCut: true } copied && ReferenceEquals(copied.Data, data) ? copied : null;
        if (cut is not null)
        {
            (_copied, _taken, _spent) = (null, null, cut.Mark);
        }

        var effect = DropEffect.None;
        try
        {
            var mark = (_event.Target as IDropWatcher)?.WatchLanding();
            target.Drop(_event, data, content);
            effect = _event.Effect;
            if (mark is not null && window.Application is not null)
            {
                MarkAfterLayout(window, mark);
            }
        }
        finally
        {
            _event.End();
            cut?.End(effect);
        }
    }

    /// <summary>Lets whoever has taken it mark what is new, as after a drag, when that has its place.</summary>
    private static void MarkAfterLayout(Window window, Func<RectF64?> mark)
    {
        Run? run = null;
        run = window.Queue.Add(
            () =>
            {
                using var untracked = Run.Untracked();
                run!.Dispose();
                mark();
            },
            Phase.Group.GetOrder(0));
    }

    // Windows can add some zeros at the end.
    private static bool IsSame(byte[]? mark, byte[]? own) => mark is not null && own is not null && mark.Length >= own.Length && own.AsSpan().SequenceEqual(mark.AsSpan(0, own.Length));

    /// <summary>The clipboard has nothing of this application any more. What was cut and not pasted ends.</summary>
    private void Forget()
    {
        var (copied, taken) = (_copied, _taken);
        (_copied, _taken) = (null, null);
        try
        {
            taken?.End(DropEffect.None);
        }
        finally
        {
            copied?.End(DropEffect.None);
        }
    }

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    private async void Write(IPlatformClipboard clipboard, ClipboardData content, Entry entry)
    {
        try
        {
            await clipboard.SetAsync(content);
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException or OperationCanceledException)
        {
            // The system does not take it, so the clipboard has what it had before.
            if (ReferenceEquals(_copied, entry))
            {
                _copied = _taken;
            }

            entry.End(DropEffect.None);
            return;
        }

        // What was cut before cannot be pasted any more.
        var last = _taken;
        _taken = entry;
        last?.End(DropEffect.None);
    }

    /// <summary>What was cut or copied.</summary>
    /// <param name="data">What it is.</param>
    /// <param name="mark">Its mark in the clipboard.</param>
    /// <param name="isCut">Whether it goes away from its place. Only then its source hears of the end.</param>
    private sealed class Entry(DragData data, byte[] mark, bool isCut)
    {
        private bool _hasEnded;

        public DragData Data => data;

        public byte[] Mark => mark;

        public bool IsCut => isCut;

        /// <summary>Tells the source of a cut the end, once.</summary>
        public void End(DropEffect effect)
        {
            if (isCut && !_hasEnded)
            {
                _hasEnded = true;
                data.Ended?.Invoke(effect);
            }
        }
    }
}
