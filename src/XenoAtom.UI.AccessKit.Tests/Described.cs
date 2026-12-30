// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.AccessKit.Tests;

/// <summary>A visual that says what a test wants, for controls that are not there yet.</summary>
internal sealed class Described : Panel
{
    private readonly Description _describe;

    public Described(Description describe, params ReadOnlySpan<Visual> children)
    {
        _describe = describe;
        foreach (var child in children)
        {
            Add(child);
        }
    }

    public delegate void Description(ref Semantics semantics);

    public Action<SemanticRequest>? Acted { get; init; }

    protected internal override void Describe(ref Semantics semantics) => _describe(ref semantics);

    protected internal override bool OnAction(in SemanticRequest request)
    {
        Acted?.Invoke(request);
        return true;
    }
}
