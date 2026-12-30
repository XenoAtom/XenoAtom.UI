// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Settings.Model;
using XenoAtom.UI;

namespace Settings.Words;

/// <summary>All words of the settings app, in English. Another language overrides them, see <see cref="HebrewWords"/>.</summary>
public class SettingsWords : UIStrings
{
    /// <summary>Gets the English words.</summary>
    public static new SettingsWords English { get; } = new();

    /// <summary>Gets the direction in which the language is written.</summary>
    public virtual FlowDirection Direction => FlowDirection.LeftToRight;

    public virtual string AppTitle => "Settings";

    public virtual string FindSetting => "Find a setting";

    public virtual string GetNothingFound(string text) => $"No setting has “{text}” in its name or its help";

    /// <summary>Says what a search has found, to somebody who does not see the list. Enter opens the first one.</summary>
    public virtual string GetFound(int count, string first) => count == 1 ? $"One setting found: {first}" : $"{count} settings found, the first one: {first}";

    public virtual string AllPages => "All pages";

    public virtual string NotSaved => "Not saved yet";

    public virtual string Loading => "The settings are on their way";

    public virtual string CountsAtOnce => "Changes count at once";

    public virtual string CountsAfterSave => "Changes count after Save";

    public virtual string Saving => "Saving";

    public virtual string SavedTitle => "The settings are saved";

    // Values

    public virtual string NotSet => "Not set";

    public virtual string On => "On";

    public virtual string Off => "Off";

    public virtual string BringDefaultBack => "Bring the default back";

    public virtual string IsFixed => "Set at the start of the system. It cannot be changed here.";

    public virtual string IsUnknown => "This version cannot change it";

    public virtual string Add => "Add";

    public virtual string Remove => "Remove";

    public virtual string MoveUp => "Move up";

    public virtual string MoveDown => "Move down";

    public virtual string GetRowName(string title, int number) => $"{title} {number}";

    public virtual string NoEntries => "Nothing here yet";

    public virtual string GetNewEntryTitle(string title) => $"Add to {title}";

    public virtual string EntryKey => "Name";

    public virtual string PasswordIsSet => "There is a password";

    public virtual string PasswordIsNotSet => "No password";

    public virtual string ForgetPassword => "Remove the password";

    public virtual string PasswordGoesAway => "The password goes away with the next save";

    public virtual string PasswordIsLost => "The present password belongs to the old values. Write one again.";

    public virtual string GetTheirValue(string value) => $"It was changed elsewhere to: {value}";

    // Errors

    public virtual string ValueIsMissing => "A value is missing.";

    public virtual string KeyExists => "This one is there already.";

    public virtual string GetTooShort(int length) => $"Use {length} characters or more.";

    public virtual string GetTooLong(int length) => $"Use {length} characters or fewer.";

    public virtual string GetFormatError(TextFormat format) => format switch
    {
        TextFormat.IPAddress => "Use an address such as 192.168.1.1 or fd00::1.",
        TextFormat.IPv4Address => "Use an address such as 192.168.1.1.",
        TextFormat.IPv4Prefix => "Use an address with the length of its network, such as 192.168.1.50/24.",
        TextFormat.HostAndPort => "Use a name or an address, such as time.example.com or 10.0.2.2:1123.",
        TextFormat.HardwareAddress => "Use an address such as 52:54:00:12:34:56.",
        TextFormat.MachineName => "Use up to 63 letters from a to z, digits and hyphens. A hyphen cannot be the first or the last.",
        TextFormat.TimeZone => "Use a name such as Europe/Paris.",
        _ => InvalidValue,
    };

    // Notices

    public virtual string GetErrorCount(int count) => count == 1 ? "Nothing is saved: one value is wrong" : $"Nothing is saved: {count} values are wrong";

    public virtual string ConflictText => "Somebody else has changed the same settings";

    public virtual string KeepMine => "Save mine";

    public virtual string TakeTheirs => "Take theirs";

    public virtual string SaveFailed => "Nothing is saved";

    public virtual string SaveLost => "The connection was lost. Nobody knows yet whether the settings are saved.";

    public virtual string SaveUndone => "The old settings are back";

    public virtual string SourceIsAway => "The settings cannot be read";

    public virtual string SourceChangesTooOften => "The settings change too often now.";

    public virtual string CannotUndo => "It cannot be undone, because the setting was changed again elsewhere.";

    public virtual string PasswordIsForgotten => "The password is forgotten by now. Write it again.";

