// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>A small app that works, and a way to each page.</summary>
internal static class OverviewPage
{
    public static Visual Create(Shelf shelf)
    {
        var content = new VStack(CreateRecorder()) { Spacing = 28, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var group in PageList.All.Where(static page => page.Name != "Overview").GroupBy(static page => page.Group))
        {
            var cards = new WrapStack { Spacing = 8, LineSpacing = 8 };
            foreach (var page in group)
            {
                cards.Add(new Button(new HStack(new Icon(page.Icon).Color(ThemeColor.AccentInk), new TextBlock(page.Name)).Spacing(10)).Click(() => shelf.Open(page)).Use(CardButton.Default));
            }

            content.Add(PageView.Section(group.Key, null, cards));
        }

        return content;
    }

    /// <summary>Creates the example at the top: values, a field, buttons, and parts that come and go.</summary>
    private static Visual CreateRecorder()
    {
        var (takes, isRecording, name) = (new BindableList<string>(), new State<bool>(false), new State<string>("Prelude"));
        takes.Add("Prelude 1");
        var last = 1;

        var record = new Button(new HStack(new Icon().Data(() => isRecording.Value ? Icons.Stop : Icons.Record), new TextBlock(() => isRecording.Value ? "Stop" : "Record")).Spacing(6)).Primary();
        record.IsEnabled(() => isRecording.Value || name.Value.Length > 0).Click(() =>
        {
            isRecording.Value = !isRecording.Value;
            if (!isRecording.Value)
            {
                takes.Add($"{name.Value} {++last}");
            }
        });

        return new Plate(new VStack(
            new HStack(
                new TextBlock("Recorder").Kind(TextKind.Title),
                new ZStack().Grow(1),
                new If(() => isRecording.Value, static () => new HStack(new Lamp(), new TextBlock("Records").Color(ThemeColor.SignalInk)).Spacing(8)).Transition(Transition.Fade, Motion.Eighth)).HorizontalAlignment(HorizontalAlignment.Stretch),
            new HStack(
                new TextBox { Name = "Name of the take", Placeholder = "Name of the take", Width = 220 }.Text(name).IsEnabled(() => !isRecording.Value),
                record).Spacing(8),
            new VStack(
                new ForEach<string, string>(takes, static take => take, take => new HStack(
                    new Icon(Icons.Wave).Color(ThemeColor.InkFaint),
                    new TextBlock(() => take.Value),
                    new ZStack().Grow(1),
                    Button.IconOnly(new XenoAtom.UI.Input.Command($"Remove {take.Value}", () => takes.Remove(take.Value)) { Icon = Icons.Trash }).Kind(ButtonKind.Quiet)).Spacing(10).HorizontalAlignment(HorizontalAlignment.Stretch))
                    .Transition(Transition.Fade.And(Transition.Slide(0, -6)), Motion.Eighth).Animate(Motion.Eighth),
                new If(() => takes.Count == 0, static () => new TextBlock("No take yet. Record one").Color(ThemeColor.InkFaint))).HorizontalAlignment(HorizontalAlignment.Stretch))
        {
            Spacing = 14,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        })
        {
            Padding = new InsetsF64(20),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }.Use(FramePlate.Default);
    }
}
