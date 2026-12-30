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

    /// <summary>Gets whether a visual is one itself.</summary>
    public static bool IsSecret(Visual visual)
    {
        // The change log asks while the layout runs, and the layout does not depend on the answer.
        using var untracked = Run.Untracked();
        var semantics = default(Semantics);
        try
        {
            visual.Describe(ref semantics);
            semantics.IsSecret |= visual.Parent?.IsSecretPart(visual) == true;
        }
        catch (Exception)
        {
            // Nobody knows what it is. A tool asks in the middle of a frame, and the app must not fail because of it.
            return true;
        }

        return semantics.IsSecret;
    }
}
