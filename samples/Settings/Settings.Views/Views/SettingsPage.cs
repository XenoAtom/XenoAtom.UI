// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Words;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Settings.Views;

/// <summary>The page of a group: its title, its fields, and at the end what somebody has to know and how to save.</summary>
/// <remarks>
/// By itself it shows all settings in the order of the schema. A page that is written by hand overrides <see cref="BuildContent"/>, calls <see cref="Edit"/> for
/// each setting where it belongs, and adds what it wants:
/// <code>
/// sealed class DisplayPage(GroupEditor group) : SettingsPage(group)
/// {
///     protected override Visual BuildContent() => new VStack(
///         new TextBlock(() => $"The light is at {ReadNumber("brightness")} %"),
///         new Form(Edit("scale"), new Group("Light", Edit("brightness")))) { Spacing = 20, HorizontalAlignment = HorizontalAlignment.Stretch };
/// }
/// </code>
/// The app tells of it in <see cref="SettingsViewOptions.Pages"/>.
/// </remarks>
public class SettingsPage : Component
{
    // In units with texts of 100 %. Below, messages scroll with the fields: above Save they would leave no room for them.
    private const double RoomForMessages = 440;

    private readonly SettingFields _fields = new();
    private Structure? _messages;
    private Button? _answer;
    private bool _givesKeyboard;
    private Visual? _before;

    /// <summary>Initializes a new instance of the <see cref="SettingsPage"/> class.</summary>
    /// <param name="group">The group.</param>
    public SettingsPage(GroupEditor group)
    {
        ArgumentNullException.ThrowIfNull(group);
        Group = group;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>Gets the group.</summary>
    public GroupEditor Group { get; }

    /// <summary>Gets the words.</summary>
    protected SettingsWords Words => Group.Words;

    /// <summary>Gives the keyboard to a setting, and brings it into view.</summary>
    /// <param name="setting">The setting. When it is <see langword="null"/>, the first one gets it.</param>
    public void Focus(Setting? setting)
    {
        if ((setting ?? Group.Settings.FirstOrDefault(static setting => setting.CanChange)) is { } target)
        {
            _fields.Focus(target);
        }
    }

    /// <summary>Brings what somebody has to know into view, when it is not always there.</summary>
    internal void ShowMessages() => Application.Current.Dispatcher.Post(() =>
    {
        if (_messages is { Window: not null } messages && !HasRoomForMessages)
        {
            messages.ScrollIntoView();
        }
    });

    /// <summary>Gives the keyboard to the answer of the question. When the question comes with the next frame, the answer gets it then.</summary>
    internal void FocusQuestion()
    {
        if (Window?.FocusedVisual is { } focused && focused != _answer)
        {
            _before = focused;
        }

        _givesKeyboard = _answer?.Focus() != true;
    }

    private void OnAsked(Button answer)
    {
        _answer = answer;
        if (_givesKeyboard)
        {
            Application.Current.Dispatcher.Post(FocusQuestion);
        }
        else
        {
            // The last question can have ended without an answer.
            _before = null;
        }
    }

    private void OnAnswered()
    {
        // The button goes away, and the keyboard would go to the first field of the page.
        _before?.Focus();
        _before = null;
    }

    private bool HasRoomForMessages => Window!.Size.Height >= RoomForMessages * SettingsView.TextScale;

    /// <summary>Creates the field of a setting. Each setting can be on the page once.</summary>
    /// <param name="path">The path of the setting, such as <c>theme</c>.</param>
    /// <returns>The field: a label, the control that fits, the help or what is wrong, and the way back to the default.</returns>
    /// <exception cref="ArgumentException">The group has no such setting.</exception>
    protected Visual Edit(string path) => _fields.Create(Group.Find(path) ?? throw new ArgumentException($"The group {Group.Name} has no setting {path}.", nameof(path)));

    /// <summary>Reads a text or a choice. In a function of a control it follows each change.</summary>
    /// <param name="path">The path of the setting.</param>
    /// <returns>The value that counts now: what somebody has written when it is right, and otherwise what is saved. Something else than a text is <see langword="null"/>.</returns>
    /// <exception cref="ArgumentException">The group has no such setting, or it has several values.</exception>
    protected string? ReadText(string path) => SettingJson.ReadText(ReadJson(path));

    /// <summary>Reads a number. In a function of a control it follows each change.</summary>
    /// <param name="path">The path of the setting.</param>
    /// <returns>The value that counts now, as for <see cref="ReadText"/>. Something else than a number is <see langword="null"/>.</returns>
    /// <exception cref="ArgumentException">The group has no such setting, or it has several values.</exception>
    protected decimal? ReadNumber(string path) => SettingJson.ReadNumber(ReadJson(path));

    /// <summary>Reads on or off. In a function of a control it follows each change.</summary>
    /// <param name="path">The path of the setting.</param>
    /// <returns>The value that counts now, as for <see cref="ReadText"/>. Something else is <see langword="null"/>.</returns>
    /// <exception cref="ArgumentException">The group has no such setting, or it has several values.</exception>
    protected bool? ReadBoolean(string path) => SettingJson.ReadBoolean(ReadJson(path));

    private string ReadJson(string path) => Group.Find(path) is ValueSetting setting ? setting.Current : throw new ArgumentException($"The group {Group.Name} has no setting {path} with one value.", nameof(path));

    /// <summary>Creates what stands below the title. It is called once, when the values are there.</summary>
    /// <returns>The content.</returns>
    protected virtual Visual BuildContent()
    {
        var form = new Form();
        foreach (var setting in Group.Settings)
        {
            form.Add(Edit(setting.Path));
        }

        return form;
    }

    /// <inheritdoc/>
    protected sealed override Visual Build()
    {
        var head = new VStack(
            new TextBlock(() => Words.GetGroupTitle(Group)) { Kind = TextKind.Headline },
            new TextBlock(() => Words.GetGroupHelp(Group)).Color(ThemeColor.InkSoft).IsVisible(() => Words.GetGroupHelp(Group) is not null),
            new TextBlock(() => Group.SavesAtOnce ? Words.CountsAtOnce : Words.CountsAfterSave) { Kind = TextKind.BodySmall }.Color(ThemeColor.InkFaint).IsVisible(() => Group.IsReady)) { Spacing = 4 };
        var content = new If(() => Group.IsReady, BuildContent, () => new TextBlock(() => Group.Notice is null ? Words.Loading : "").Color(ThemeColor.InkFaint)) { KeepsContent = true };
        return new DockLayout()
            .Bottom(new VStack(
                new If(() => HasRoomForMessages && PageMessages.HasAny(Group), () => new PageMessages(Group, Focus, OnAsked, OnAnswered)),
                new If(() => Group.IsReady && !Group.SavesAtOnce, () => new PageBar(Group))) { Spacing = 8, Padding = new InsetsF64(12, 0, 12, 12), HorizontalAlignment = HorizontalAlignment.Stretch })
            .Center(new ScrollViewer(new VStack(head, _messages = new If(() => !HasRoomForMessages && PageMessages.HasAny(Group), () => new PageMessages(Group, Focus, OnAsked, OnAnswered)), content) { Spacing = 20, Padding = new InsetsF64(20, 16), HorizontalAlignment = HorizontalAlignment.Stretch }.MaxWidth(static () => 640 * SettingsView.TextScale)) { VerticalAlignment = VerticalAlignment.Stretch });
    }
}
