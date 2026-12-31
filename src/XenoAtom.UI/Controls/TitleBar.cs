// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The title of a window: an icon, the title, controls, and the buttons of the window.</summary>
/// <remarks>
/// <code>
/// new Window("Letters") { TitleBar = new TitleBar { Subtitle = "Inbox", Content = search }, Content = letters }
/// </code>
/// <para>
/// Each window makes one by itself. An application sets <see cref="Window.TitleBar"/> to have something on it. The system moves the window with the bar, and what is on
/// it, such as a button, is used as always. macOS draws its own three buttons, and the bar leaves their place free and is as high as they need. Elsewhere the bar has
/// the buttons that the window can use.
/// </para>
/// <para>
/// Where the system draws the title, the bar has only its <see cref="Content"/> and the <see cref="Subtitle"/>, and without a content it is not there. One in the content
/// of a window is the title of the window only when <see cref="Window.TitleBar"/> is <see langword="null"/>. Otherwise it is a picture of one.
/// </para>
/// </remarks>
public sealed partial class TitleBar : Control
{
    private readonly TitleIcon _icon;
    private readonly TextBlock _title;
    private readonly TextBlock _subtitle;
    private readonly WindowButton[] _buttons;

    // The visuals without the content.
    private const int PartCount = 6;

    /// <summary>Initializes a new instance of the <see cref="TitleBar"/> class.</summary>
    public TitleBar()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_icon = new TitleIcon(this).IsVisible(() => _icon!.HasPicture && !HasSystemButtons && !IsBesideSystemTitle));
        AddChild(_title = new TextBlock { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }.Text(() => Title ?? Host?.Title).IsVisible(() => !IsBesideSystemTitle && !string.IsNullOrEmpty(Title ?? Host?.Title)));
        AddChild(_subtitle = new TextBlock { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }.Text(() => Subtitle).IsVisible(() => !string.IsNullOrEmpty(Subtitle)));
        _buttons =
        [
            new WindowButton(Hosting.WindowPart.Minimize).IsVisible(() => HasButtons && Host!.Owner is null),
            new WindowButton(Hosting.WindowPart.Maximize).IsVisible(() => HasButtons && (_buttons![1].IsRestoring || CanMaximize(Host!))),
            new WindowButton(Hosting.WindowPart.Close).IsVisible(() => HasButtons),
        ];
        foreach (var button in _buttons)
        {
            AddChild(button);
        }
    }

    /// <summary>Gets or sets the title, or <see langword="null"/>, the default, for the <see cref="Window.Title"/>. An empty one is not there, also for a screen reader.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Title { get; set; }

    /// <summary>Gets or sets what the window shows, such as a machine or a document, or <see langword="null"/>. It goes first when there is no room.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Subtitle { get; set; }

    /// <summary>
    /// Gets or sets what stands before the title, such as an <see cref="Controls.Icon"/> or an <see cref="Image"/>, or <see langword="null"/> for the
    /// <see cref="Window.Icon"/>. It is not shown where the system draws the buttons: no window of macOS has an icon there.
    /// </summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Icon
    {
        get => _icon.Content;
        set => _icon.Content = value;
    }

    /// <summary>
    /// Gets or sets the controls on the bar, or <see langword="null"/>. They have the room between the title and the buttons, and stand at its end. Their
    /// <see cref="Visual.HorizontalAlignment"/> chooses another place.
    /// </summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get
        {
            // Who reads it hears of another one.
            _ = Children;
            return field;
        }
        set
        {
            Replace(field, value, 3);
            field = value;
        }
    }

    /// <summary>Gets the visual with the <see cref="Icon"/>. A renderer gives it its place and draws it. It is not visible when there is no icon to show.</summary>
    public Visual IconPart => _icon;

    /// <summary>Gets the visual with the title. A renderer gives it its place and draws it.</summary>
    public Visual TitlePart => _title;

    /// <summary>Gets the visual with the <see cref="Subtitle"/>. A renderer gives it its place and draws it.</summary>
    public Visual SubtitlePart => _subtitle;

    /// <summary>Gets the buttons of the window in their order. Those that the window cannot use are not visible.</summary>
    public ReadOnlySpan<WindowButton> Buttons => _buttons;

    /// <summary>Gets whether the user works with the window. The title of another one is quieter.</summary>
    public bool IsWindowActive => Host is { IsActive: true };

    /// <summary>Gets whether the system draws its buttons over this bar.</summary>
    public bool HasSystemButtons => IsTitle && (Host!.Application!.Features & PlatformFeatures.SystemButtons) != 0;

    /// <summary>Gets where the system draws its buttons, in units of the window. It is empty where there are none, such as in full screen, and where the bar has them.</summary>
    public RectF64 SystemButtons => IsTitle ? Host!.SystemButtons : default;

    /// <summary>Gets whether the bar has something to show in the place that the window has for it.</summary>
    internal bool IsNeeded => !IsBesideSystemTitle || Children.Length > PartCount;

    /// <summary>Gets or sets a number that changes when the bar comes into a window or leaves it.</summary>
    [Bindable]
    private partial int HostVersion { get; set; }

    /// <summary>Gets the window. Who asks for it hears when it is another one.</summary>
    private Window? Host
    {
        get
        {
            _ = HostVersion;
            return Window;
        }
    }

    private bool HasButtons => IsTitle && (Host!.Application!.Features & PlatformFeatures.SystemButtons) == 0;

    /// <summary>Gets the icon that the window has, for a bar without one of its own.</summary>
    internal Bitmap? WindowIcon => Host?.Icon;

    /// <summary>Gets whether this is the title of a window whose frame the application draws, and not a second one in its content.</summary>
    private bool IsTitle => Host is { HasOwnFrame: true, TitleBar: var bar } && (bar is null || ReferenceEquals(bar, this));

    /// <summary>Gets whether this is the bar of the window, and the system draws the title above it.</summary>
    private bool IsBesideSystemTitle => Host is { HasSystemTitle: true, TitleBar: { } bar } && ReferenceEquals(bar, this);

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override WindowPart? WindowPart => IsTitle ? Hosting.WindowPart.Title : Hosting.WindowPart.Content;

    /// <inheritdoc/>
    /// <remarks><see cref="IsWindowActive"/> has the bit 1.</remarks>
    protected override int FadingStates => IsWindowActive ? 1 : 0;

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        HostVersion++;
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        HostVersion++;
        base.OnDetached();
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetTitleBar(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.TitleBar;

    /// <summary>Gets whether a window can fill the display: not one with a size of its own or with a limit.</summary>
    private static bool CanMaximize(Window window) => !window.SizeToContent && window.MaxSize is { Width: <= 0, Height: <= 0 };

    private void Replace(Visual? old, Visual? value, int index)
    {
        VerifyAccess();
        if (ReferenceEquals(old, value))
        {
            return;
        }

        if (value is not null)
        {
            // Nothing changes when it cannot come here.
            VerifyCanAdd(value);
        }

        if (old is not null)
        {
            RemoveChild(old);
        }

        if (value is not null)
        {
            InsertChild(index, value);
        }
    }
}
