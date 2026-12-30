// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Words;
using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Settings.Shell;

/// <summary>What the group <c>look</c> says, for an app: the language, the theme, the skin, and how large and how lively everything is.</summary>
public sealed record SettingsLook
{
    /// <summary>The name of the group.</summary>
    public const string Group = "look";

    // Another object would be another skin, and all windows would fade to it.
    private static readonly DraftSkin s_draft = new();
    private static readonly HebrewWords s_hebrew = new();

    /// <summary>Gets the words.</summary>
    public SettingsWords Words { get; init; } = SettingsWords.English;

    /// <summary>Gets the name of the theme, or <c>System</c>.</summary>
    public string Theme { get; init; } = "System";

    /// <summary>Gets the skin.</summary>
    public Skin Skin { get; init; } = Skin.Default;

    /// <summary>Gets the density.</summary>
    public Density Density { get; init; } = Density.Regular;

    /// <summary>Gets the size of texts, where 1 is the usual one.</summary>
    public double TextScale { get; init; } = 1;

    /// <summary>Gets the accent, or <see langword="null"/> for the one of the theme.</summary>
    public Color? Accent { get; init; }

    /// <summary>Gets whether nothing glides and what repeats stands still, or <see langword="null"/> when the system decides.</summary>
    public bool? ReducesMotion { get; init; }

    /// <summary>Gets the fonts that the app brings, or <see langword="null"/> for the usual ones.</summary>
    public ThemeFonts? Fonts { get; init; }

    /// <summary>Reads the values of the group.</summary>
    /// <param name="state">The state of the group.</param>
    /// <returns>The look. What it does not know is as usual.</returns>
    public static SettingsLook Read(SettingsState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new SettingsLook
        {
            Words = Get("language") == "עברית" ? s_hebrew : SettingsWords.English,
            Theme = Get("theme") ?? "System",
            Skin = Get("skin") == "Draft" ? s_draft : Skin.Default,
            Density = Enum.TryParse<Density>(Get("density"), out var density) ? density : Density.Regular,
            TextScale = (double)(SettingJson.ReadNumber(Find("textSize")) ?? 100) / 100,
            ReducesMotion = SettingJson.ReadBoolean(Find("lessMotion")) == true ? true : null,
        };

        string? Get(string path) => SettingJson.ReadText(Find(path));

        string? Find(string path) => state.Values.FirstOrDefault(value => value.Path == path)?.Value;
    }

    /// <summary>Makes a theme with the sizes of this look.</summary>
    /// <param name="theme">The theme with the colors.</param>
    /// <returns>The theme.</returns>
    public Theme Adjust(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        theme = theme with { Density = Density, TextScale = TextScale };
        theme = Fonts is { } fonts ? theme with { Fonts = fonts } : theme;
        return Accent is { } accent ? theme.WithAccent(accent) : theme;
    }

    /// <summary>Gives everything to the app and to its window.</summary>
    /// <param name="application">The app.</param>
    /// <param name="window">The window.</param>
    public void Apply(Application application, Window window)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(window);
        if (Theme == "System")
        {
            application.Use(Adjust(XenoAtom.UI.Theme.Aubade), Adjust(XenoAtom.UI.Theme.Nocturne));
            application.FollowSystem = SystemLook.All;
        }
        else
        {
            application.Use(Adjust(GetTheme(Theme)));

            // Who chooses a theme here wants to see this one.
            application.FollowSystem = SystemLook.TextScale | SystemLook.Density;
        }

        application.Use(Skin);
        application.Use(Words);
        application.ReducesMotion = ReducesMotion;
        window.FlowDirection = Words.Direction;
    }

    /// <summary>Gets a theme by its name.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The theme, or the dark one for a name that nobody knows.</returns>
    internal static Theme GetTheme(string? name) => name switch
    {
        "Aubade" => XenoAtom.UI.Theme.Aubade,
        "Marcato" => XenoAtom.UI.Theme.Marcato,
        _ => XenoAtom.UI.Theme.Nocturne,
    };
}
