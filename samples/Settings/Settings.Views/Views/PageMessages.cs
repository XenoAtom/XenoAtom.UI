// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Looks;
using Settings.Model;
using Settings.Words;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Settings.Views;

/// <summary>What somebody has to know about a page: what is wrong and what can be done, and the question whether new values work.</summary>
internal sealed class PageMessages(GroupEditor group, Action<Setting> focus, Action<Button> asked, Action answered) : Component
{
    private SettingsWords Words => group.Words;

    protected override Visual Build() => new VStack(
        new If(() => group.Progress == SaveProgress.NeedsConfirmation, CreateQuestion),
        new ComputedVisual(() => group.Notice is { } notice ? CreateNotice(notice) : null),
        new If(() => group.State?.Notice is not null, () => CreateMessage(MessagePlate.Caution, Icons.Info, ThemeColor.CautionInk, new TextBlock(() => group.State?.Notice)))) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>Gets whether there is something to say now.</summary>
    internal static bool HasAny(GroupEditor group) => group.Progress == SaveProgress.NeedsConfirmation || group.Notice is not null || group.State?.Notice is not null;

    internal static Button CreateKey(Func<string> text, Action execute) => new Button(new TextBlock().Text(text)).Click(execute);

    private static Plate CreateMessage(MessagePlate look, IconData icon, ThemeColor color, Visual text, params ReadOnlySpan<Visual> actions)
    {
        // In a narrow window the actions go below the text.
        var keys = new WrapStack(actions) { Spacing = 4 };
        var row = new WrapStack(new HStack(new Icon(icon) { VerticalAlignment = VerticalAlignment.Top, Margin = new InsetsF64(0, 1, 0, 0) }.Color(color), text.Grow(1)) { Spacing = 8, MinWidth = 220, VerticalAlignment = VerticalAlignment.Center }.Grow(1), keys) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
        return new Plate(row) { Padding = new InsetsF64(12, 6, 6, 6), VerticalAlignment = VerticalAlignment.Top }.Use(look);
    }

    private Plate CreateNotice(GroupNotice notice)
    {
        var words = Words;
        var retry = CreateKey(() => Words.TryAgain, () => _ = group.RetryAsync());
        return notice.Kind switch
        {
            GroupNoticeKind.CheckValues => CreateMessage(MessagePlate.Fault, Icons.Warning, ThemeColor.FaultInk, CreateErrors()),
            GroupNoticeKind.Conflict => CreateMessage(MessagePlate.Caution, Icons.Users, ThemeColor.CautionInk, new TextBlock(words.ConflictText),
                CreateKey(() => Words.TakeTheirs, group.TakeTheirs).IsEnabled(() => !group.IsSaving), CreateKey(() => Words.KeepMine, () => _ = group.KeepMineAsync()).IsEnabled(() => !group.IsSaving)),
            GroupNoticeKind.Undone => CreateMessage(MessagePlate.Caution, Icons.Undo, ThemeColor.CautionInk, CreateText(words.SaveUndone), retry),
            GroupNoticeKind.Lost => CreateMessage(MessagePlate.Fault, Icons.Plug, ThemeColor.FaultInk, new TextBlock(words.SaveLost), retry),
            GroupNoticeKind.Unreachable => CreateMessage(MessagePlate.Fault, Icons.Plug, ThemeColor.FaultInk, CreateText(words.SourceIsAway), retry),
            _ => CreateMessage(MessagePlate.Fault, Icons.Warning, ThemeColor.FaultInk, CreateText(words.SaveFailed), retry),
        };

        TextBlock CreateText(string text) => new(notice.Reason is { } reason ? words.GetReason(text, reason) : text);
    }

    /// <summary>Leads to each value that is wrong. A value that somebody has corrected goes away.</summary>
    private VStack CreateErrors() => new(
        new TextBlock(() => Words.GetErrorCount(group.GetErrors().Count())),
        new ForEach<Setting, Setting>(() => [.. group.GetErrors()], static setting => setting, setting =>
            new Link(null).Text(() => $"{GetName(setting.Value)}: {setting.Value.Error}").OnClicked(_ => focus(setting.Value)), new VStack { Spacing = 2 })) { Spacing = 4 };

    private string GetName(Setting setting)
    {
        var title = Words.GetTitle(setting);
        return SettingPath.GetParent(setting.Path) is { Length: > 0 } parent ? $"{SettingPath.Split(parent)[^1]} · {title}" : title;
    }

    private Plate CreateQuestion()
    {
        var keep = CreateKey(() => Words.KeepSettings, () =>
        {
            _ = group.ConfirmAsync();
            if (!group.IsAnswerRejected)
            {
                answered();
            }
        }).Kind(ButtonKind.Primary);
        asked(keep);
        return CreateMessage(MessagePlate.Signal, Icons.Timer, ThemeColor.SignalInk,
            new VStack(new TextBlock(() => Words.TrialQuestion), new TextBlock(() => group.IsAnswerRejected ? $"{Words.LookFirst} {Words.GetTimeLeft(group.SecondsLeft)}" : Words.GetTimeLeft(group.SecondsLeft)) { Kind = TextKind.BodySmall }.Color(ThemeColor.InkSoft)),
            keep);
    }
}

/// <summary>Whether a page is saved, and the buttons for it. It never scrolls away.</summary>
internal sealed class PageBar(GroupEditor group) : Component
{
    private SettingsWords Words => group.Words;

    protected override Visual Build() => new HStack(
        new If(() => group.Progress == SaveProgress.Working, () => new Spinner()),
        new TextBlock(() => group.Progress switch
        {
            SaveProgress.Working => Words.Saving,
            _ => group.IsChanged ? Words.NotSaved : "",
        }) { VerticalAlignment = VerticalAlignment.Center }.Color(ThemeColor.InkSoft).Grow(1),
        PageMessages.CreateKey(() => Words.Discard, group.Discard).Kind(ButtonKind.Quiet).IsEnabled(() => group.IsChanged && !group.IsSaving),
        PageMessages.CreateKey(() => Words.Save, () => _ = group.SaveAsync()).IsEnabled(() => group.IsChanged && !group.IsSaving)
            .Kind(() => group.Progress == SaveProgress.NeedsConfirmation ? ButtonKind.Normal : ButtonKind.Primary)) { Spacing = 8, Padding = new InsetsF64(8, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
}
