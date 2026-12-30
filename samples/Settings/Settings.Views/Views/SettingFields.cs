// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using Settings.Model;
using Settings.Words;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Settings.Views;

/// <summary>Makes the field of a setting: the control that fits to what the schema says, its label, what helps, what is wrong, and the way back to the default.</summary>
internal sealed class SettingFields
{
    // Which visual shows a setting. That of a row or an entry that is gone goes with it.
    private readonly ConditionalWeakTable<Setting, Visual> _fields = [];

    // A row that is not there yet, because its list has just got it. It gets the keyboard when it comes.
    private Setting? _next;

    // With more choices, or with what each one means, a row of segments gets too wide.
    private const int MaxSegments = 3;
    private const int MaxRadioButtons = 5;

    // In units with texts of 100 %. In a window with less, the words of segments would break.
    private const double RoomForSegments = 400;

    /// <summary>Creates the field of a setting.</summary>
    /// <param name="setting">The setting.</param>
    /// <returns>The field, or a group for a setting with entries.</returns>
    public Visual Create(Setting setting)
    {
        Visual visual = setting switch
        {
            DictionarySetting entries => CreateEntries(entries),
            ListSetting list => CreateField(list, CreateList(list), CreateReset(list)),
            SecretSetting secret => CreateField(secret, CreatePassword(secret), CreateForget(secret)),
            ValueSetting value => CreateField(value, CreateControl(value), CreateReset(value)),
            _ => throw new ArgumentException($"There is no field for {setting}.", nameof(setting)),
        };
        Register(setting, visual);
        return visual;
    }

    /// <summary>Gives the keyboard to a setting, and brings it into view.</summary>
    /// <param name="setting">The setting.</param>
    public void Focus(Setting setting)
    {
        if (setting is DictionarySetting { Entries: [var first, ..] })
        {
            // The first button of all would be the one that removes this entry.
            setting = first;
        }

        if (_fields.TryGetValue(setting, out var visual) && visual.Window is not null)
        {
            visual.FocusFirst();
        }
        else
        {
            _next = setting;
        }
    }

    private void Register(Setting setting, Visual visual)
    {
        _fields.AddOrUpdate(setting, visual);
        if (_next == setting)
        {
            // The visual is made now, and comes into the window at the end of this.
            _next = null;
            Application.Current.Dispatcher.Post(() => visual.FocusFirst());
        }
    }

    private static Field CreateField(Setting setting, Visual control, Visual? action)
    {
        control.IsEnabled(() => setting.CanChange);
        var field = new Field { Content = control, Action = action }.Label(() => GetWords(setting).GetTitle(setting)).Help(() => GetHelp(setting));

        // A text field says itself what is wrong, and at the right time.
        return control is TextField ? field : field.Error(() => setting.Error);
    }

    private static SettingsWords GetWords(Setting setting) => setting.Group.Words;

    private static string? GetHelp(Setting setting)
    {
        var words = GetWords(setting);
        if (setting.IsConflict)
        {
            return setting switch
            {
                ValueSetting value => words.GetTheirValue(words.Describe(setting, value.Saved)),
                ListSetting list => words.GetTheirValue(words.Describe(setting, list.Saved)),
                _ => words.ConflictText,
            };
        }

        if (setting.Group.State?.Problems.FirstOrDefault(problem => problem.Path == setting.Path) is { } problem)
        {
            return problem.Text;
        }

        return setting switch
        {
            { Origin: SettingOrigin.Fixed } => words.IsFixed,
            { Node.Shape: SettingShape.Unknown } => words.IsUnknown,
            SecretSetting { IsForgotten: true } => words.PasswordGoesAway,
            SecretSetting { IsLost: true } => words.PasswordIsLost,
            SecretSetting when setting.Group.NoPasswords is { } reason => reason,
            _ => words.GetHelp(setting),
        };
    }

