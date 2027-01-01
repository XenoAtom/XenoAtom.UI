// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections;

namespace XenoAtom.UI.Input;

/// <summary>The commands of a visual, a window or an application. Their keys work while the keyboard is in it. A binding can read it.</summary>
public sealed class CommandCollection : IReadOnlyList<Command>, IKeyTable
{
    private readonly BindableList<Command> _commands = [];

    internal CommandCollection()
    {
    }

    /// <inheritdoc/>
    public int Count => _commands.Count;

    /// <inheritdoc/>
    public Command this[int index] => _commands[index];

    /// <summary>Adds a command.</summary>
    /// <param name="command">The command.</param>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The command is here already, or another one has the same keys, on this system or on another one. The message names both.
    /// </exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Add(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        for (var i = 0; i < _commands.Count; i++)
        {
            var other = _commands[i];
            if (ReferenceEquals(other, command))
            {
                throw new ArgumentException($"The command \"{command}\" is here already.", nameof(command));
            }

            if (!command.Gesture.IsEmpty && !other.Gesture.IsEmpty && command.Gesture.Overlaps(other.Gesture))
            {
                if (command.IsDefault)
                {
                    return;
                }

                if (other.IsDefault)
                {
                    _commands.RemoveAt(i--);
                    continue;
                }

                throw new ArgumentException($"The commands \"{other}\" and \"{command}\" have the same keys: {other.Gesture} and {command.Gesture}.", nameof(command));
            }
        }

        _commands.Add(command);
    }

    /// <summary>Removes a command. One that runs goes on.</summary>
    /// <param name="command">The command.</param>
    /// <returns>Whether it was here.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Remove(Command command) => _commands.Remove(command);

    /// <inheritdoc/>
    public IEnumerator<Command> GetEnumerator() => ((IEnumerable<Command>)_commands).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    KeyUse IKeyTable.Press(KeyGesture? first, KeyGesture pressed, in KeyPress press)
    {
        // Two commands with the same keys cannot be here, so the first one is the only one. Several can begin with the same key.
        for (var i = 0; i < _commands.Count; i++)
        {
            var command = _commands[i];
            var gesture = command.Gesture;
            if (!(first is { } before
                ? gesture.Second is { } second && gesture.First.Matches(before, press.Style) && second.Matches(pressed, press.Style)
                : gesture.First.Matches(pressed, press.Style) && !(press.IsForText && gesture.First.IsText(press.Style))))
            {
                continue;
            }

            if (first is null && gesture.Second is not null)
            {
                return KeyUse.Begin;
            }

            // A key that is held down does not save again and again.
            return press.IsRepeat && !command.IsRepeatable ? KeyUse.Run
                : command.Run(press.Source, press.IsFromProgram) ? KeyUse.Run : KeyUse.Off;
        }

        return KeyUse.None;
    }

    bool IKeyTable.Has(KeyGesture pressed, KeyboardStyle style)
    {
        for (var i = 0; i < _commands.Count; i++)
        {
            if (_commands[i].Gesture is { IsEmpty: false } gesture && gesture.First.Matches(pressed, style))
            {
                return true;
            }
        }

        return false;
    }
}
