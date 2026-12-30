// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

/// <summary>Methods that give a visual a hint for the mouse.</summary>
/// <remarks>
/// The hint comes when the mouse stays over the visual for a moment, and goes with it, with a key and with a press. A finger and the keyboard never see it, so it
/// holds nothing that is nowhere else. Screen readers and tools get it as the help of the visual.
/// </remarks>
public static class TooltipFluent
{
    /// <summary>Methods for all visuals.</summary>
    /// <typeparam name="T">The type of the visual.</typeparam>
    /// <param name="self">The visual.</param>
    extension<T>(T self)
        where T : Visual
    {
        /// <summary>Sets the hint of the visual.</summary>
        /// <param name="text">The text, or <see langword="null"/> for none.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
        public T Tooltip(string? text)
        {
            Set(self, text is null ? null : new Tooltip(() => text, default));
            return self;
        }

        /// <summary>Lets the hint of the visual follow what a function returns, also while it is open.</summary>
        /// <param name="text">The function. While it returns <see langword="null"/>, there is no hint.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
        public T Tooltip(Func<string?> text)
        {
            ArgumentNullException.ThrowIfNull(text);
            Set(self, new Tooltip(text, default));
            return self;
        }

        /// <summary>Shows what a command says as the hint of the visual: its description, or else its text, and its keys.</summary>
        /// <param name="command">The command.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
        public T Tooltip(Command command)
        {
            ArgumentNullException.ThrowIfNull(command);
            Set(self, new Tooltip(() => command.Description ?? command.Text, command.Gesture));
            return self;
        }
    }

    private static void Set(Visual visual, Tooltip? tooltip)
    {
        visual.VerifyAccess();
        if (tooltip is null && visual.Input is null)
        {
            return;
        }

        var input = visual.GetInput();
        input.Tooltip?.Leave();
        input.Tooltip = tooltip;
    }
}
