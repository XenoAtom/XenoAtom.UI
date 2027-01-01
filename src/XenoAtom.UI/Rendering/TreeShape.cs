// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Where the parts of the rows of a tree are: an arrow, an icon and the content, further from the side with each level.</summary>
internal static class TreeShape
{
    private const double ArrowGap = 5;
    private const double IconGap = 8;

    // How much of a gap a name can take, so that it stays whole.
    private const double Lack = 1;

    /// <summary>The space between the name and the badge.</summary>
    public const double PartGap = 8;

    /// <summary>The space before the end. It is larger, because a number of the badge and a time beside it would read as one.</summary>
    public const double EndGap = 12;

    /// <summary>Gets where a row begins. In a deep tree the levels are nearer to each other, so that at least two thirds of the width stay for the names.</summary>
    public static double GetStart(int level, int deepest, double width, ThemeSizes sizes)
    {
        // 18 beside an icon of 16. All of it grows with the text, as the icon does.
        var indent = sizes.Icon * 1.125;
        var step = Math.Min(indent, width / 3 / Math.Max(1, deepest));
        return RowShape.Side + (level * step);
    }

    /// <summary>Gets where the icon begins, or the content of a tree without icons.</summary>
    public static double GetIconStart(double start, ThemeSizes sizes) => start + GetArrowSize(sizes) + ArrowGap;

    /// <summary>Gets how wide the check box is, with the space behind it.</summary>
    public static double GetCheckWidth(ThemeSizes sizes) => sizes.Icon + IconGap;

    public static double GetContentStart(double start, bool hasIcon, ThemeSizes sizes) => GetIconStart(start, sizes) + (hasIcon ? sizes.Icon + IconGap : 0);

    /// <summary>Gets the place of the arrow, from the start of the row.</summary>
    public static RectF64 GetArrowPlace(double start, double height, ThemeSizes sizes)
    {
        var size = GetArrowSize(sizes);
        return RectF64.FromSize(start, (height - size) / 2, size, size);
    }

    /// <summary>
    /// Gives the parts behind the icon their widths. The end comes first, because it is short and is only useful as a whole. Then come some letters of the name, the badge, and the rest of the name.
    /// A badge never comes back where the end has gone: that would be one more change while somebody pulls at the edge.
    /// </summary>
    /// <param name="room">The room for all of them.</param>
    /// <param name="letters">What the name keeps, see <see cref="GetLetters"/>.</param>
    /// <param name="name">How wide the name would like to be.</param>
    /// <param name="badge">How wide the badge is, or 0 without one.</param>
    /// <param name="end">How wide the end is, or 0 without one.</param>
    /// <returns>The widths, without the gaps. A part that has no room is 0.</returns>
    public static (double Name, double Badge, double End) Share(double room, double letters, double name, double badge, double end)
    {
        var least = Math.Min(name, letters);
        (badge, end) = end <= room - least - EndGap ? (badge, end) : (end > 0 ? 0 : badge, 0);
        room -= end > 0 ? end + EndGap : 0;
        badge = badge > 0 && least + PartGap + badge <= room ? badge : 0;
        room -= badge > 0 ? badge + PartGap : 0;
        room = Math.Max(0, room);
        return (badge > 0 ? Fit(name, room) : end > 0 ? Math.Max(room, Fit(name, room)) : room, badge, end);
    }

    /// <summary>
    /// Gives the actions their width where the end was. The name stays as it is when the end and the badge have left enough room, so that no text moves while the pointer runs over the rows. A name
    /// that is in the way gives some of its letters.
    /// </summary>
    /// <param name="room">The room for all of them.</param>
    /// <param name="letters">What the name keeps, see <see cref="GetLetters"/>.</param>
    /// <param name="parts">The widths without the actions.</param>
    /// <param name="name">How wide the name would like to be.</param>
    /// <param name="actions">How wide the actions would like to be. Those without room go into the menu.</param>
    /// <returns>The widths, with the one of the actions as the end.</returns>
    public static (double Name, double Badge, double End) ShareWithActions(double room, double letters, (double Name, double Badge, double End) parts, double name, double actions)
    {
        actions = Math.Min(actions, Math.Max(0, room - Math.Min(name, letters) - EndGap));
        room = Math.Max(0, room - (actions > 0 ? actions + EndGap : 0));
        name = Math.Min(name, parts.Name);
        name = actions > 0 ? Fit(name, room) : Math.Min(name, room);
        return (name, parts.Badge > 0 && name + PartGap + parts.Badge <= room + Lack ? parts.Badge : 0, actions);
    }

    /// <summary>
    /// Gets how wide a name is that has a gap behind it. The widths are rounded to pixels, so a name that fits on one display can lack a part of a unit on another one, and would lose a letter for it.
    /// The gap gives this part.
    /// </summary>
    private static double Fit(double name, double room) => name <= room + Lack ? name : room;

    /// <summary>Gets how wide about ten letters of a name are, so that somebody knows which item it is. A badge that leaves less room goes.</summary>
    public static double GetLetters(ThemeSizes sizes) => 5 * sizes.Icon;

    /// <summary>Gets where a press opens and closes the item. It is larger than the arrow, and as high as the row.</summary>
    public static RectF64 GetArrowTarget(double start, double height, ThemeSizes sizes) => new(Math.Max(0, start - 5), 0, GetIconStart(start, sizes) - 1, height);

    /// <summary>Gets a place in a row that begins at the right.</summary>
    public static RectF64 Mirror(RectF64 place, double width, bool isRightToLeft)
        => isRightToLeft ? RectF64.FromSize(width - place.Right, place.Top, place.Width, place.Height) : place;

    private static double GetArrowSize(ThemeSizes sizes) => sizes.Icon * .75;
}
