// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp;

namespace Videos.Driving;

/// <summary>Something in a window, as a person finds it: by what it is and by its name, and a place in it.</summary>
/// <remarks>It is looked up when it is used, so it can come later than the scenario.</remarks>
internal sealed record Target
{
    private Target()
    {
    }

    /// <summary>Gets the whole window.</summary>
    public static Target Window { get; } = new();

    /// <summary>Gets what to look for, or <see langword="null"/> for the window.</summary>
    public NodeFilter? Filter { get; private init; }

    /// <summary>Gets which one it is when there are several, in the order of the tree. Less than 0 counts from the end.</summary>
    public int Index { get; private init; }

    /// <summary>Gets the place in it: from 0, 0 at the upper left to 1, 1.</summary>
    public (double X, double Y) Place { get; private init; } = (.5, .5);

    /// <summary>Gets how far the place is away from there, in the units of the window.</summary>
    public (double X, double Y) Offset { get; private init; }

    /// <summary>Gets the character before which the place is, in a text.</summary>
    public int? Character { get; private init; }

    /// <summary>Finds a node by its role, such as <c>Button</c>, and by its name.</summary>
    public static Target Of(string role, string? name = null) => new() { Filter = new NodeFilter(role, name) };

    /// <summary>Finds a node by the type of its visual, which also finds a panel.</summary>
    public static Target OfType(string type, string? name = null) => new() { Filter = new NodeFilter(Name: name, Type: type) };

    /// <summary>Finds a node by its text.</summary>
    public static Target OfText(string text) => new() { Filter = new NodeFilter(Text: text) };

    /// <summary>Finds a node by its id.</summary>
    public static Target OfId(string id) => new() { Filter = new NodeFilter(Id: id) };

    /// <summary>Takes another one of several.</summary>
    public Target Nth(int index) => this with { Index = index };

    /// <summary>Takes the last one of several.</summary>
    public Target Last() => Nth(-1);

    /// <summary>Takes a place in it, from 0 to 1.</summary>
    public Target At(double x, double y) => this with { Place = (x, y) };

    /// <summary>Goes away from the place, in units of the window.</summary>
    public Target Plus(double x, double y) => this with { Offset = (Offset.X + x, Offset.Y + y) };

    /// <summary>Takes the place before a character of its text.</summary>
    public Target Before(int character) => this with { Character = character };

    public override string ToString() => Filter is null ? "the window" : string.Join(' ', new[] { Filter.Role, Filter.Type, Filter.Id, Filter.Name ?? Filter.Text }.Where(static part => part is not null)) + (Index > 0 ? $" ({Index + 1})" : Index < 0 ? " (last)" : "");
}
