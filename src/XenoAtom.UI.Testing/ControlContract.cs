// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace XenoAtom.UI.Testing;

/// <summary>Checks what each control must do, whatever it is for: with keys, for a screen reader, from right to left, without allocations.</summary>
/// <remarks>
/// <code>
/// ControlContract.Verify(static () => new Knob().Name("Gain"));
/// ControlContract.Verify(static probe => new Button("Save").OnClicked(probe.Acted));
/// </code>
/// Each check has an application of its own, with the control between two buttons. See <see cref="ContractCheck"/> for what they look at.
/// </remarks>
public static class ControlContract
{
    /// <summary>Checks a control.</summary>
    /// <param name="create">Creates the control, a new one each time, with a name.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">The control breaks a rule. The message has all of them.</exception>
    public static void Verify(Func<Visual> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        Verify(create, new ContractOptions());
    }

    /// <summary>Checks a control that does something, such as a button.</summary>
    /// <param name="create">Creates the control, a new one each time, and lets it tell the probe when it acts.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">The control breaks a rule. The message has all of them.</exception>
    public static void Verify(Func<ActionProbe, Visual> create) => Verify(create, new ContractOptions());

    /// <summary>Checks a control, with options.</summary>
    /// <param name="create">Creates the control, a new one each time, with a name.</param>
    /// <param name="options">What the checks have to know.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">The control breaks a rule. The message has all of them.</exception>
    public static void Verify(Func<Visual> create, ContractOptions options)
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(options);
        Verify(_ => create(), options, hasProbe: false);
    }

    /// <summary>Checks a control that does something, with options.</summary>
    /// <param name="create">Creates the control, a new one each time, and lets it tell the probe when it acts.</param>
    /// <param name="options">What the checks have to know.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">The control breaks a rule. The message has all of them.</exception>
    public static void Verify(Func<ActionProbe, Visual> create, ContractOptions options)
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(options);
        Verify(create, options, hasProbe: true);
    }

    private static void Verify(Func<ActionProbe, Visual> create, ContractOptions options, bool hasProbe)
    {
        var text = new StringBuilder();
        var checks = new ContractChecks(create, options, hasProbe);
        foreach (var check in Enum.GetValues<ContractCheck>())
        {
            if (!options.Has(check))
            {
                continue;
            }

            try
            {
                checks.Run(check);
            }
            catch (Exception exception)
            {
                var kind = exception is TestFailedException ? "" : $"{exception.GetType().Name}: ";
                text.Append("\n- ").Append(check).Append(": ").Append(kind).Append(exception.Message.ReplaceLineEndings("\n  "));
            }
        }

        if (text.Length > 0)
        {
            throw new TestFailedException($"{checks.Name} does not do what each control must:{text}");
        }
    }
}
