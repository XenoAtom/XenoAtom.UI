// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI;

/// <summary>
/// Methods that change a visual and return it, so that a whole tree is one expression. The generator writes one for each property with
/// <c>[Bindable]</c>, and here are the others.
/// </summary>
public static class Fluent
{
    /// <summary>Methods for all visuals.</summary>
    /// <typeparam name="T">The type of the visual.</typeparam>
    /// <param name="self">The visual.</param>
    extension<T>(T self)
        where T : Visual
    {
        /// <summary>
        /// Gives a function each new value of something, for as long as the visual is in a window. It is for what is no property, such as a file that is
        /// saved or a list that scrolls: a property follows a value by itself.
        /// </summary>
        /// <typeparam name="TValue">The type of the value.</typeparam>
        /// <param name="read">Reads the value. It runs again after a change of something that it has read, such as a <c>State</c>.</param>
        /// <param name="changed">
        /// Gets the first value when the visual is in a window, and then each one that does not equal the last. What it reads itself does not count, and it can change
        /// values.
        /// </param>
        /// <returns>The visual.</returns>
        /// <remarks>
        /// Both functions run on the UI thread in the next frame, after the layout. So several changes in one handler are one, and a size is the one that is shown. In a hidden window they wait.
        /// Without a window nothing runs, and nothing keeps the visual in memory. When the visual comes back, only a value that is another one now is told.
        /// </remarks>
        /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
        public T Watch<TValue>(Func<TValue> read, Action<TValue> changed)
        {
            ArgumentNullException.ThrowIfNull(read);
            ArgumentNullException.ThrowIfNull(changed);
            self.AddWatch(new ValueWatch<TValue>(read, changed));
            return self;
        }

        /// <summary>Fills the room that the visual gets, in both directions: sets <see cref="Visual.HorizontalAlignment"/> and <see cref="Visual.VerticalAlignment"/>.</summary>
        /// <returns>The visual.</returns>
        /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
        public T Stretch()
        {
            self.HorizontalAlignment = HorizontalAlignment.Stretch;
            self.VerticalAlignment = VerticalAlignment.Stretch;
            return self;
        }

        /// <summary>Changes the theme for this visual and everything in it.</summary>
        /// <param name="theme">The theme.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is <see langword="null"/>.</exception>
        public T Use(Theme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            var changed = self.GetOwnScope().Use(theme);
            self.SystemWindow?.FadeLook(self.Scope, changed);

            return self;
        }

        /// <summary>Changes how all controls look, for this visual and everything in it.</summary>
        /// <param name="skin">The skin.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="skin"/> is <see langword="null"/>.</exception>
        public T Use(Skin skin)
        {
            ArgumentNullException.ThrowIfNull(skin);
            var changed = self.GetOwnScope().Use(skin);
            self.SystemWindow?.FadeLook(self.Scope, changed);

            return self;
        }

        /// <summary>Changes the numbers and colors of one type of control, for this visual and everything in it.</summary>
        /// <param name="style">The style. It replaces one of the same type.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="style"/> is <see langword="null"/>.</exception>
        public T Use(IControlStyle style)
        {
            ArgumentNullException.ThrowIfNull(style);
            self.GetOwnScope().Use(style);
            return self;
        }

        /// <summary>Changes how one type of control looks, for this visual and everything in it.</summary>
        /// <param name="renderer">The renderer. It replaces one for the same type of control.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="renderer"/> is <see langword="null"/>.</exception>
        public T Use(ControlRenderer renderer)
        {
            ArgumentNullException.ThrowIfNull(renderer);
            self.GetOwnScope().Use(renderer);
            return self;
        }

        /// <summary>Changes the words that controls show by themselves, for this visual and everything in it.</summary>
        /// <param name="strings">The words, such as those of another language.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <see langword="null"/>.</exception>
        public T Use(UIStrings strings)
        {
            ArgumentNullException.ThrowIfNull(strings);
            self.GetOwnScope().Use(strings);
            return self;
        }

        /// <summary>Gives the visual a name for code. See <see cref="Visual.Id"/>.</summary>
        /// <param name="id">The name. No other visual in the window has it.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentException"><paramref name="id"/> is empty.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
        public T Id(string id)
        {
            ArgumentException.ThrowIfNullOrEmpty(id);
            self.Id = id;
            return self;
        }

        /// <summary>Sets the same space at all sides around the visual.</summary>
        /// <param name="margin">The space.</param>
        /// <returns>The visual.</returns>
        public T Margin(double margin)
        {
            self.Margin = new InsetsF64(margin);
            return self;
        }
    }

