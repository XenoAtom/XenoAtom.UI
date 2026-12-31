// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows keys as a user finds them on the keyboard: <c>Ctrl</c> <c>K</c>, and <c>⌘</c> <c>K</c> on a Mac.</summary>
/// <remarks>
/// <code>
/// new KeyCap(KeyGesture.Primary(Key.K));
/// new KeyCap(KeyGesture.Primary(Key.K).Then(new(Key.S)));
/// </code>
/// </remarks>
public sealed class KeyCap : Control
{
    /// <summary>Initializes a new instance of the <see cref="KeyCap"/> class.</summary>
    /// <param name="keys">The keys. Without any there is nothing to see.</param>
    public KeyCap(KeySequence keys) => Keys = keys;

    /// <summary>Gets the keys.</summary>
    public KeySequence Keys { get; }

    /// <summary>Gets the texts of the caps in their order, while the control is in a window. A renderer gives them their places and draws them.</summary>
    public ReadOnlySpan<Visual> Parts => Children;

    /// <summary>Gets the one of the <see cref="Parts"/> that is no cap, but the word between the two halves of a sequence, or <see langword="null"/>.</summary>
    public Visual? ThenPart { get; private set; }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetKeyCap(this);
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        if (Children.Length > 0 || Keys.IsEmpty)
        {
            return;
        }

        // The user of another system has other keys, and often another number of them.
        var style = SystemWindow!.Application!.KeyboardStyle;
        AddCaps(Keys.First, style);
        if (Keys.Second is { } second)
        {
            AddChild(ThenPart = new TextBlock().Text(() => UIStrings.Of(this).ThenKey));
            AddCaps(second, style);
        }
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        // The next window can belong to another app.
        while (Children is [.., var last])
        {
            RemoveChild(last);
        }

        ThenPart = null;
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        // A reader says one text, and not each cap for itself.
        semantics.Role = Role.Text;
        semantics.Name = SystemWindow?.Application is { } application ? Keys.ToString(application.KeyboardStyle, UIStrings.Of(this)) : null;
    }

    private void AddCaps(KeyGesture gesture, KeyboardStyle style)
    {
        var names = gesture.GetNames(style);
        foreach (var name in names)
        {
            // A sign or a letter has no name in another language.
            AddChild(name.Length > 1 ? new TextBlock().Text(() => UIStrings.Of(this).GetKeyName(name)) : new TextBlock(name));
        }
    }
}
