// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Testing;

/// <summary>What <see cref="ControlContract"/> has to know about a control.</summary>
public sealed record ContractOptions
{
    private ImmutableDictionary<ContractCheck, string> Skipped { get; init; } = ImmutableDictionary<ContractCheck, string>.Empty;

    /// <summary>
    /// Gets what gives the control another value, or <see langword="null"/>. It is called several times, and has to change something each time without
    /// allocating anything itself. <see cref="ContractCheck.Allocations"/> uses it.
    /// </summary>
    public Action<Visual>? Change { get; init; }

    /// <summary>
    /// Gets whether the Tab key writes in the control, as in an editor for code. Then Esc and Tab have to come out of it, and its <see cref="Accessibility.Semantics.Help"/> has to say so.
    /// </summary>
    public bool WritesTab { get; init; }

    /// <summary>Gets how the application of each check runs.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public TestOptions Application
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = new();

    /// <summary>Leaves out a check that makes no sense for the control.</summary>
    /// <param name="check">The check.</param>
    /// <param name="reason">Why it makes no sense. Somebody will want to know.</param>
    /// <returns>The options without this check.</returns>
    /// <exception cref="ArgumentException"><paramref name="reason"/> is <see langword="null"/>, empty or only white space.</exception>
    public ContractOptions Skip(ContractCheck check, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return this with { Skipped = Skipped.SetItem(check, reason) };
    }

    internal bool Has(ContractCheck check) => !Skipped.ContainsKey(check);
}
