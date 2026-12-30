// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Work that takes some seconds, and can be canceled.</summary>
internal static class TaskListSample
{
    public static Visual Create()
    {
        var button = new Button("Copy 40 takes");
        button.Click(() => BackgroundTask.Start(button, "Copy 40 takes", async task =>
        {
            for (var i = 1; i <= 40; i++)
            {
                task.Report(i - 1, 40, $"Take {i}.wav");
                await Task.Delay(150, task.CancellationToken);
            }
        }));
        return new VStack(button, new TaskList()).Spacing(12);
    }
}
