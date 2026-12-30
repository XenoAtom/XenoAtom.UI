// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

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

    /// <summary>Methods for what decides while the app runs what is in it.</summary>
    /// <typeparam name="T">The type of the structure.</typeparam>
    /// <param name="self">The structure.</param>
    extension<T>(T self)
        where T : Structure
    {
        /// <summary>Lets what is in the structure come and go: the content of an <see cref="If"/>, or each row of a <see cref="ForEach{T, TKey}"/>.</summary>
        /// <param name="transition">What is seen.</param>
        /// <param name="motion">How long it takes.</param>
        /// <returns>The structure.</returns>
        /// <remarks>
        /// What leaves is gone at once, for the app, the pointer, the keyboard and a screen reader. Only its last picture stays until the end, and the others
        /// take its room already. A picture with a secret does not stay. What is there when the structure itself appears comes without a transition.
        /// </remarks>
        public T Transition(Transition transition, Motion motion) => self.Transition(transition, motion, motion);

        /// <summary>Lets what is in the structure come and go, with a time for each.</summary>
        /// <param name="transition">What is seen.</param>
        /// <param name="coming">How long it takes to come.</param>
        /// <param name="leaving">How long it takes to leave.</param>
        /// <returns>The structure.</returns>
        public T Transition(Transition transition, Motion coming, Motion leaving)
        {
            self.SetTransition(transition, coming, leaving);
            return self;
        }
    }
}
