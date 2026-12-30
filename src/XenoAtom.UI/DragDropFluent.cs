// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.DragDrop;

namespace XenoAtom.UI;

/// <summary>Methods for what the user drags with the pointer, in the application and from others.</summary>
/// <remarks>
/// <code>
/// row.Drag(() => new DragData(task));
/// list.Drop(
///     over: (DropEvent e, Task? task) => e.Effect = task?.List == list ? DropEffect.None : e.Effect,
///     drop: (DropEvent e, Task task) => list.Add(task));
/// content.Drop((DropEvent e, FileList files) => Open(files));
/// </code>
/// The functions name the types of their parameters, because the type says what the visual takes.
/// </remarks>
public static class DragDropFluent
{
    /// <summary>Methods for all visuals.</summary>
    /// <typeparam name="T">The type of the visual.</typeparam>
    /// <param name="self">The visual.</param>
    extension<T>(T self)
        where T : Visual
    {
        /// <summary>
        /// Lets the user drag the visual. It begins when the pointer has moved a little with the button down, and a finger rests first. A slider, a field or another visual in this one that uses the
        /// pointer itself keeps it.
        /// </summary>
        /// <param name="create">Called when a drag begins. It returns what is dragged, or <see langword="null"/> for nothing.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">The visual has such a function already.</exception>
        public T Drag(Func<DragData?> create)
        {
            ArgumentNullException.ThrowIfNull(create);
            DragParts.Get(self).SetSource(create, self);
            return self;
        }

        /// <summary>Lets the user drop something on the visual.</summary>
        /// <typeparam name="TData">What it takes: a type of the application, a <see cref="FileList"/> or a <see langword="string"/>. The last two also come from other applications.</typeparam>
        /// <param name="drop">Called when it was dropped.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="drop"/> is <see langword="null"/>.</exception>
        public T Drop<TData>(Action<DropEvent, TData> drop)
            where TData : class
        {
            ArgumentNullException.ThrowIfNull(drop);
            DragParts.Get(self).AddTarget(new DropTarget<TData>(over: null, drop), self);
            return self;
        }

        /// <summary>Lets the user drop something on the visual, where the application wants it.</summary>
        /// <typeparam name="TData">What it takes: a type of the application, a <see cref="FileList"/> or a <see langword="string"/>. The last two also come from other applications.</typeparam>
        /// <param name="over">
        /// Called for each move over the visual, and once more before the drop. It can change <see cref="DropEvent.Effect"/> and <see cref="DropEvent.Mark"/>, and should be quick. Many systems
        /// tell only at the drop what comes from another application, and until then it gets <see langword="null"/>.
        /// </param>
        /// <param name="drop">Called when it was dropped.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
        public T Drop<TData>(Action<DropEvent, TData?> over, Action<DropEvent, TData> drop)
            where TData : class
        {
            ArgumentNullException.ThrowIfNull(over);
            ArgumentNullException.ThrowIfNull(drop);
            DragParts.Get(self).AddTarget(new DropTarget<TData>(over, drop), self);
            return self;
        }
    }
}
