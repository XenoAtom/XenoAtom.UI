// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace WindowsSample;

/// <summary>A window that is as large as its content. The user must answer it before its owner goes on.</summary>
internal static class Question
{
    public static Task<bool> AskAsync(Window owner)
    {
        var answer = new TaskCompletionSource<bool>();
        var hasMore = new State<bool>(false);
        var window = new Window("A question") { Owner = owner, IsModal = true, SizeToContent = true };
        window.Content = new Plate(
            new VStack(
                new TextBlock("Close it?").Kind(TextKind.Title),
                new If(() => hasMore.Value, () => new TextBlock("The window grows with its content, and shrinks again.")),
                new HStack(
                    new Button("Yes").Primary().Click(() => Close(true)),
                    new Button("No").Click(() => Close(false)),
                    new Button(new TextBlock(() => hasMore.Value ? "Less" : "More")).Kind(ButtonKind.Quiet).Click(() => hasMore.Value = !hasMore.Value)).Spacing(8)).Spacing(12)).Padding(16);
        window.Closing += _ =>
        {
            answer.TrySetResult(false);
            return default;
        };
        Application.Current.Show(window);
        return answer.Task;

        void Close(bool result)
        {
            window.Close();
            answer.TrySetResult(result);
        }
    }
}
