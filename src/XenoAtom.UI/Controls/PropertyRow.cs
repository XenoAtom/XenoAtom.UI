// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;
using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A row of a <see cref="PropertyGrid"/>: the name, what changes the value, and a dot that brings the default back.</summary>
public sealed class PropertyRow : Field
{
    private readonly PropertyGrid _grid;

    internal PropertyRow(PropertyGrid grid, Property property)
    {
        (_grid, Property) = (grid, property);
        Label = property.Name;
        var label = (TextBlock)LabelPart;
        (label.Wrapping, label.MaxLines, label.Color) = (TextWrapping.NoWrap, 1, property.NameColor);

        // A name that is cut off is read there too.
        LabelPart.Tooltip(property.Help is { } help ? $"{property.Name}: {help}" : property.Name);
        Content = property.IsReadOnly ? CreateText(property) : property.CreateEditor();
        Action = new PropertyReset(this);
        if (property is RemoteProperty { IsReadOnly: false, Choices: not null } remote)
        {
            this.Error(() => remote.Refused);
        }
    }

    /// <summary>Gets the property.</summary>
    public Property Property { get; }

    /// <summary>Gets whether somebody can bring the default back.</summary>
    public bool CanReset => !Property.IsReadOnly && Property.IsChanged;

    /// <summary>Gets how much of the width the names have.</summary>
    internal double NameShare => _grid.NameShare;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetPropertyRow(this);
    }

    /// <summary>Makes the text of a value that nobody can change here.</summary>
    private static TextBlock CreateText(Property property)
    {
        var text = new TextBlock { Wrapping = TextWrapping.NoWrap, MaxLines = 1 };
        text.Text(() => property.GetText(UIStrings.Of(text)) ?? UIStrings.Of(text).NotSet);
        text.Color(() => !text.IsEffectivelyEnabled ? ThemeColor.InkOff : property.GetText(UIStrings.Of(text)) is null ? ThemeColor.InkFaint : ThemeColor.InkSoft);
        text.Tooltip(() => UIStrings.Of(text).ValueIsReadOnly);
        return text;
    }
}