    /// <summary>Joins what has happened and the reason that the source gives.</summary>
    public virtual string GetReason(string text, string reason) => $"{text}: {reason}";

    public virtual string TrialQuestion => "Do the new settings work?";

    public virtual string GetTimeLeft(int seconds) => $"The old ones come back in {seconds} seconds";

    public virtual string LookFirst => "Look at the question for a second, and then answer.";

    public virtual string KeepSettings => "Keep them";

    // Closing

    public virtual string CloseQuestion => "Save the changes before you close?";

    public virtual string SomethingIsNotSaved => "Some settings are not saved";

    // Names of settings

    /// <summary>Gets the title of a group.</summary>
    public string GetGroupTitle(GroupEditor group)
        => FindTitle(group.Name, "") ?? group.Schema?.Title ?? MakeTitle(group.Name[(group.Name.LastIndexOf('.') + 1)..]);

    /// <summary>Gets what a group is for.</summary>
    public string? GetGroupHelp(GroupEditor group) => FindHelp(group.Name, "") ?? group.Schema?.Description;

    /// <summary>Gets the title of a setting.</summary>
    public string GetTitle(Setting setting) => setting is EntrySetting entry ? entry.Key : FindTitle(setting.Group.Name, setting.Node.Pattern) ?? setting.Node.Title ?? MakeTitle(setting.Node.Name);

    /// <summary>Gets what a setting is for.</summary>
    public string? GetHelp(Setting setting) => FindHelp(setting.Group.Name, setting.Node.Pattern) ?? setting.Node.Description;

    /// <summary>Gets the title of a choice.</summary>
    public string GetChoice(Setting setting, SettingChoice choice) => FindTitle(setting.Group.Name, $"{setting.Node.Pattern}={choice.Name}") ?? MakeTitle(choice.Name);

    /// <summary>Gets what a choice means.</summary>
    public string? GetChoiceHelp(Setting setting, SettingChoice choice) => FindHelp(setting.Group.Name, $"{setting.Node.Pattern}={choice.Name}") ?? choice.Description;

    /// <summary>Gets what stands behind a number, or <see langword="null"/>.</summary>
    public virtual string? GetUnit(Setting setting) => setting.Node.Unit;

    /// <summary>Gets the title of what several groups belong to.</summary>
    public virtual string GetSection(string section) => section;

    /// <summary>Writes a value of a setting for a person.</summary>
    public string Describe(Setting setting, string json) => setting.Node.Shape switch
    {
        _ when json == SettingJson.Null => NotSet,
        SettingShape.Boolean => json == "true" ? On : Off,
        SettingShape.Text => SettingJson.ReadText(json)!,
        SettingShape.Integer or SettingShape.Number => $"{SettingJson.ReadNumber(json)}{(GetUnit(setting) is { } unit ? $" {unit}" : "")}",
        SettingShape.Choice => setting.Node.Choices.FirstOrDefault(choice => choice.Name == SettingJson.ReadText(json)) is { } choice ? GetChoice(setting, choice) : json,
        SettingShape.List => string.Join(", ", SettingJson.ReadList(json).Select(static item => SettingJson.ReadText(item) ?? item)),
        _ => json,
    };

    /// <summary>Gets another title than the one of the schema, or <see langword="null"/>.</summary>
    /// <param name="group">The name of the group.</param>
    /// <param name="pattern">The pattern of the setting, also with <c>=</c> and the name of a choice, or an empty text for the group.</param>
    protected virtual string? FindTitle(string group, string pattern) => null;

    /// <summary>Gets another help than the one of the schema, or <see langword="null"/>.</summary>
    /// <param name="group">The name of the group.</param>
    /// <param name="pattern">As in <see cref="FindTitle"/>.</param>
    protected virtual string? FindHelp(string group, string pattern) => null;

    /// <summary>Makes a title of a name in code: <c>nameServers</c> becomes "Name servers".</summary>
    internal static string MakeTitle(string name)
    {
        var text = new System.Text.StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            var isStart = char.IsUpper(name[i]) && i > 0 && (char.IsLower(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1])));
            if (isStart)
            {
                text.Append(' ');
            }

            var isAcronym = char.IsUpper(name[i]) && ((i + 1 < name.Length && char.IsUpper(name[i + 1])) || (i > 0 && char.IsUpper(name[i - 1]) && !isStart));
            text.Append(text.Length == 0 ? char.ToUpper(name[i], CultureInfo.InvariantCulture) : isAcronym ? name[i] : char.ToLower(name[i], CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }
}
