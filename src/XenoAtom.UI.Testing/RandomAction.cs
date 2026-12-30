// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Testing;

/// <summary>
/// Something that a random test does. Each number is taken modulo what is possible at this moment, so an action means something in each state, and any part of
/// a list of actions can be played too.
/// </summary>
internal readonly record struct RandomAction(int Kind, int Target, int What, int Value)
{
    private const int Limit = 1 << 20;

    public static RandomAction Next(Random random) => new(random.Next(Limit), random.Next(Limit), random.Next(Limit), random.Next(Limit));

    public static List<RandomAction> Create(Random random, int count) => [.. Enumerable.Range(0, count).Select(_ => Next(random))];

    /// <summary>Leaves out actions as long as the rest still fails, first many at once and then one by one.</summary>
    /// <param name="actions">A list that fails.</param>
    /// <param name="fails">Plays a list from the start, and returns whether it fails.</param>
    /// <returns>A list that fails, of which no single action can be left out. Another part of the first list can be shorter still.</returns>
    public static List<T> Shorten<T>(List<T> actions, Func<List<T>, bool> fails)
    {
        for (var size = Math.Max(1, actions.Count / 2); actions.Count > 0; size = Math.Max(1, size / 2))
        {
            var hasChanged = false;
            for (var i = 0; i + size <= actions.Count;)
            {
                var fewer = actions.ToList();
                fewer.RemoveRange(i, size);
                if (fails(fewer))
                {
                    (actions, hasChanged) = (fewer, true);
                }
                else
                {
                    i += size;
                }
            }

            // Without a later action, an earlier one can have become useless too.
            if (size == 1 && !hasChanged)
            {
                break;
            }
        }

        return actions;
    }
}