    /// <summary>Methods for all panels.</summary>
    /// <typeparam name="T">The type of the panel.</typeparam>
    /// <param name="self">The panel.</param>
    extension<T>(T self)
        where T : Panel
    {
        /// <summary>Sets the same space at all sides between the edge and the visuals in it.</summary>
        /// <param name="padding">The space.</param>
        /// <returns>The panel.</returns>
        public T Padding(double padding)
        {
            self.Padding = new InsetsF64(padding);
            return self;
        }
    }

    /// <summary>Methods for a plate.</summary>
    /// <param name="self">The plate.</param>
    extension(Plate self)
    {
        /// <summary>Sets the same space at all sides between the edge and the content.</summary>
        /// <param name="padding">The space.</param>
        /// <returns>The plate.</returns>
        public Plate Padding(double padding)
        {
            self.Padding = new InsetsF64(padding);
            return self;
        }
    }

    /// <summary>Methods for tabs.</summary>
    /// <param name="self">The tabs.</param>
    extension(TabView self)
    {
        /// <summary>Sets the same space at all sides around the content of a tab.</summary>
        /// <param name="padding">The space.</param>
        /// <returns>The tabs.</returns>
        public TabView Padding(double padding)
        {
            self.Padding = new InsetsF64(padding);
            return self;
        }
    }

    /// <summary>Methods for a link.</summary>
    /// <param name="self">The link.</param>
    extension(Link self)
    {
        /// <summary>Sets what the link does. It does not open its <see cref="Controls.Link.Address"/> then.</summary>
        /// <param name="action">The action.</param>
        /// <returns>The link.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
        public Link Click(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            self.Clicked += (_, e) =>
            {
                e.IsHandled = true;
                action();
            };
            return self;
        }
    }

    /// <summary>Methods for the progress bar.</summary>
    /// <param name="self">The progress bar.</param>
    extension(ProgressBar self)
    {
        /// <summary>Lets <see cref="ProgressBar.Value"/> follow a value that is always known, such as a <c>State&lt;double&gt;</c>.</summary>
        /// <param name="value">What to follow.</param>
        /// <returns>The progress bar.</returns>
        /// <exception cref="ArgumentException"><paramref name="value"/> is empty.</exception>
        public ProgressBar Value(Binding<double> value)
        {
            self.Bind.Value.BindTo(FollowKnown(value));
            return self;
        }

        /// <summary>Lets <see cref="ProgressBar.SecondValue"/> follow a value that is always known, such as a <c>State&lt;double&gt;</c>.</summary>
        /// <param name="value">What to follow.</param>
        /// <returns>The progress bar.</returns>
        /// <exception cref="ArgumentException"><paramref name="value"/> is empty.</exception>
        public ProgressBar SecondValue(Binding<double> value)
        {
            self.Bind.SecondValue.BindTo(FollowKnown(value));
            return self;
        }
    }

    /// <summary>Methods for the zone.</summary>
    /// <param name="self">The zone.</param>
    extension(DropZone self)
    {
        /// <summary>Lets <see cref="DropZone.Progress"/> follow a value that is always known, such as a <c>State&lt;double&gt;</c>.</summary>
        /// <param name="value">What to follow.</param>
        /// <returns>The zone.</returns>
        /// <exception cref="ArgumentException"><paramref name="value"/> is empty.</exception>
        public DropZone Progress(Binding<double> value)
        {
            self.Bind.Progress.BindTo(FollowKnown(value));
            return self;
        }
    }

    /// <summary>Methods for a button.</summary>
    /// <param name="self">The button.</param>
    extension(Button self)
    {
        /// <summary>Adds what the button does.</summary>
        /// <param name="action">The action.</param>
        /// <returns>The button.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
        public Button Click(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            self.Clicked += (_, _) => action();
            return self;
        }

        /// <summary>Makes it the button of the main action.</summary>
        /// <returns>The button.</returns>
        public Button Primary()
        {
            self.Kind = ButtonKind.Primary;
            return self;
        }
    }

    /// <summary>Methods for a button with a menu beside it.</summary>
    /// <param name="self">The button.</param>
    extension(SplitButton self)
    {
        /// <summary>Adds what the button does, without its menu.</summary>
        /// <param name="action">The action.</param>
        /// <returns>The button.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
        public SplitButton Click(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            self.Clicked += (_, _) => action();
            return self;
        }

        /// <summary>Makes it the button of the main action.</summary>
        /// <returns>The button.</returns>
        public SplitButton Primary()
        {
            self.Kind = ButtonKind.Primary;
            return self;
        }
    }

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

    // C# finds no way from a State<double> to a Source<double?> by itself.
    private static Computed<double?> FollowKnown(Binding<double> value)
    {
        if (value.IsEmpty)
        {
            throw new ArgumentException("There is nothing to follow.", nameof(value));
        }

        return new Computed<double?>(() => value.GetValue());
    }
}
