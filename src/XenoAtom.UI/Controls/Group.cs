// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Controls that belong together, below a title.</summary>
/// <remarks>
/// <code>
/// new Group("Sound", new VStack(output, volume).Spacing(8))
/// </code>
/// A screen reader says the title when it comes to a control in the group.
/// </remarks>
public sealed partial class Group : Control
{
    private readonly TextBlock _label;

    /// <summary>Initializes a new instance of the <see cref="Group"/> class.</summary>
    public Group()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_label = new TextBlock { Wrapping = TextWrapping.NoWrap }.Text(() => Title));
    }

    /// <summary>Initializes a new instance of the <see cref="Group"/> class.</summary>
    /// <param name="title">What the controls have in common.</param>
    /// <param name="content">What is in the group.</param>
    public Group(string? title, Visual content) : this() => (Title, Content) = (title, content);

    /// <summary>Gets or sets what the controls have in common, in a word or two. Without one there is only the content.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Title { get; set; }

    /// <summary>Gets or sets what is in the group.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => Children is [_, var content] ? content : null;
        set
        {
            var old = Content;
            if (ReferenceEquals(value, old))
            {
                return;
            }

            if (old is not null)
            {
                RemoveChild(old);
            }

            if (value is not null)
            {
                AddChild(value);
            }
        }
    }

    /// <summary>Gets the visual with the <see cref="Title"/>. A renderer gives it its place and draws it.</summary>
    public Visual Label => _label;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetGroup(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.LabeledBy) = (Role.Group, _label);
}
