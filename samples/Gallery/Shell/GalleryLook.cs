// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Gallery.Shell;

/// <summary>What the person has chosen in the panel at the right. Each choice changes the whole app at once.</summary>
internal sealed class GalleryLook
{
    public static readonly (string Name, Color? Color)[] Accents =
    [
        ("Default", null),
        ("Teal", Color.FromOklch(.74, .12, 190)),
        ("Green", Color.FromOklch(.74, .15, 152)),
        ("Amber", Color.FromOklch(.78, .14, 80)),
        ("Rose", Color.FromOklch(.70, .17, 5)),
        ("Violet", Color.FromOklch(.68, .16, 300)),
    ];

    // Another one would be another skin, and all windows would fade to it.
    private static readonly DraftSkin s_draft = new();

    private readonly Application _application;
    private readonly Window _window;

    public GalleryLook(Application application, Window window, GalleryOptions options)
    {
        (_application, _window) = (application, window);
        Theme = new(options.Theme);
        Accent = new(options.Accent);
        Density = new(options.Density);
        TextSize = new(options.TextSize);
        Skin = new(options.Skin);
        Speed = new(options.Speed);
        MovesControls = new(options.MovesControls);
        HasSoftScrolling = new(options.HasSoftScrolling);
        Motion = new(options.Motion);
        IsRightToLeft = new(options.IsRightToLeft);
        Apply();
    }

    public State<ThemeChoice> Theme { get; }

    public State<string> Accent { get; }

    public State<Density> Density { get; }

    /// <summary>Gets the size of texts in percent.</summary>
    public State<int> TextSize { get; }

    public State<SkinChoice> Skin { get; }

    /// <summary>Gets how fast everything moves, in percent.</summary>
    public State<int> Speed { get; }

    /// <summary>Gets whether controls glide and fade by themselves. Otherwise all of it is there at once.</summary>
    public State<bool> MovesControls { get; }

    /// <summary>Gets whether the wheel and the keys scroll softly. Otherwise the content is there at once.</summary>
    public State<bool> HasSoftScrolling { get; }

    /// <summary>Gets whether anything moves at all, also what a page asks for.</summary>
    public State<MotionChoice> Motion { get; }

    public State<bool> IsRightToLeft { get; }

    /// <summary>Gets how much more room larger texts need. They can also be those of the system. Smaller ones leave the room as it is: the pictures of the themes need it.</summary>
    public double TextScale => Math.Max(1, _application.Theme.TextScale);

    /// <summary>Gives everything that is chosen to the app and to the window.</summary>
    public void Apply()
    {
        var accent = Array.Find(Accents, accent => accent.Name == Accent.Value).Color;
        switch (Theme.Value)
        {
            case ThemeChoice.System:
                _application.Use(Create(XenoAtom.UI.Theme.Aubade), Create(XenoAtom.UI.Theme.Nocturne));
                _application.FollowSystem = accent is null ? SystemLook.All : SystemLook.All & ~SystemLook.Accent;
                break;
            case var name:
                _application.Use(Create(name switch
                {
                    ThemeChoice.Aubade => XenoAtom.UI.Theme.Aubade,
                    ThemeChoice.Marcato => XenoAtom.UI.Theme.Marcato,
                    _ => XenoAtom.UI.Theme.Nocturne,
                }));

                // Who chooses a theme here wants to see this one.
                _application.FollowSystem = SystemLook.TextScale | SystemLook.Density;
                break;
        }

        _application.Use(Skin.Value == SkinChoice.Draft ? s_draft : XenoAtom.UI.Rendering.Skin.Default);
        _application.ReducesMotion = Motion.Value switch { MotionChoice.Less => true, MotionChoice.Full => false, _ => null };
        _application.Motions = (MovesControls.Value ? MotionSettings.Default : MotionSettings.None) with
        {
            Speed = Speed.Value / 100d,
            Scroll = HasSoftScrolling.Value ? XenoAtom.UI.Motion.Eighth : XenoAtom.UI.Motion.None,
        };
        _window.FlowDirection = IsRightToLeft.Value ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        Theme Create(Theme theme)
        {
            theme = theme with { Density = Density.Value, TextScale = TextSize.Value / 100d };
            return accent is { } color ? theme.WithAccent(color) : theme;
        }
    }
}

internal enum ThemeChoice
{
    System,
    Nocturne,
    Aubade,
    Marcato,
}

internal enum SkinChoice
{
    Timbre,
    Draft,
}

internal enum MotionChoice
{
    System,
    Full,
    Less,
}
