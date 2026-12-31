// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a name in a bar with menus. The one whose menu is open is raised, and the one with the keyboard has the color of the accent.</summary>
public class TimbreMenuBarItem : ControlRenderer<MenuBarItem>
{
    private const double Side = 9;

    /// <summary>Gets the renderer.</summary>
    public static TimbreMenuBarItem Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(MenuBarItem control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var height = context.Sizes.MenuRow - 2;
        return control.Label is null
            ? new SizeHints(context.RoundUp(new SizeF64(context.Sizes.SmallIcon + (2 * Side), height)))
            : context.Content(control, new InsetsF64(Side, 0), TextKind.Body).AtLeast(context.RoundUp(new SizeF64(0, height)));
    }

    /// <inheritdoc/>
    public override void Render(MenuBarItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var ink = GetInk(control);
        if (control.Label is { } label)
        {
            context.Draw(label, ink);
        }
        else
        {
            var side = context.Theme.Sizes.SmallIcon;
            context.Icon(Icons.More, RectF64.FromSize((context.Bounds.Width - side) / 2, (context.Bounds.Height - side) / 2, side, side), ink);
        }

        if (control.LetterArea is { } letter)
        {
            DrawLetter(control, context, letter, ink);
        }
    }

    /// <summary>Draws what is behind the name: nothing while it rests.</summary>
    /// <param name="control">The item.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(MenuBarItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsEffectivelyEnabled)
        {
            return;
        }

        if (control.IsFocused)
        {
            RowShape.DrawCurrent(context);
        }
        else if (control.IsOpen)
        {
            context.Surface(context.Bounds, context.Theme.Sizes.ChoiceRadius, ThemeColor.Choice, Relief.Choice);
        }
        else if (control.IsHovered)
        {
            context.Fill(context.Bounds, context.Theme.Sizes.ChoiceRadius, ThemeColor.Hover);
        }
    }

    /// <summary>Draws the line below the letter that opens the menu.</summary>
    /// <param name="control">The name in the bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="letter">The place of the letter. Its lower edge is the line on which the text stands.</param>
    /// <param name="color">The color of the name.</param>
    protected virtual void DrawLetter(MenuBarItem control, DrawContext context, RectF64 letter, ThemeColor color)
        => context.Fill(RectF64.FromSize(letter.Left, letter.Bottom + 1.5, letter.Width, 1), color);

    /// <summary>Gets the color of the name.</summary>
    /// <param name="control">The item.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(MenuBarItem control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsFocused ? ThemeColor.OnAccent : ThemeColor.Ink;
    }

    /// <inheritdoc/>
    /// <remarks>The face shows it.</remarks>
    protected override void DrawFocus(MenuBarItem control, DrawContext context)
    {
    }
}
