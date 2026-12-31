// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A text that leads somewhere: to a page of the web, to a mail, or to another place of the app.</summary>
/// <remarks>
/// <code>
/// new Link("Read the guide", new Uri("https://xenoatom.github.io"));
/// new Link("Show the log").Click(() => view.Value = View.Log);
/// </code>
/// It opens an <see cref="Address"/> with <c>http</c>, <c>https</c> or <c>mailto</c> with the application that the user has chosen for it, and no other address: not a
/// file, and not a program. When nothing opens it, the link shows the address, with a button that copies it.
/// </remarks>
public sealed partial class Link : Pressable, IOpenedLink
{
    private readonly TextBlock _label;

    // The last press. The answer of an older one says nothing any more.
    private int _opened;

    /// <summary>Initializes a new instance of the <see cref="Link"/> class.</summary>
    public Link()
    {
        Cursor = CursorShape.Hand;
        AddChild(_label = new TextBlock { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }.Text(() => Text ?? AddressText));

        // A user wants to know where a link goes before they press it.
        GetInput().Tooltip = new Tooltip(() => Text is null || Text == AddressText ? null : AddressText, default);
    }

    /// <summary>Initializes a new instance of the <see cref="Link"/> class for something that <see cref="Clicked"/> does.</summary>
    /// <param name="text">The text.</param>
    public Link(string? text) : this() => Text = text;

    /// <summary>Initializes a new instance of the <see cref="Link"/> class for an address.</summary>
    /// <param name="text">The text, or <see langword="null"/> to show the address.</param>
    /// <param name="address">The address.</param>
    public Link(string? text, Uri? address) : this() => (Text, Address) = (text, address);

    /// <summary>Called when the link was pressed: with the pointer, with a key, or by a screen reader. A handler that sets <see cref="RoutedEventArgs.IsHandled"/> does it instead of the link.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Clicked;

    /// <summary>Gets or sets the text. Without one, the link shows its <see cref="Address"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Text { get; set; }

    /// <summary>Gets or sets where it leads. The link opens <c>http</c>, <c>https</c> and <c>mailto</c>. For all others it only shows the address.</summary>
    /// <remarks>
    /// For .NET two addresses are equal when only the part after the <c>#</c> differs, so writing such a one changes nothing. Write <see langword="null"/> before it.
    /// </remarks>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Uri? Address { get; set; }

    /// <summary>Gets the visual with the text. A renderer gives it its place and draws it.</summary>
    public Visual Label => _label;

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <summary>Gets the distance from the top of the label to the line on which the letters stand.</summary>
    internal double LabelBaseline => _label.Shown is { Lines: [var line, ..] } ? line.Baseline : _label.Size.Height;

    private string? AddressText => Address is { } address ? LinkOpener.GetText(address) : null;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetLink(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        (semantics.Role, semantics.Actions) = (Role.Link, semantics.Actions | SemanticActions.Press);
    }

    /// <inheritdoc/>
    protected override void OnPress()
    {
        _opened++;
        if (!Raise(ClickedEvent) && Address is { } address)
        {
            LinkOpener.Open(this, address, _opened);
        }
    }

    /// <inheritdoc/>
    /// <remarks>Two addresses that differ only after the # are equal for .NET.</remarks>
    bool IOpenedLink.IsCurrent(Uri address, int number) => number == _opened && Bind.Address.Peek() is { } now && LinkOpener.GetAddress(address) == LinkOpener.GetAddress(now);

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _opened++;
        base.OnDetached();
    }
}
