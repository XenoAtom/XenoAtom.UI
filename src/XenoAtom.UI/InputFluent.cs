// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI;

/// <summary>Methods that say what the pointer finds.</summary>
public static class InputFluent
{
    /// <summary>Methods for all visuals.</summary>
    /// <typeparam name="T">The type of the visual.</typeparam>
    /// <param name="self">The visual.</param>
    extension<T>(T self)
        where T : Visual
    {
        /// <summary>Sets the picture of the pointer over the visual. See <see cref="Visual.Cursor"/>.</summary>
        /// <param name="cursor">The picture, or what to follow.</param>
        /// <returns>The visual.</returns>
        public T Cursor(Source<CursorShape?> cursor)
        {
            self.GetInput().Bind.Cursor.BindTo(cursor);
            return self;
        }

        /// <summary>Lets the picture of the pointer over the visual follow what a function returns. See <see cref="Visual.Cursor"/>.</summary>
        /// <param name="cursor">The function. It runs again after a change of something that it has read.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="cursor"/> is <see langword="null"/>.</exception>
        public T Cursor(Func<CursorShape?> cursor)
        {
            self.GetInput().Bind.Cursor.BindTo(new Computed<CursorShape?>(cursor));
            return self;
        }

        /// <summary>Sets how the keyboard goes through the controls in the visual. See <see cref="Visual.FocusScope"/>.</summary>
        /// <param name="scope">How it does.</param>
        /// <returns>The visual.</returns>
        public T FocusScope(FocusScope scope)
        {
            self.FocusScope = scope;
            return self;
        }

        /// <summary>Adds commands to the visual. See <see cref="Visual.Commands"/>.</summary>
        /// <param name="commands">The commands.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentException">Two commands have the same keys.</exception>
        public T Commands(params ReadOnlySpan<Command> commands)
        {
            foreach (var command in commands)
            {
                self.Commands.Add(command);
            }

            return self;
        }

        /// <summary>Sets whether the pointer finds the visual and what is in it. See <see cref="Visual.IsHitTestVisible"/>.</summary>
        /// <param name="isHitTestVisible">Whether it does, or what to follow.</param>
        /// <returns>The visual.</returns>
        public T IsHitTestVisible(Source<bool> isHitTestVisible)
        {
            self.GetInput().Bind.IsHitTestVisible.BindTo(isHitTestVisible);
            return self;
        }

        /// <summary>Lets it follow what a function returns whether the pointer finds the visual. See <see cref="Visual.IsHitTestVisible"/>.</summary>
        /// <param name="isHitTestVisible">The function. It runs again after a change of something that it has read.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="isHitTestVisible"/> is <see langword="null"/>.</exception>
        public T IsHitTestVisible(Func<bool> isHitTestVisible)
        {
            self.GetInput().Bind.IsHitTestVisible.BindTo(new Computed<bool>(isHitTestVisible));
            return self;
        }
    }
}
