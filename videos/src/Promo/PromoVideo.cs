// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Videos.Promo;

/// <summary>The promotional video of an event: a page in <c>promos/&lt;event&gt;/</c> that edits its clips into one video, with the music.</summary>
/// <param name="Title">The title in the finished file.</param>
/// <param name="Music">The music, from the root of the repository. It is not in git, and without it the video is silent.</param>
/// <param name="BeatsPerMinute">The speed of the music. All cuts of the page are on its beats.</param>
/// <param name="MusicStart">Where the music starts. The page for a look at the video helps to choose it.</param>
/// <param name="FirstBeat">The time of the first beat in the music.</param>
internal sealed record PromoVideo(string Title, string Music, double BeatsPerMinute, TimeSpan MusicStart, TimeSpan FirstBeat = default)
{
    /// <summary>The frames in a second.</summary>
    public const int FrameRate = 60;

    /// <summary>Gets the file with the music.</summary>
    public string MusicFile => Path.GetFullPath(Path.Join(Folders.Root, Music));
}