    private static Visual CreateControl(ValueSetting setting)
    {
        var node = setting.Node;
        switch (node.Shape)
        {
            case SettingShape.Boolean when !node.CanBeNull:
                return new Switch { HorizontalAlignment = HorizontalAlignment.Start }.IsOn(SettingBinding.Boolean(setting)).OnToggled(_ => setting.Group.Commit());
            case SettingShape.Boolean or SettingShape.Choice:
                return CreateChoice(setting);
            case SettingShape.Integer or SettingShape.Number when !node.CanBeNull && setting.Saved != SettingJson.Null:
                return CreateNumber(setting);
            case SettingShape.Text or SettingShape.Integer or SettingShape.Number:
                return CreateText(setting);
            default:
                return new TextBlock(() => GetWords(setting).Describe(setting, setting.Value)) { MaxLines = 1, Trimming = TextTrimming.End };
        }
    }

    private static TextBox CreateText(ValueSetting setting)
        => new TextBox { MaxLength = 0 }.Text(SettingBinding.Text(setting)).Placeholder(() => setting.Node.CanBeNull ? GetWords(setting).NotSet : "")
            .Validate(_ => setting.ShownValueProblem).OnCommitted(_ => setting.Group.Commit());

    private static Visual CreateChoice(ValueSetting setting, bool isRow = false)
    {
        var node = setting.Node;
        string?[] names = node.Shape == SettingShape.Boolean ? [bool.TrueString, bool.FalseString] : node.Choices.Select(static choice => choice.Name).ToArray();
        if (isRow || node.Editor == SettingNode.SelectEditor || node.CanBeNull || setting.Saved == SettingJson.Null || names.Length > (HasHelp() ? MaxRadioButtons : MaxSegments))
        {
            return CreateSelect();
        }

        if (HasHelp())
        {
            var buttons = names.Select(name => (Visual)new RadioButton<string?>(name, new VStack(
                new TextBlock(() => GetText(name)),
                new TextBlock(() => GetChoiceHelp(name)) { Kind = TextKind.BodySmall }.Color(ThemeColor.InkFaint).IsVisible(() => GetChoiceHelp(name) is not null)))).ToArray();
            return new RadioGroup<string?>(SettingBinding.Choice(setting), buttons) { Spacing = 8 }.OnChosen(_ => setting.Group.Commit());
        }

        If choice = null!;
        return choice = new If(() => choice.Window!.Size.Width >= RoomForSegments * SettingsView.TextScale,
            () => new SegmentedControl<string?>(SettingBinding.Choice(setting), name => new TextBlock(() => GetText(name)), names) { HorizontalAlignment = HorizontalAlignment.Start }.OnChosen(_ => setting.Group.Commit()),
            CreateSelect);

        Select<string?> CreateSelect()
        {
            string?[] choices = node.CanBeNull ? [null, .. names] : names;
            return new Select<string?>(SettingBinding.Choice(setting), GetText, choices).Placeholder(() => GetWords(setting).NotSet).OnChosen(_ => setting.Group.Commit());
        }

        bool HasHelp() => node.Choices.Any(choice => choice.Description is not null);

        string GetText(string? name)
        {
            var words = GetWords(setting);
            return name is null ? words.NotSet : node.Shape == SettingShape.Boolean ? name == bool.TrueString ? words.On : words.Off : words.GetChoice(setting, GetChoice(name));
        }

        string? GetChoiceHelp(string? name) => GetWords(setting).GetChoiceHelp(setting, GetChoice(name));

        // A Select asks for its text with each picture, so this makes no function.
        SettingChoice GetChoice(string? name)
        {
            for (var i = 0; ; i++)
            {
                if (node.Choices[i].Name == name)
                {
                    return node.Choices[i];
                }
            }
        }
    }

