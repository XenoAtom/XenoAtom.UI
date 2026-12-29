// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Shows a visual while a condition is true, and nothing or another one while it is false.</summary>
/// <example>
/// <code>
/// var isOpen = new State&lt;bool&gt;(false);
/// var details = new If(isOpen, () => new Details(service));
/// var state = new If(() => count.Value > 0, () => "Some", () => "None");
/// </code>
/// </example>
/// <remarks>
/// A visual is made when it is shown for the first time. To hide one that is always there, <see cref="Visual.IsVisible"/> is simpler.
/// </remarks>
public sealed partial class If : Structure
{
    private readonly Func<Visual> _then;
    private readonly Func<Visual>? _otherwise;
    private Visual? _kept;
    private bool? _shown;

    /// <summary>Initializes a new instance of the <see cref="If"/> class.</summary>
    /// <param name="condition">A state, a computed value or another property.</param>
    /// <param name="then">Makes the visual for <see langword="true"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="then"/> is <see langword="null"/>.</exception>
    public If(Source<bool> condition, Func<Visual> then)
    {
        ArgumentNullException.ThrowIfNull(then);
        _then = then;
        Bind.Condition.BindTo(condition);
    }

    /// <summary>Initializes a new instance of the <see cref="If"/> class.</summary>
    /// <param name="condition">A state, a computed value or another property.</param>
    /// <param name="then">Makes the visual for <see langword="true"/>.</param>
    /// <param name="otherwise">Makes the visual for <see langword="false"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="then"/> or <paramref name="otherwise"/> is <see langword="null"/>.</exception>
    public If(Source<bool> condition, Func<Visual> then, Func<Visual> otherwise) : this(condition, then)
    {
        ArgumentNullException.ThrowIfNull(otherwise);
        _otherwise = otherwise;
    }

    /// <summary>Initializes a new instance of the <see cref="If"/> class.</summary>
    /// <param name="condition">The condition. It runs again after a change of something that it has read.</param>
    /// <param name="then">Makes the visual for <see langword="true"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> or <paramref name="then"/> is <see langword="null"/>.</exception>
    public If(Func<bool> condition, Func<Visual> then) : this(new Computed<bool>(condition), then)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="If"/> class.</summary>
    /// <param name="condition">The condition. It runs again after a change of something that it has read.</param>
    /// <param name="then">Makes the visual for <see langword="true"/>.</param>
    /// <param name="otherwise">Makes the visual for <see langword="false"/>.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public If(Func<bool> condition, Func<Visual> then, Func<Visual> otherwise) : this(new Computed<bool>(condition), then, otherwise)
    {
    }

    /// <summary>Gets or sets the condition.</summary>
    [Bindable]
    public partial bool Condition { get; set; }

    /// <summary>
    /// Gets or sets whether a visual stays in memory while it is not shown, with all that the user has done in it. By default it is made again.
    /// </summary>
    [Bindable]
    public partial bool KeepsContent { get; set; }

    internal override void UpdateContent()
    {
        var condition = Condition;
        var keeps = KeepsContent;

        // What the functions read belongs to the visuals, and must not make them again.
        using var untracked = Run.Untracked();
        if (condition != _shown)
        {
            var old = Content;
            var content = _kept ?? (condition ? _then() : _otherwise?.Invoke());
            try
            {
                SetContent(content);
            }
            finally
            {
                // Code of the app that runs when a visual comes or leaves can fail, and then the content is another one nevertheless.
                if (ReferenceEquals(Content, content))
                {
                    (_shown, _kept) = (condition, old);
                }
            }
        }

        if (!keeps)
        {
            _kept = null;
        }
    }
}
