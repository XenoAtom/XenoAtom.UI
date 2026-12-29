// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What a text is for. The theme gives each kind a size, a weight and one of the two voices of the font.</summary>
public enum TextKind
{
    /// <summary>What the visual around gives, such as <see cref="Label"/> on a button. Elsewhere it is <see cref="Body"/>.</summary>
    Inherited,

    /// <summary>The one large title of a page.</summary>
    Display,

    /// <summary>The title of a page in settings, or of a large dialog.</summary>
    Headline,

    /// <summary>The title of a dialog.</summary>
    Title,

    /// <summary>The title of a plate.</summary>
    Heading,

    /// <summary>The name of a thing above its details.</summary>
    Subheading,

    /// <summary>Text to read, such as help.</summary>
    BodyLarge,

    /// <summary>The text of the interface.</summary>
    Body,

    /// <summary>The second line of a row, or a help text below a field.</summary>
    BodySmall,

    /// <summary>The text on a key.</summary>
    Label,

    /// <summary>The text on the key of the main action.</summary>
    LabelStrong,

    /// <summary>The status bar, times, small numbers.</summary>
    Caption,

    /// <summary>An engraved label: the name of a group or of a column.</summary>
    Overline,

    /// <summary>Code, paths, names in a log.</summary>
    Code,

    /// <summary>A value in a table or in a field. All digits have one width.</summary>
    Numeric,

    /// <summary>The number that a plate is about.</summary>
    Readout,
}
