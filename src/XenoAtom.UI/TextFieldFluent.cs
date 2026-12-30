// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>Methods that set what is in a field beside its text.</summary>
public static class TextFieldFluent
{
    /// <summary>Methods for all fields.</summary>
    /// <typeparam name="T">The type of the field.</typeparam>
    /// <param name="self">The field.</param>
    extension<T>(T self)
        where T : TextField
    {
        /// <summary>Sets <see cref="TextField.Prefix"/>.</summary>
        /// <param name="value">What is before the text.</param>
        /// <returns>The field.</returns>
        /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
        public T Prefix(Visual? value)
        {
            self.Prefix = value;
            return self;
        }

        /// <summary>Sets <see cref="TextField.Suffix"/>.</summary>
        /// <param name="value">What is after the text.</param>
        /// <returns>The field.</returns>
        /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
        public T Suffix(Visual? value)
        {
            self.Suffix = value;
            return self;
        }

        /// <summary>Sets <see cref="TextField.IsClearable"/>.</summary>
        /// <param name="value">Whether the field shows a cross that deletes its text.</param>
        /// <returns>The field.</returns>
        public T IsClearable(bool value)
        {
            self.IsClearable = value;
            return self;
        }
    }
}
