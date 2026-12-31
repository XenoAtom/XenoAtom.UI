// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A visual that an app makes from others. Derive from it to give a part of a window a name and properties of its own.</summary>
/// <example>
/// <code>
/// public sealed partial class ServiceRow : Component
/// {
///     [Bindable]
///     public partial string? Title { get; set; }
///
///     protected override Visual Build() => new HStack(
///         new TextBlock(() => Title),
///         new Button("Stop")).Spacing(8);
/// }
/// </code>
/// </example>
/// <remarks>
/// For something that draws itself, derive from <see cref="Visual"/> or <see cref="Control"/>.
/// </remarks>
public abstract class Component : Structure
{
    private bool _isBuilt;

    // The exception that this component shows, or has to show before the end of the frame.
    private Exception? _error;
    private bool _showsError;

    /// <summary>Initializes a new instance of the <see cref="Component"/> class.</summary>
    protected Component()
    {
    }

    /// <summary>Makes the content. It runs once, when the component comes into a window for the first time.</summary>
    /// <returns>The content.</returns>
    /// <remarks>
    /// The properties of the component are set then. A property that it reads here does not count when it changes later. Read it in a function, as in
    /// <c>new TextBlock(() => Title)</c>, or bind to it.
    /// </remarks>
    protected abstract Visual Build();

    /// <summary>Makes what this component shows after its code, or the code of something in it, has thrown an exception.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The visual. By default a plate with the message and a button that calls <see cref="BuildAgain"/>.</returns>
    /// <remarks>
    /// This is for exceptions while something is built, measured, arranged or drawn. One of a handler goes to <see cref="Application.Failed"/>. When what
    /// this method returns fails too, the component around this one shows it.
    /// </remarks>
    protected virtual Visual OnError(Exception exception) => new FailedPart(this, exception);

    /// <summary>Drops the content and calls <see cref="Build"/> once more, such as after an error.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    protected internal void BuildAgain()
    {
        VerifyAccess();
        (_isBuilt, _error, _showsError) = (false, null, false);
        InvalidateContent();
    }

    /// <summary>Shows an exception instead of the content.</summary>
    /// <returns><see langword="false"/> when this component shows one already, so that somebody else has to.</returns>
    internal bool TryFail(Exception exception)
    {
        if (_showsError)
        {
            return false;
        }

        if (_error is null)
        {
            // What fails after the first one in this frame often fails because of it.
            _error = exception;
            SystemWindow!.Application!.ReportPart(exception, ToString());
            InvalidateContent();
        }

        return true;
    }

    internal sealed override void UpdateContent()
    {
        if (_error is { } error && !_showsError)
        {
            using var unread = Run.Untracked();
            _showsError = true;
            SetContent(OnError(error) ?? throw new InvalidOperationException($"{GetType()}.{nameof(OnError)} has returned nothing."));
            _isBuilt = true;
            return;
        }

        if (_isBuilt)
        {
            return;
        }

        using var untracked = Run.Untracked();
        var content = Build() ?? throw new InvalidOperationException($"{GetType()}.{nameof(Build)} has returned nothing.");
        try
        {
            SetContent(content);
        }
        finally
        {
            // Code of the app that runs when a visual comes into the window can fail, and then the content is there nevertheless.
            _isBuilt = ReferenceEquals(Content, content);
        }
    }
}
