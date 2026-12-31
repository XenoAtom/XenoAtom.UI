// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>A property of a visual with its value, and whether a tool can change it. <see cref="VisualDetails.Properties"/> has all of them.</summary>
/// <param name="Name">The name.</param>
/// <param name="Type">The name of the type as in C#, such as <c>double</c>.</param>
/// <param name="Value">The value as text, or <see langword="null"/> when it is <see langword="null"/>.</param>
/// <param name="CanSet">
/// Whether <see cref="AppInspector.SetProperty"/> can set it: it has a public setter, a text can become a value of its type, and it does not follow a function
/// or another value that can only be read.
/// </param>
/// <param name="IsBound">Whether it follows another value.</param>
public readonly record struct PropertyDetails(string Name, string Type, string? Value, bool CanSet, bool IsBound)
{
    /// <summary>
    /// Gets whether <see cref="AppInspector.OverrideProperty"/> can give it another value. It can for a property that follows a function, and
    /// <see cref="CanSet"/> is <see langword="false"/> there.
    /// </summary>
    public bool CanOverride { get; init; }

    /// <summary>Gets whether it has the value of an override. <see cref="AppInspector.ResetProperty"/> ends it.</summary>
    public bool IsOverridden { get; init; }

    /// <summary>Gets whether it follows a secret, such as the text of a password box. Then its value is not told.</summary>
    public bool IsSecret { get; init; }

    /// <summary>Gets what the function that the property follows has thrown, or <see langword="null"/>. Then there is no value.</summary>
    public string? Error { get; init; }

    /// <summary>
    /// Gets the value in the declaration of the property as text. It is <see langword="null"/> for the value <see langword="null"/>, and when it is not known,
    /// which <see cref="IsDefault"/> tells.
    /// </summary>
    public string? Default { get; init; }

    /// <summary>
    /// Gets whether it has the value of its declaration, or <see langword="null"/> when that is not known. A control can have set another one itself, in its
    /// constructor.
    /// </summary>
    public bool? IsDefault { get; init; }

    /// <summary>Gets the texts of all values, when there are only a few, such as the names of an enum. Otherwise it is <see langword="null"/>.</summary>
    public IReadOnlyList<string>? Choices { get; init; }

    /// <summary>Gets where the value comes from, or <see langword="null"/> for a value of its own.</summary>
    public ValueSource? Origin { get; init; }
}
