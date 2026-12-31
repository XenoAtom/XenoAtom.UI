// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tasks;

/// <summary>What the user sees of a task, in a message and in a <see cref="TaskList"/>: its name, how far it is, and what they can do.</summary>
internal sealed class TaskPanel : Visual
{
    private readonly BackgroundTask _task;

    public TaskPanel(BackgroundTask task)
    {
        _task = task;
        SetOnlyChild(new VStack(
            new HStack(
                new TextBlock(task.Name) { MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center }.Grow(1),
                new If(() => task.State is BackgroundTaskState.Running or BackgroundTaskState.Canceling, () => new Button(new TextBlock().Text(() => UIStrings.Of(this).Cancel)).Kind(ButtonKind.Quiet).IsEnabled(() => task.State == BackgroundTaskState.Running).Click(task.Cancel)),
                new If(() => task.State is BackgroundTaskState.Failed or BackgroundTaskState.Canceled && task.Window.Application is not null, () => new Button(new TextBlock().Text(() => UIStrings.Of(this).TryAgain)).Kind(ButtonKind.Quiet).Click(task.TryAgain)),
                new If(() => task.State is BackgroundTaskState.Failed or BackgroundTaskState.Canceled or BackgroundTaskState.Done, () => new Button(new Icon(Icons.Close)) { Kind = ButtonKind.Quiet }.Name(() => UIStrings.Of(this).Close).Click(task.Remove)))
            { Spacing = 4, MinHeight = 28 },
            new ProgressBar { Name = task.Name }.Value(() => task.Progress).IsFailed(() => task.State == BackgroundTaskState.Failed).IsVisible(() => task.State is not (BackgroundTaskState.Done or BackgroundTaskState.Canceled)),
            new HStack(
                new TextBlock { Kind = TextKind.Caption, Trimming = TextTrimming.End }.Grow(1).MaxLines(() => task.State == BackgroundTaskState.Failed ? 3 : 1).Text(GetDetail).Color(() => task.State == BackgroundTaskState.Failed ? ThemeColor.Fault : ThemeColor.InkSoft),
                new TextBlock { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, Wrapping = Drawing.Text.TextWrapping.NoWrap }.Shrink(0).Text(() => task.TimeLeft is { } left ? UIStrings.Of(this).GetTimeLeft(left) : "").IsVisible(() => task is { State: BackgroundTaskState.Running, TimeLeft: not null }))
            { Spacing = 12 })
        { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch });
    }

    /// <summary>Gets what is called when it has left the window.</summary>
    public Action? Left { get; init; }

    /// <summary>Gets whether it is one of several in a list.</summary>
    public bool IsItem { get; init; }

    protected override void OnDetached() => Left?.Invoke();

    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = IsItem ? Role.ListItem : Role.Group;
        semantics.Error = _task.State == BackgroundTaskState.Failed ? GetDetail() : null;
    }

    private string GetDetail()
    {
        var strings = UIStrings.Of(this);
        return _task.State switch
        {
            BackgroundTaskState.Canceling => strings.TaskIsStopping,
            BackgroundTaskState.Canceled => strings.TaskIsCanceled,
            BackgroundTaskState.Done => strings.TaskIsDone,
            BackgroundTaskState.Failed => VisibleText.OfLines(_task.Error!.Message),
            _ => _task.Detail ?? "",
        };
    }
}
