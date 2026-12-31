// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>Says which link of a text somebody has pressed. A handler that sets <see cref="RoutedEventArgs.IsHandled"/> does what the link is for. Otherwise the link opens its address.</summary>
/// <param name="address">Where the link leads.</param>
/// <param name="text">The text of the link.</param>
public sealed class LinkOpeningEventArgs(Uri address, string text) : RoutedEventArgs
{
    /// <summary>Gets where the link leads. It can be relative, such as <c>#a-heading</c> or <c>other.md</c>.</summary>
    public Uri Address { get; } = address;

    /// <summary>Gets the text of the link.</summary>
    public string Text { get; } = text;
}
