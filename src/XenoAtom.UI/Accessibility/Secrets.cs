// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>Knows which visuals nobody may read. See <see cref="Semantics.IsSecret"/>.</summary>
internal static class Secrets
{
    /// <summary>
    /// Finds the secret to which a visual belongs: itself, one around it, or the one at which its layer stands, such as a list of suggestions for a
    /// password.
    /// </summary>
    /// <returns>The outermost secret, or <see langword="null"/>.</returns>
    public static Visual? Find(Visual visual)
    {
        // A layer can stand at what is in another one, and this one at what is in the first.
        HashSet<Layer>? seen = null;
        return Find(visual);

        Visual? Find(Visual start)
        {
            Visual? found = null;
            for (var current = start; current is not null; current = current.Parent)
            {
                if (IsSecret(current))
                {
                    found = current;
                }

                if (current is Layer { Anchor: { } anchor } layer && (seen ??= []).Add(layer) && Find(Layer.GetContent(anchor)) is { } secret)
                {
                    found = secret;
                }
            }

            return found;
        }
    }

    /// <summary>Gets whether a visual belongs to a secret, or has one in it.</summary>
    public static bool Touches(Visual visual)
    {
        return Find(visual) is not null || HasSecret(visual);

        static bool HasSecret(Visual visual)
        {
            foreach (var child in visual.UntrackedChildren)
            {
                if (IsSecret(child) || HasSecret(child))
                {
                    return true;
                }
            }

            return false;
        }
    }

    private static bool IsSecret(Visual visual)
    {
        var semantics = default(Semantics);
        visual.Describe(ref semantics);
        return semantics.IsSecret;
    }
}
