// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Tasks;

namespace XenoAtom.UI.Controls;

/// <summary>Shows the work of the app that takes long, each <see cref="BackgroundTask"/> with how far it is and a button that cancels it.</summary>
/// <remarks>
/// <code>
/// new ScrollViewer(new TaskList())
/// </code>
/// While one is in a window, the tasks show no messages in the corner of theirs. What has ended stays until the user takes it out.
/// </remarks>
public sealed partial class TaskList : Visual
{
    private TaskBoard? _board;

    /// <summary>Initializes a new instance of the <see cref="TaskList"/> class.</summary>
    public TaskList()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        SetOnlyChild(new ForEach<BackgroundTask, BackgroundTask>(
            () => SystemWindow?.Application is { } application ? TaskBoard.Get(application).All : [],
            static task => task,
            static task => new TaskPanel(task.Value) { IsItem = true }.Name(task.Value.Name),
            new VStack { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch }));
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        _board = TaskBoard.Get(SystemWindow!.Application!);
        _board.ChangeLists(1);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _board?.ChangeLists(-1);
        _board = null;
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.List;
}
