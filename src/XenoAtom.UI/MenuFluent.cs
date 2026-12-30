// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>Methods that give a visual a menu.</summary>
public static class MenuFluent
{
    /// <summary>Methods for all visuals.</summary>
    /// <typeparam name="T">The type of the visual.</typeparam>
    /// <param name="self">The visual.</param>
    extension<T>(T self)
        where T : Visual
    {
        /// <summary>
        /// Shows a menu when the user asks what can be done with the visual: with the right button, a finger that stays, Shift+F10 or the key for a menu.
        /// </summary>
        /// <param name="menu">The menu. The commands get the visual as their <see cref="Input.CommandContext.Source"/>.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="menu"/> is <see langword="null"/>.</exception>
        public T ContextMenu(Menu menu)
        {
            ArgumentNullException.ThrowIfNull(menu);
            return self.ContextMenu(() => menu);
        }

        /// <summary>Shows a menu when the user asks what can be done with the visual, and makes it each time, such as one for what is selected.</summary>
        /// <param name="create">Makes the menu. When it returns <see langword="null"/>, the visual around is asked.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
        public T ContextMenu(Func<Menu?> create)
        {
            ArgumentNullException.ThrowIfNull(create);
            self.ContextRequested += (sender, e) =>
            {
                if (create() is { } menu)
                {
                    e.IsHandled = true;
                    menu.Close();
                    menu.Open((Visual)sender!, e.Position is null ? e.Source! : (Visual)sender!, e.Position);
                }
            };
            return self;
        }
    }
}
