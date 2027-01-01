// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A title that opens and closes what is below it. A closed one can say in a word what is in it.</summary>
/// <remarks>
/// <code>
/// new Collapsible("Restart", () => new RestartOptions(service)).Summary(() => $"at most {service.Restarts} times")
/// </code>
/// <para>
/// The content is in the tree only while it is open. A closed one stays in memory with all that somebody has done in it, and nothing in it runs. It fills the width, and an
/// <see cref="Controls.Accordion"/> has several of them.
/// </para>
/// </remarks>
public sealed partial class Collapsible : Control
{
    private readonly CollapsibleHeader _header;
    private readonly CollapsibleBody _body;

    // Whether somebody has pressed the title. Only then it outlives a hot reload: else it is as the new code says.
    private bool _isUsed;

    /// <summary>Initializes a new instance of the <see cref="Collapsible"/> class.</summary>
    public Collapsible()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_header = new CollapsibleHeader(this));
        AddChild(_body = new CollapsibleBody(this));
    }

    /// <summary>Initializes a new instance of the <see cref="Collapsible"/> class.</summary>
    /// <param name="title">What is in it, in a word or two.</param>
    /// <param name="content">What it shows while it is open.</param>
    public Collapsible(string? title, Visual content) : this() => (Title, Content) = (title, content);

    /// <summary>Initializes a new instance of the <see cref="Collapsible"/> class.</summary>
    /// <param name="title">What is in it, in a word or two.</param>
    /// <param name="create">Makes what it shows, when it opens for the first time.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    public Collapsible(string? title, Func<Visual> create) : this()
    {
        ArgumentNullException.ThrowIfNull(create);
        Title = title;
        _body.Create = create;
    }

    /// <summary>Called when somebody has opened or closed it, and not when the app sets <see cref="IsExpanded"/>.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Toggled;

    /// <summary>Gets or sets what is in it, in a word or two.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Title { get; set; }

    /// <summary>Gets or sets a quiet text at the end of the title, such as what is chosen in it. When there is no room for both, it is cut first.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Summary { get; set; }

    /// <summary>Gets or sets whether the content is shown. When it follows a function, a press does not change it. Then the app does, in <see cref="Toggled"/>.</summary>
    [Bindable]
    public partial bool IsExpanded { get; set; }

    /// <summary>Gets or sets whether the content begins below the text of the title. Otherwise it begins below the arrow, and has the whole width.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool IndentsContent { get; set; } = true;

    /// <summary>Gets or sets what it shows while it is open. It is <see langword="null"/> as long as nobody has made it.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => _body.Held;
        set => _body.Hold(value);
    }

    /// <summary>Gets the visual with the title. A renderer gives it its place and draws it.</summary>
    public CollapsibleHeader HeaderPart => _header;

    /// <summary>Gets the visual with the content. It takes no room while it is closed. A renderer gives it its place and draws it.</summary>
    public Visual ContentPart => _body;

    /// <summary>Gets the accordion in which it is, or <see langword="null"/>.</summary>
    internal Accordion? Accordion
    {
        get
        {
            var around = PlaceParent;
            while (around is not null and not Collapsible and not UI.Controls.Accordion)
            {
                around = around.PlaceParent;
            }

            return around as Accordion;
        }
    }

    /// <summary>Opens or closes it as a press on the title does.</summary>
    internal void Toggle()
    {
        _isUsed = true;
        var opens = !Bind.IsExpanded.Peek();
        Turn(opens);
        if (opens)
        {
            Accordion?.CloseOthers(this);
        }

        Raise(ToggledEvent);
    }

    /// <summary>Sets <see cref="IsExpanded"/>, unless only the app can.</summary>
    internal void Turn(bool isExpanded)
    {
        if (Bind.IsExpanded.CanWrite)
        {
            IsExpanded = isExpanded;
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetCollapsible(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.LabeledBy) = (Role.Group, _header.Label);

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is Collapsible { _isUsed: true } collapsible)
        {
            _isUsed = true;
            Turn(collapsible.IsExpanded);
        }
    }
}

/// <summary>What a <see cref="Collapsible"/> shows. It is in the tree only while it is open.</summary>
internal sealed class CollapsibleBody(Collapsible owner) : Structure
{
    /// <summary>Gets the content, also while it is not in the tree.</summary>
    public Visual? Held { get; private set; }

    /// <summary>Sets what makes the content when it is needed.</summary>
    public Func<Visual>? Create { private get; set; }

    public void Hold(Visual? content)
    {
        if (ReferenceEquals(content, Held))
        {
            return;
        }

        if (content?.Parent is not null)
        {
            throw new InvalidOperationException($"{content} is in a visual already.");
        }

        (Held, Create) = (content, null);
        InvalidateContent();
    }

    /// <inheritdoc/>
    internal override (Motion Coming, Motion Leaving)? GetControlTransition(MotionSettings motions) => (Motion.None, GetClosing(motions));

    // What closes gives its room back faster than what opens takes it.
    private static Motion GetClosing(MotionSettings motions) => motions.Glide.Duration < motions.Room.Duration ? motions.Glide : motions.Room;

    internal override void UpdateContent()
    {
        var isExpanded = owner.IsExpanded;

        // What the function of the app reads belongs to its visuals, and must not make them again.
        using var untracked = Run.Untracked();
        var motions = ControlMotions;
        if (isExpanded == Content is null)
        {
            SystemWindow!.Motions.Room.Keep(owner, isExpanded ? motions.Room : GetClosing(motions));
        }

        if (isExpanded)
        {
            if (Create is { } create)
            {
                Held = create();
                Create = null;
            }

            SetTransition(Transition.Cover, default, default);
            owner.KeepReadyToGlide();
            SetContent(Held);
            return;
        }

        if (SystemWindow!.FocusedVisual is { } focused && IsSelfOrAround(focused))
        {
            owner.HeaderPart.Focus();
        }

        SetContent(null);
    }
}
