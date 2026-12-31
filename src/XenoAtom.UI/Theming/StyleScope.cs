// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI;

/// <summary>
/// What a visual gives with <c>Use</c> to everything below it. Only a visual that uses something has one, and all visuals below share it.
/// </summary>
internal sealed class StyleScope
{
    private readonly State<Theme?> _theme = new(null);
    private readonly State<Skin?> _skin = new(null);

    // Renderers, styles and words, each type once. It is replaced as a whole.
    private readonly State<object[]> _parts = new([]);

    // It is never made in a run: a run depends on the inputs of what it has made itself, so it would run again for each theme.
    private Computed<ThemeSizes> _sizes;

    public StyleScope() => _sizes = CreateSizes();

    /// <summary>Gets or sets the scope around this one. No run sees the change, so whoever sets it lets all runs below run again.</summary>
    public StyleScope? Parent
    {
        get;
        set
        {
            field = value;

            // It has read what was around before.
            _sizes = CreateSizes();
        }
    }

    public Theme Theme => Find(static scope => scope._theme.Value) ?? Theme.Nocturne;

    /// <summary>Gets the sizes of the theme. A run that reads them does not run again for a theme with other colors.</summary>
    public ThemeSizes Sizes => _sizes.Value;

    /// <summary>Gets the theme that was set here, or <see langword="null"/>. No run depends on it.</summary>
    public Theme? OwnTheme => _theme.Peek();

    /// <summary>Changes the theme.</summary>
    /// <param name="theme">The theme, or <see langword="null"/> for the one around.</param>
    /// <returns>What of the look is another one than before.</returns>
    public LookPart Use(Theme? theme)
    {
        using var untracked = Run.Untracked();
        var sizes = Theme.Sizes;
        return !Change(_theme, theme) ? LookPart.None : Theme.Sizes == sizes ? LookPart.Colors : LookPart.Sizes;
    }

    /// <summary>Changes the skin.</summary>
    /// <returns>What of the look is another one than before.</returns>
    public LookPart Use(Skin skin) => Change(_skin, skin) ? LookPart.Renderers : LookPart.None;

    public void Use(ControlRenderer renderer) => UsePart(renderer, static (part, renderer) => part is ControlRenderer other && other.ControlType == ((ControlRenderer)renderer).ControlType);

    public void Use(IControlStyle style) => UsePart(style, static (part, style) => part.GetType() == style.GetType());

    public void Use(UIStrings strings) => UsePart(strings, static (part, _) => part is UIStrings);

    /// <summary>Gets the nearest words, or <see langword="null"/> when nobody has given some.</summary>
    public UIStrings? Strings => Find(static scope => Array.Find(scope._parts.Value, static part => part is UIStrings) as UIStrings);

    /// <summary>Gets whether a value tells how something looks. Each control reads such ones.</summary>
    public static bool IsStyle(ReactiveValue value) => value is State<Theme?> or State<Skin?> or State<object[]> or Computed<ThemeSizes>;

    /// <summary>Gets what was set here: renderers, styles and words, the skin, the theme.</summary>
    public IEnumerable<object> GetOwnParts() => [.. _parts.Value, .. new object?[] { _skin.Value, _theme.Value }.OfType<object>()];

    /// <summary>Gets what draws a control: its own look, or the nearest renderer or skin.</summary>
    public ControlRenderer GetRenderer(Control control)
    {
        if (control.OwnLook is { } look && !IsAround(look, control))
        {
            return look;
        }

        for (var scope = this; scope is not null; scope = scope.Parent)
        {
            // One for this control comes before one for its base class, in whatever order the app has given them.
            ControlRenderer? nearest = null;
            foreach (var part in scope._parts.Value)
            {
                if (part is ControlRenderer renderer && renderer.Accepts(control) && !IsAround(renderer, control)
                    && (nearest is null || nearest.ControlType.IsAssignableFrom(renderer.ControlType)))
                {
                    nearest = renderer;
                }
            }

            if (nearest is not null)
            {
                return nearest;
            }

            if (scope._skin.Value is { } skin && control.GetRendererOf(skin) is var drawn && !IsAround(drawn, control))
            {
                return drawn;
            }
        }

        return control.GetRendererOf(Skin.Default);

        // A renderer that makes a button of others, one of which is a button, does not draw this one too. It would never end.
        static bool IsAround(ControlRenderer renderer, Control control)
        {
            if (renderer.IsComposed && control.IsMadeByRenderer)
            {
                for (var visual = control.Parent; visual is not null; visual = visual.Parent)
                {
                    if (visual is ControlComposition composition && ReferenceEquals(composition.Renderer, renderer))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>Gets what draws the marks of a drag: the one of the nearest skin.</summary>
    public DropLook GetDropLook()
    {
        for (var scope = this; scope is not null; scope = scope.Parent)
        {
            if (scope._skin.Value is { } skin)
            {
                return skin.GetDropLook();
            }
        }

        return Skin.Default.GetDropLook();
    }

    /// <summary>Gets a value from the nearest style that has it.</summary>
    public TValue? GetStyle<TStyle, TValue>(Func<TStyle, TValue?> get)
        where TStyle : IControlStyle
        where TValue : struct
    {
        for (var scope = this; scope is not null; scope = scope.Parent)
        {
            foreach (var part in scope._parts.Value)
            {
                if (part is TStyle style && get(style) is { } value)
                {
                    return value;
                }
            }
        }

        return null;
    }

    private static bool Change<T>(State<T?> state, T? value)
        where T : class
    {
        var old = state.Peek();
        state.Value = value;
        return !Equals(value, old);
    }

    private Computed<ThemeSizes> CreateSizes() => new(() => Theme.Sizes);

    private void UsePart(object part, Func<object, object, bool> replaces)
    {
        var parts = _parts.Peek();
        var index = Array.FindIndex(parts, other => replaces(other, part));
        if (index < 0)
        {
            _parts.Value = [.. parts, part];
            return;
        }

        var copy = (object[])parts.Clone();
        copy[index] = part;
        _parts.Value = copy;
    }

    private T? Find<T>(Func<StyleScope, T?> get)
        where T : class
    {
        for (var scope = this; scope is not null; scope = scope.Parent)
        {
            if (get(scope) is { } value)
            {
                return value;
            }
        }

        return null;
    }
}

/// <summary>What of a look has changed. It decides whether the old one can fade: two layouts over each other show each text twice.</summary>
internal enum LookPart
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>Only colors. Everything stays at its place.</summary>
    Colors,

    /// <summary>How controls are drawn. Only the layout can tell whether something gets another place.</summary>
    Renderers,

    /// <summary>The size of controls or texts.</summary>
    Sizes,
}
