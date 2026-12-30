// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using Settings.Model;

namespace Settings.Views;

/// <summary>Makes the value of a setting the source of a control. The setting has it in JSON, and the control in its own type.</summary>
internal static class SettingBinding
{
    public static Binding<string> Text(ValueSetting setting) => new(setting, TextAccessor.Default);

    public static Binding<bool> Boolean(ValueSetting setting) => new(setting, BooleanAccessor.Default);

    /// <summary>Gets the name of a choice, or <see langword="null"/> when none is chosen.</summary>
    public static Binding<string?> Choice(ValueSetting setting) => new(setting, ChoiceAccessor.Default);

    public static Binding<T> Number<T>(ValueSetting setting) where T : struct, INumber<T> => new(setting, NumberAccessor<T>.Default);

    private sealed class TextAccessor() : BindingAccessor<string>("Text", isReadOnly: false, isCorrected: false)
    {
        public static readonly TextAccessor Default = new();

        public override string GetValue(object owner)
        {
            // A number without a field of its own, such as one that can be empty, is written in the culture of the user.
            var json = ((ValueSetting)owner).Value;
            return SettingJson.ReadText(json) ?? (SettingJson.ReadNumber(json) is { } number ? $"{number}" : "");
        }

        public override void SetValue(object owner, string value)
        {
            var setting = (ValueSetting)owner;
            setting.Edit(value.Length == 0 && (setting.Node.CanBeNull || setting.Saved == SettingJson.Null) ? SettingJson.Null : SettingJson.Write(value));
        }
    }

    private sealed class BooleanAccessor() : BindingAccessor<bool>("Boolean", isReadOnly: false, isCorrected: false)
    {
        public static readonly BooleanAccessor Default = new();

        public override bool GetValue(object owner) => SettingJson.ReadBoolean(((ValueSetting)owner).Value) == true;

        public override void SetValue(object owner, bool value) => ((ValueSetting)owner).Edit(SettingJson.Write(value));
    }

    private sealed class ChoiceAccessor() : BindingAccessor<string?>("Choice", isReadOnly: false, isCorrected: false)
    {
        public static readonly ChoiceAccessor Default = new();

        public override string? GetValue(object owner)
        {
            var setting = (ValueSetting)owner;
            return setting.Node.Shape == SettingShape.Boolean ? setting.Value switch { "true" => bool.TrueString, "false" => bool.FalseString, _ => null } : SettingJson.ReadText(setting.Value);
        }

        public override void SetValue(object owner, string? value)
        {
            var setting = (ValueSetting)owner;
            setting.Edit(setting.Node.Shape == SettingShape.Boolean && value is not null ? SettingJson.Write(value == bool.TrueString) : SettingJson.Write(value));
        }
    }

    private sealed class NumberAccessor<T>() : BindingAccessor<T>("Number", isReadOnly: false, isCorrected: false) where T : struct, INumber<T>
    {
        public static readonly NumberAccessor<T> Default = new();

        public override T GetValue(object owner)
        {
            var setting = (ValueSetting)owner;
            return T.CreateSaturating(SettingJson.ReadNumber(setting.Value) ?? setting.Node.Minimum ?? 0);
        }

        public override void SetValue(object owner, T value) => ((ValueSetting)owner).Edit(SettingJson.Write(decimal.CreateSaturating(value)));
    }
}
