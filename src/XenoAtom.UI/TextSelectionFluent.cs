// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>Methods that let the user select a text.</summary>
public static class TextSelectionFluent
{
    /// <summary>Methods for a text.</summary>
    /// <param name="self">The text.</param>
    extension(TextBlock self)
    {
        /// <summary>Sets <see cref="TextBlock.IsSelectable"/>.</summary>
        /// <param name="value">Whether the user can select the text.</param>
        /// <returns>The text.</returns>
        public TextBlock IsSelectable(bool value)
        {
            self.IsSelectable = value;
            return self;
        }
    }

    /// <summary>Methods for a paragraph.</summary>
    /// <param name="self">The paragraph.</param>
    extension(Paragraph self)
    {
        /// <summary>Sets <see cref="Paragraph.IsSelectable"/>.</summary>
        /// <param name="value">Whether the user can select the text.</param>
        /// <returns>The paragraph.</returns>
        public Paragraph IsSelectable(bool value)
        {
            self.IsSelectable = value;
            return self;
        }
    }

    /// <summary>Methods for all visuals.</summary>
    /// <typeparam name="T">The type of the visual.</typeparam>
    /// <param name="self">The visual.</param>
    extension<T>(T self)
        where T : Visual
    {
        /// <summary>Sets whether a <see cref="TextSelectionArea"/> around the visual selects its texts, and those of all that is in it.</summary>
        /// <remarks>Leave out what nobody wants in a copy, such as line numbers. A text with <see cref="TextBlock.IsSelectable"/> of its own can still be selected alone.</remarks>
        /// <param name="value">Whether its texts are selected. They are when nobody says so.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
        public T SelectsText(bool value)
        {
            self.VerifyAccess();
            AreaTexts.SetSelects(self, value);
            return self;
        }
    }
}
