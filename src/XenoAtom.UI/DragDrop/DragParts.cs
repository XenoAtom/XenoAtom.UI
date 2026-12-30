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
}

/// <inheritdoc/>
internal sealed class DragParts : DragPart
{
    public Func<DragData?>? Source { get; private set; }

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

    public void SetSource(Func<DragData?> create, Visual visual)
    {
        if (Source is not null)
        {
            throw new InvalidOperationException($"{visual} can be dragged already.");
        }

        Source = create;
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

    private void AttachNow(Visual visual)
    {
        if (visual.Window is { } window)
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
