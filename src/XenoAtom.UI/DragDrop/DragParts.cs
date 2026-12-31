// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.DragDrop;

/// <summary>What a visual has for dragging and dropping. All else that knows it knows only this type, so that NativeAOT leaves the rest out of an application that drags nothing.</summary>
internal abstract class DragPart
{
    /// <summary>The visual has come into a window.</summary>
    public abstract void Attach(Window window);

    /// <summary>A key goes to the visual that nobody around the focus has used: Cut, Copy and Paste do with the keyboard what a drag does.</summary>
    /// <param name="visual">The visual with this part.</param>
    /// <param name="e">The key.</param>
    public abstract void OnKeyDown(Visual visual, ref KeyEvent e);
}

/// <inheritdoc/>
internal sealed class DragParts : DragPart
{
    public Func<DragData?>? Source { get; private set; }

    /// <summary>Gets what creates the data for Cut and Copy: for rows the selected ones, and not those that were pressed.</summary>
    public Func<DragData?>? KeySource { get; private set; }

    public List<DropTarget> Targets { get; } = [];

    public static DragParts Get(Visual visual)
    {
        var input = visual.GetInput();
        if (input.Drag is DragParts parts)
        {
            return parts;
        }

        input.Drag = parts = new DragParts();
        return parts;
    }

    public void SetSource(Func<DragData?> create, Visual visual) => SetSource(create, create, visual);

    public void SetSource(Func<DragData?> create, Func<DragData?> createByKeys, Visual visual)
    {
        if (Source is not null)
        {
            throw new InvalidOperationException($"{visual} can be dragged already.");
        }

        (Source, KeySource) = (create, createByKeys);
        AttachNow(visual);
    }

    public void AddTarget(DropTarget target, Visual visual)
    {
        // Those for the rows of a list come before the one for all of it.
        var place = Targets.Count;
        while (place > 0 && Targets[place - 1].Order > target.Order)
        {
            place--;
        }

        Targets.Insert(place, target);
        AttachNow(visual);
    }

    public override void Attach(Window window)
    {
        window.Application!.Drags ??= new DragSession(window.Application);
        if (Targets.Count > 0)
        {
            window.TakesDrops = true;
        }
    }

    public override void OnKeyDown(Visual visual, ref KeyEvent e)
    {
        if (visual.SystemWindow?.Application is { } application && KeyDrop.Find(e, application.KeyboardStyle) is not KeyDrop.Command.None and var command)
        {
            // A key that stays down does it once.
            e.IsHandled = e.IsRepeat ? Has(command) && visual.IsEffectivelyEnabled : TryUse(visual, command);
        }
    }

    /// <summary>Does what a key does, for a visual or the first one around it that can.</summary>
    /// <returns>Whether one of them has done it.</returns>
    public static bool Use(Visual visual, KeyDrop.Command command)
    {
        visual.VerifyAccess();
        for (var part = visual; part is not null; part = part.PlaceParent)
        {
            if (part.Input?.Drag is DragParts parts && parts.TryUse(part, command))
            {
                return true;
            }
        }

        return false;
    }

    private bool Has(KeyDrop.Command command) => command == KeyDrop.Command.Paste ? Targets.Count > 0 : KeySource is not null;

    private bool TryUse(Visual visual, KeyDrop.Command command)
    {
        if (visual.SystemWindow is not { Application.Drags: DragSession session } window || !visual.IsEffectivelyEnabled || !Has(command))
        {
            return false;
        }

        if (command != KeyDrop.Command.Paste)
        {
            return session.Keys.Copy(window, KeySource!, isCut: command == KeyDrop.Command.Cut);
        }

        session.Keys.Paste(window, visual);
        return true;
    }

    private void AttachNow(Visual visual)
    {
        if (visual.SystemWindow is { } window)
        {
            Attach(window);
        }
    }
}

/// <summary>What a visual does with one type of what is dropped.</summary>
internal abstract class DropTarget
{
    /// <summary>Gets which target of a visual is asked first: the one with the lowest number.</summary>
    public virtual int Order => 2;

    /// <summary>Finds what this target knows.</summary>
    /// <param name="data">What is dragged, or <see langword="null"/> when another application drags it and the system does not tell what it is.</param>
    /// <param name="content">What it knows, or <see langword="null"/> when nobody knows yet.</param>
    /// <returns>Whether the target can take it.</returns>
    public abstract bool TryFind(DragData? data, out object? content);

    public abstract void Over(DropEvent e, DragData? data, object? content);

    /// <summary>The user has dropped it. The effect of the event is afterwards what the source hears.</summary>
    public abstract void Drop(DropEvent e, DragData data, object content);
}

/// <inheritdoc/>
internal sealed class DropTarget<T>(Action<DropEvent, T?>? over, Action<DropEvent, T> drop) : DropTarget
    where T : class
{
    public override bool TryFind(DragData? data, out object? content) => CanFind(data, out content);

    /// <summary>Finds what a target for this type knows, see <see cref="DropTarget.TryFind"/>.</summary>
    public static bool CanFind(DragData? data, out object? content)
    {
        content = data?.Find<T>();
        return content is not null || (data is null && ((object)FileList.Empty is T || (object)"" is T));
    }

    public override void Over(DropEvent e, DragData? data, object? content) => over?.Invoke(e, (T?)content);

    public override void Drop(DropEvent e, DragData data, object content) => drop(e, (T)content);
}