    private static Visual CreateNumber(ValueSetting setting)
    {
        var node = setting.Node;
        if (node is { Editor: SettingNode.SliderEditor, Minimum: { } from, Maximum: { } to })
        {
            var slider = new Slider(SettingBinding.Number<double>(setting))
            {
                Minimum = (double)from,
                Maximum = (double)to,
                Step = (double)node.Step,
                DefaultValue = SettingJson.ReadNumber(node.Default) is { } value ? (double)value : double.NaN,
                Format = value => Write(value),
            }.Name(() => GetWords(setting).GetTitle(setting)).OnValueCommitted(_ => setting.Group.Commit());

            // Who drags wants to see the number, and each number takes the same room.
            return new HStack(slider.Grow(1), new TextBlock(() => Write((double)(SettingJson.ReadNumber(setting.Value) ?? 0))) { MinWidth = 44, TextAlign = TextAlign.End, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 8 };
        }

        return node.Shape == SettingShape.Integer && node.Format != "uint64" ? CreateBox<long>() : CreateBox<decimal>();

        string Write(double value) => GetWords(setting).GetUnit(setting) is { } unit ? $"{value:0.##} {unit}" : $"{value:0.##}";

        NumberBox<T> CreateBox<T>() where T : struct, System.Numerics.INumber<T>, System.Numerics.IMinMaxValue<T>
        {
            var (least, most) = GetRange(node);
            var box = new NumberBox<T>(SettingBinding.Number<T>(setting))
            {
                Step = T.CreateSaturating(node.Step),
                Minimum = least is { } minimum ? T.CreateSaturating(minimum) : T.MinValue,
                Maximum = most is { } maximum ? T.CreateSaturating(maximum) : T.MaxValue,
                HorizontalAlignment = HorizontalAlignment.Start,
            }.Unit(() => GetWords(setting).GetUnit(setting)).Validate(_ => setting.ShownValueProblem).OnCommitted(_ => setting.Group.Commit());

            // Letters are no number, and one outside of the range is none here, so the setting never hears of them.
            setting.ControlError = () => box.Error is { } error && error != setting.ShownValueProblem ? error : null;
            setting.ShowValue = box.ShowValue;
            return box;
        }
    }

    /// <summary>Gets what a number can be: what the schema says, or else its type.</summary>
    private static (decimal? Minimum, decimal? Maximum) GetRange(SettingNode node)
    {
        (decimal? minimum, decimal? maximum) = node.Format switch
        {
            "uint8" => (byte.MinValue, byte.MaxValue),
            "int8" => (sbyte.MinValue, sbyte.MaxValue),
            "uint16" => (ushort.MinValue, ushort.MaxValue),
            "int16" => (short.MinValue, short.MaxValue),
            "uint32" => (uint.MinValue, uint.MaxValue),
            "int32" => (int.MinValue, int.MaxValue),
            "uint64" => (ulong.MinValue, ulong.MaxValue),
            _ => ((decimal?)null, (decimal?)null),
        };
        return (node.Minimum ?? minimum, node.Maximum ?? maximum);
    }

    private static PasswordBox CreatePassword(SecretSetting setting)
    {
        var box = new PasswordBox();
        setting.Input = new PasswordInput(box);
        return box.Validate(_ => setting.Error).Placeholder(() => setting.IsForgotten || !setting.IsSet ? GetWords(setting).PasswordIsNotSet : GetWords(setting).PasswordIsSet);
    }

    /// <summary>The rows of a list, each with its place, and a button for one more.</summary>
    private VStack CreateList(ListSetting list)
    {
        var add = CreateCommand(Icons.Plus, () => GetWords(list).Add, () => Focus(list.Add()), () => list.CanAdd);
        return new VStack(
            new ForEach<ValueSetting, ValueSetting>(list.Items, static item => item, item => CreateRow(list, item.Value), new VStack { Spacing = 4 }),
            new Button(add) { Kind = ButtonKind.Quiet, HorizontalAlignment = HorizontalAlignment.Start }) { Spacing = 4 };
    }

    private Form CreateRow(ListSetting list, ValueSetting item)
    {
        Visual control = item.Node.Shape == SettingShape.Choice
            ? CreateChoice(item, isRow: true)
            : new TextBox().Text(SettingBinding.Text(item)).Validate(_ => item.ShownValueProblem).OnCommitted(_ => list.AfterEdit());
        control.Name(() => GetWords(list).GetRowName(GetWords(list).GetTitle(list), list.Items.IndexOf(item) + 1));
        var buttons = new HStack(
            CreateIconButton(Icons.ChevronUp, () => GetWords(list).MoveUp, () => list.Move(item, -1), () => list.Items.IndexOf(item) > 0),
            CreateIconButton(Icons.ChevronDown, () => GetWords(list).MoveDown, () => list.Move(item, 1), () => list.Items.IndexOf(item) < list.Items.Count - 1),
            CreateIconButton(Icons.Close, () => GetWords(list).Remove, () => list.Remove(item), () => true));

        // A form of its own, so that the rows do not begin where the labels of the page end.
        var field = new Field(null, control) { Action = buttons };
        Register(item, field);
        return new Form(field);
    }

    private Group CreateEntries(DictionarySetting entries)
    {
        var button = new Button { Kind = ButtonKind.Quiet, HorizontalAlignment = HorizontalAlignment.Start, Content = new HStack(new Icon(Icons.Plus), new TextBlock(() => GetWords(entries).Add)) { Spacing = 6 } }.IsEnabled(() => entries.CanAdd);
        button.Clicked += async (_, _) => await AddEntryAsync(button, entries);
        var content = new VStack(
            new TextBlock(() => GetHelp(entries)) { Kind = TextKind.BodySmall }.Color(ThemeColor.InkFaint).IsVisible(() => GetHelp(entries) is not null),
            new ForEach<EntrySetting, string>(entries.Entries, static entry => entry.Key, entry => CreateEntry(entries, entry.Value), new VStack { Spacing = 16 }),
            button) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };
        return new Group { Content = content }.Title(() => GetWords(entries).GetTitle(entries));
    }

