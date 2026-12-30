// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>Methods that let a visual move and fade, and return it.</summary>
public static class MotionFluent
{
    /// <summary>Methods for all visuals.</summary>
    /// <typeparam name="T">The type of the visual.</typeparam>
    /// <param name="self">The visual.</param>
    extension<T>(T self)
        where T : Visual
    {
        /// <summary>Lets the visual glide when the layout gives it another place. See <see cref="Visual.Animation"/>.</summary>
        /// <param name="motion">How long it takes.</param>
        /// <returns>The visual.</returns>
        public T Animate(Motion motion)
        {
            self.Animation = motion;
            return self;
        }

        /// <summary>Sets how visible the visual is. See <see cref="Visual.Opacity"/>.</summary>
        /// <param name="opacity">A number from 0 to 1, a state, a computed value or another property.</param>
        /// <returns>The visual.</returns>
        public T Opacity(Source<double> opacity)
        {
            self.GetEffects().Bind.Opacity.BindTo(opacity);
            return self;
        }

        /// <summary>Sets how visible the visual is. See <see cref="Visual.Opacity"/>.</summary>
        /// <param name="opacity">Gets a number from 0 to 1. It runs again after a change of something that it has read.</param>
        /// <returns>The visual.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="opacity"/> is <see langword="null"/>.</exception>
        public T Opacity(Func<double> opacity)
        {
            self.GetEffects().Bind.Opacity.BindTo(new Computed<double>(opacity));
            return self;
        }
    }
}
