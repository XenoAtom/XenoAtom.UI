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

    // Renderers and styles, each type once. It is replaced as a whole.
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

    public void Use(Theme theme) => _theme.Value = theme;

    public void Use(Skin skin) => _skin.Value = skin;

    public void Use(ControlRenderer renderer) => UsePart(renderer, static (part, renderer) => part is ControlRenderer other && other.ControlType == ((ControlRenderer)renderer).ControlType);

    public void Use(IControlStyle style) => UsePart(style, static (part, style) => part.GetType() == style.GetType());

    /// <summary>Gets whether a value tells how something looks. Each control reads such ones.</summary>
    public static bool IsStyle(ReactiveValue value) => value is State<Theme?> or State<Skin?> or State<object[]> or Computed<ThemeSizes>;

    /// <summary>Gets what was set here: renderers and styles, the skin, the theme.</summary>
    public IEnumerable<object> GetOwnParts() => [.. _parts.Value, .. new object?[] { _skin.Value, _theme.Value }.OfType<object>()];

    /// <summary>Gets what draws a control: the nearest renderer or skin.</summary>
    public ControlRenderer GetRenderer(Control control)
    {
        for (var scope = this; scope is not null; scope = scope.Parent)
        {
            foreach (var part in scope._parts.Value)
            {
                if (part is ControlRenderer renderer && renderer.Accepts(control))
                {
                    return renderer;
                }
            }

            if (scope._skin.Value is { } skin)
            {
                return control.GetRendererOf(skin);
            }
        }

        return control.GetRendererOf(Skin.Default);
    }

    /// <summary>Gets a value from the nearest style that has it.</summary>
    public TValue? GetStyle<TStyle, TValue>(Func<TStyle, TValue?> get)
        where TStyle : class, IControlStyle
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
