// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Editor.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Editor.Views;

/// <summary>What the last build or test has written, while it runs.</summary>
internal sealed class OutputPane(EditorContext context) : Component
{
    /// <summary>Gets the log of the open folder, or <see langword="null"/> without one.</summary>
    public LogView? Log { get; private set; }

    /// <summary>Gets a sentence about a run.</summary>
    /// <param name="run">The run.</param>
    public static string GetState(DotNetRun run)
    {
        var (word, time) = (run.Kind == RunKind.Test ? "Tests" : "Build", run.Duration.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture));
        return run.State switch
        {
            RunState.Running => run.Kind == RunKind.Test ? "Testing…" : "Building…",
            RunState.Stopped => $"{word} stopped",
            RunState.Failed when run is { Kind: RunKind.Test, Tests.Failed: > 0 and var failed } => $"{EditorContext.GetCount(failed, "test", "tests")} of {EditorContext.GetCount(failed + run.Tests.Passed, "test", "tests")} failed",
            RunState.Failed => $"{word} failed",
            RunState.Succeeded when run is { Kind: RunKind.Test, Tests.Passed: > 0 and var passed } => $"{EditorContext.GetCount(passed, "test", "tests")} passed in {time} s",
            RunState.Succeeded => $"{word} ready in {time} s",
            _ => "",
        };
    }

    /// <inheritdoc/>
    protected override Visual Build() => new ComputedVisual(() =>
    {
        Log = null;
        if (context.Session.Run is not { } run)
        {
            return null;
        }

        return Log = new LogView(run.Output)
        {
            Name = "Output",
            ShowsTime = false,
            Wrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EmptyContent = () => new TextBlock(() => run.Target is { } target ? VisibleText.Of($"A build of {target} writes here") : "This folder has no .NET project") { Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap, Margin = new InsetsF64(12, 8) },
        };
    }) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
}
