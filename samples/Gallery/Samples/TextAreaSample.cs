// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Samples;

/// <summary>A task with a description that grows, and what the team says about it. Enter sends.</summary>
internal static class TextAreaSample
{
    private const int Longest = 280;

    public static Visual Create()
    {
        var comments = new BindableList<Comment>
        {
            new("Noor", ThemeColor.Chart2, "The old dialog asks for the name twice.\nCan both be one step?"),
            new("Jonas", ThemeColor.Chart4, "Yes. The second question is only there for a folder that exists already."),
        };
        var description = new TextArea { MaxLength = Longest, Text = "Export asks where the file goes, and remembers it.\n\nDone when:\n- the last folder is there again after a restart\n- a file that exists is never lost" };
        description.Validate(static text => string.IsNullOrWhiteSpace(text) ? "Say in a sentence what has to change." : null);

        var message = new TextArea { Name = "Comment", Placeholder = "Write a comment, and send it with Enter", MinRows = 1, MaxRows = 5, EnterCommits = true, HorizontalAlignment = HorizontalAlignment.Stretch };
        message.Submitted += (_, _) =>
        {
            if (message.Text.Trim() is { Length: > 0 } text)
            {
                comments.Add(new Comment("You", ThemeColor.Accent, text));
                message.Text = "";
            }
        };
        return new VStack(
            new Form(
                new Field("Title", new TextBox { Text = "One step for the export" }) { IsRequired = true },
                new Field("Description", description) { IsRequired = true }.Help(() => $"{description.Text.Length} of {Longest}")),
            new Rule(),
            new ForEach<Comment, Comment>(comments, static comment => comment, static comment => Show(comment.Value), new VStack { Spacing = 12 }),
            message) { Spacing = 14, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static HStack Show(Comment comment) => new(
        new Icon(Icons.User) { VerticalAlignment = VerticalAlignment.Top }.Color(comment.Color),
        new VStack(
            new TextBlock(comment.Author) { Kind = TextKind.LabelStrong },
            new Paragraph(comment.Text)) { Spacing = 2 }.Grow(1).Shrink(1)) { Spacing = 10, VerticalAlignment = VerticalAlignment.Top };

    private sealed record Comment(string Author, ThemeColor Color, string Text);
}