    private async Task AddEntryAsync(Visual owner, DictionarySetting entries)
    {
        var words = GetWords(entries);
        var key = new State<string>("");
        var box = new TextBox().Text(key).Validate(text => text.Length == 0 ? null : entries.CheckKey(text));
        var dialog = new Dialog(words.GetNewEntryTitle(words.GetTitle(entries)), new Form(new Field(words.EntryKey, box)),
            new DialogButton(words.Add) { IsMain = true, CanChoose = () => entries.CheckKey(key.Value) is null }, DialogButton.Cancel);
        if ((await dialog.ShowAsync(owner)).IsMain)
        {
            Focus(entries.Add(key.Value));
        }
    }

    private Visual CreateEntry(DictionarySetting entries, EntrySetting entry)
    {
        var fields = new Form();
        foreach (var member in entry.Members)
        {
            fields.Add(Create(member));
        }

        Register(entry, fields);
        var title = new HStack(
            new TextBlock(entry.Key) { Kind = TextKind.Subheading, VerticalAlignment = VerticalAlignment.Center }.Grow(1),
            CreateIconButton(Icons.Trash, () => $"{GetWords(entries).Remove} {entry.Key}", () => entries.Remove(entry), () => entry.CanChange));
        return new VStack(title, fields) { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static Button? CreateReset(Setting setting) => setting.Node.Default is null || setting.Node.Shape == SettingShape.Unknown ? null
        : CreateIconButton(Icons.Undo, () => $"{GetWords(setting).BringDefaultBack}: {GetWords(setting).GetTitle(setting)}", setting.Reset, () => setting.CanReset);

    private static Button? CreateForget(SecretSetting setting) => !setting.Node.CanBeNull ? null : CreateIconButton(Icons.Trash, () => GetWords(setting).ForgetPassword, setting.Forget, () => setting.CanForget);

    private static Button CreateIconButton(IconData icon, Func<string> text, Action execute, Func<bool> canExecute)
        => Button.IconOnly(CreateCommand(icon, text, execute, canExecute)).Kind(ButtonKind.Quiet);

    private static Command CreateCommand(IconData icon, Func<string> text, Action execute, Func<bool> canExecute)
    {
        var command = new Command("", execute) { Icon = icon, CanExecute = canExecute };
        command.Bind.Text.BindTo(new Computed<string>(text));
        return command;
    }

    /// <summary>The password box as the model sees it.</summary>
    private sealed class PasswordInput(PasswordBox box) : ISecretInput
    {
        public int Length => box.Length;

        public Secret Copy() => box.Use(static characters => new Secret(characters));

        public void Clear() => box.Clear();
    }
}
