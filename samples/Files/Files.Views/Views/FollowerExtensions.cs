// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Files.Views;

internal static class FollowerExtensions
{
    /// <summary>Begins to follow, and ends with the window. Without an end it would keep the window in memory, as long as it follows something that stays, such as the theme.</summary>
    /// <param name="follower">What follows.</param>
    /// <param name="session">The session of the window.</param>
    public static void StartWith<T>(this Follower<T> follower, FilesSession session)
    {
        session.EndWithThis(follower);
        follower.Start();
    }
}
