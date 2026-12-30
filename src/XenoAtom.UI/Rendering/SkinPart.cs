// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>
/// How the controls of a library look. The library derives a class from it, with one virtual method for each control, as <see cref="Skin"/> has them for the
/// controls of the framework.
/// </summary>
/// <remarks>
/// <code>
/// public class AudioSkin : SkinPart
/// {
///     public static AudioSkin Default { get; } = new();
///
///     public virtual ControlRenderer&lt;Knob&gt; GetKnob(Knob knob) => PlainKnob.Default;
/// }
///
/// public class Knob : Control
/// {
///     protected override ControlRenderer GetRenderer(Skin skin) => skin.Part(AudioSkin.Default).GetKnob(this);
/// }
///
/// app.Use(new DraftSkin { Parts = [new DraftAudioSkin()] });
/// </code>
/// A skin that does not know the library shows its controls with the <c>Default</c> that they name.
/// </remarks>
public abstract class SkinPart
{
    /// <summary>Initializes a new instance of the <see cref="SkinPart"/> class.</summary>
    protected SkinPart()
    {
    }
}
