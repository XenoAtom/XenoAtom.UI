// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Editor.Views;

/// <summary>What the user can choose for the view of a text: a button that opens it, close to the text.</summary>
internal static class ViewOptions
{
    private const double Width = 300;

    /// <summary>Makes the button.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="getText">Gets the text.</param>
    public static Button CreateButton(EditorContext context, Func<OpenText?> getText)
    {
        Popup? popup = null;
        var button = new Button(new Icon(Icons.Faders)) { Name = "View", Kind = ButtonKind.Quiet };
        return button.Tooltip("View").Click(() =>
        {
            popup ??= new Popup(CreateFlyout(context, getText)) { Padding = new InsetsF64(16) };
            popup.Open(button);
        });
    }

    private static VStack CreateFlyout(EditorContext context, Func<OpenText?> getText)
    {
        var session = context.Session;
        return new VStack(
            CreateSwitch("Long lines go on below", () => session.Options.WrapsLines, value => session.Options = session.Options with { WrapsLines = value }),
            CreateSwitch("Points for spaces", () => session.Options.ShowsSpaces, value => session.Options = session.Options with { ShowsSpaces = value }),
            CreateSwitch("Numbers of the lines", () => session.Options.ShowsNumbers, value => session.Options = session.Options with { ShowsNumbers = value }),
            CreateSwitch("Offer words while I write", () => session.Options.Completes, value => session.Options = session.Options with { Completes = value }),
            CreateSwitch("Another layout during a build", () => session.Options.FollowsRuns, value => session.Options = session.Options with { FollowsRuns = value }).IsVisible(() => session.Run is not null),
            new Rule(),
            CreateRow("Indent", new SegmentedControl<Indent>(new Computed<Indent>(() => getText()?.Indent ?? default), static indent => new TextBlock(indent.HasTabs ? "Tabs" : $"{indent.Size}") , new Indent(2, false), new Indent(4, false), new Indent(4, true)) { Name = "Indent" }
                .OnChosen(e =>
                {
                    if (getText() is { } text)
                    {
                        text.Indent = e.Value;
                    }
                })))
        { Spacing = 12 }.Width(() => Width * context.TextScale);
    }

    private static EdgeLayout CreateRow(string text, Visual control) => new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
        .Right(control)
        .Center(new TextBlock(text) { VerticalAlignment = VerticalAlignment.Center });

    private static EdgeLayout CreateSwitch(string text, Func<bool> get, Action<bool> set)
    {
        var toggle = new Switch { Name = text };
        toggle.IsOn(new Computed<bool>(get));
        return CreateRow(text, toggle.OnToggled(_ => set(!get())));
    }
}
