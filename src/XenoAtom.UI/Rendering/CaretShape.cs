// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Rendering;

/// <summary>The caret of all controls in which somebody writes, and the line below a text in work of an input method.</summary>
internal static class CaretShape
{
    public const double Width = 1.5;

    // Some users set a very large number, so that the caret stands still.
    private static readonly TimeSpan s_longestBlink = TimeSpan.FromMinutes(1);

    /// <summary>Gets how long the caret is there before it goes away, or no time when it stands still.</summary>
    public static TimeSpan GetBlinkTime(Window window)
    {
        var time = window.Application!.SystemSettings.CaretBlinkTime ?? TimeSpan.FromSeconds(.5);
        return time <= TimeSpan.Zero || time > s_longestBlink ? TimeSpan.Zero : time;
    }

    /// <summary>Lets what is drawn until the end of the scope blink.</summary>
    /// <param name="context">What it is drawn with.</param>
    /// <param name="time">The time of <see cref="GetBlinkTime"/>.</param>
    /// <param name="start">When it begins with a caret that is there.</param>
    /// <remarks>The system says how long it takes, whatever the tempo of the theme is.</remarks>
    public static PartScope Blinking(DrawContext context, TimeSpan time, TimeSpan start)
        => context.Pulsing(Pulse.Blink(new Motion(time * 2 * (context.Theme.Tempo / Motion.NormalTempo))) with { Start = start });

    /// <summary>Draws a caret.</summary>
    /// <param name="context">What it is drawn with.</param>
    /// <param name="place">Its place, as high as the line. The width does not matter.</param>
    /// <param name="height">The height, when the line is higher.</param>
    public static void Draw(DrawContext context, RectF64 place, double height)
    {
        height = Math.Min(place.Height, height);
        context.Fill(RectF64.FromSize(place.Left - (Width / 2), place.Top + ((place.Height - height) / 2), Width, height), ThemeColor.Accent);
    }

    /// <summary>Draws the line below a part of a text in work. It is a thick one where the user chooses now, and a gap between two parts says where one ends.</summary>
    /// <param name="context">What it is drawn with.</param>
    /// <param name="area">The place of the text.</param>
    /// <param name="bottom">Where the middle of the line is.</param>
    /// <param name="isActive">Whether the user chooses another text for this part now.</param>
    public static void Underline(DrawContext context, RectF64 area, double bottom, bool isActive)
    {
        var height = isActive ? 2 : 1;
        context.Fill(RectF64.FromSize(area.Left + .5, bottom - (height / 2d), Math.Max(1, area.Width - 1), height), isActive ? ThemeColor.Accent : ThemeColor.InkSoft);
    }
}
