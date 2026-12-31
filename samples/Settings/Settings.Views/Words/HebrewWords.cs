// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Settings.Model;
using XenoAtom.UI;

namespace Settings.Words;

/// <summary>The words in Hebrew, which is written from right to left. They show that the app works this way, and wait for the eyes of somebody who speaks it.</summary>
public sealed class HebrewWords : SettingsWords
{
    private static readonly Dictionary<string, string> s_titles = new(StringComparer.Ordinal)
    {
        ["look"] = "מראה",
        ["look/language"] = "שפה",
        ["look/theme"] = "ערכת צבעים",
        ["look/theme=System"] = "כמו המערכת",
        ["look/theme=Nocturne"] = "כהה",
        ["look/theme=Aubade"] = "בהיר",
        ["look/theme=Marcato"] = "ניגודיות גבוהה",
        ["look/skin"] = "סגנון",
        ["look/density"] = "צפיפות",
        ["look/density=Compact"] = "צפוף",
        ["look/density=Regular"] = "רגיל",
        ["look/density=Touch"] = "מגע",
        ["look/textSize"] = "גודל הטקסט",
        ["look/lessMotion"] = "פחות תנועה",
        ["gallery"] = "גלריה",
        ["gallery/theme"] = "ערכת צבעים",
        ["gallery/theme=System"] = "כמו המערכת",
        ["gallery/theme=Nocturne"] = "כהה",
        ["gallery/theme=Aubade"] = "בהיר",
        ["gallery/theme=Marcato"] = "ניגודיות גבוהה",
        ["gallery/accent"] = "צבע הדגשה",
        ["gallery/accent=Default"] = "ברירת מחדל",
        ["gallery/accent=Teal"] = "טורקיז",
        ["gallery/accent=Green"] = "ירוק",
        ["gallery/accent=Amber"] = "ענבר",
        ["gallery/accent=Rose"] = "ורוד",
        ["gallery/accent=Violet"] = "סגול",
        ["gallery/skin"] = "סגנון",
        ["gallery/density"] = "צפיפות",
        ["gallery/density=Compact"] = "צפוף",
        ["gallery/density=Regular"] = "רגיל",
        ["gallery/density=Touch"] = "מגע",
        ["gallery/textSize"] = "גודל הטקסט",
        ["gallery/tempo"] = "קצב",
        ["gallery/animatesControls"] = "פקדים מונפשים",
        ["gallery/motion"] = "תנועה",
        ["gallery/motion=System"] = "כמו המערכת",
        ["gallery/motion=Full"] = "מלאה",
        ["gallery/motion=Less"] = "מעטה",
        ["gallery/isRightToLeft"] = "מימין לשמאל",
        ["practice.machine"] = "מחשב",
        ["practice.machine/name"] = "שם",
        ["practice.machine/timeZone"] = "אזור זמן",
        ["practice.machine/startsAlone"] = "הפעלה אחרי הפסקת חשמל",
        ["practice.network"] = "רשת",
        ["practice.network/address"] = "כתובת",
        ["practice.network/gateway"] = "שער",
        ["practice.network/nameServers"] = "שרתי שמות",
        ["practice.network/cards"] = "כרטיסי רשת",
        ["practice.network/cards/*/address"] = "כתובת",
        ["practice.network/cards/*/isOn"] = "פעיל",
        ["practice.display"] = "מסך",
        ["practice.display/scale"] = "קנה מידה",
        ["practice.display/scale=Normal"] = "רגיל",
        ["practice.display/scale=Large"] = "גדול",
        ["practice.display/scale=Largest"] = "הגדול ביותר",
        ["practice.display/brightness"] = "בהירות",
        ["practice.display/offAfter"] = "כיבוי אחרי",
        ["practice.backup"] = "גיבוי",
        ["practice.backup/server"] = "שרת",
        ["practice.backup/account"] = "חשבון",
        ["practice.backup/password"] = "סיסמה",
        ["practice.backup/keepDays"] = "שמירה למשך",
    };

    private static readonly Dictionary<string, string> s_help = new(StringComparer.Ordinal)
    {
        ["look"] = "איך האפליקציה הזאת נראית.",
        ["look/textSize"] = "ביחס לגודל שבחרת במערכת",
        ["look/lessMotion"] = "שום דבר לא מחליק, ומה שחוזר על עצמו עומד במקום",
        ["gallery"] = "איך הגלריה נראית בפעם הבאה שהיא נפתחת.",
        ["gallery/tempo"] = "פעימות בדקה, לכל התנועות",
        ["gallery/animatesControls"] = "פקד מחליק או מתחלף בהדרגה למצבו החדש. אחרת הוא שם מיד",
        ["practice.machine"] = "מחשב לתרגול. שום דבר אמיתי לא משתנה.",
        ["practice.machine/name"] = "מחשבים אחרים רואים את השם הזה",
        ["practice.machine/timeZone"] = "ריק: הזמן האוניברסלי",
        ["practice.network"] = "איך מגיעים למחשב. ערך שגוי מנתק את החיבור, ולכן הערכים הישנים חוזרים אם לא מאשרים את החדשים.",
        ["practice.network/address"] = "עם אורך הרשת, למשל ‎192.168.1.50/24",
        ["practice.network/gateway"] = "הדרך לרשתות אחרות",
        ["practice.network/nameServers"] = "לפי הסדר. הראשון שעונה קובע.",
        ["practice.network/cards"] = "כרטיסים עם הגדרות משלהם",
        ["practice.display"] = "המסך של המחשב.",
        ["practice.display/scale=Normal"] = "למסך על שולחן",
        ["practice.display/scale=Large"] = "למסך קטן",
        ["practice.display/scale=Largest"] = "למסך על הקיר",
        ["practice.display/offAfter"] = "כשאף אחד לא משתמש בו",
        ["practice.backup"] = "לאן נשמר עותק של הקבצים.",
        ["practice.backup/server"] = "שם או כתובת",
        ["practice.backup/account"] = "החשבון בשרת",
    };

    /// <inheritdoc/>
    public override CultureInfo Language { get; } = CultureInfo.GetCultureInfo("he");

    /// <inheritdoc/>
    public override FlowDirection Direction => FlowDirection.RightToLeft;

    public override string Undo => "ביטול פעולה";

    public override string Redo => "ביצוע מחדש";

    public override string Cut => "גזירה";

    public override string Copy => "העתקה";

    public override string Paste => "הדבקה";

    public override string SelectAll => "בחירת הכול";

    public override string Clear => "ניקוי";

    public override string InvalidValue => "הערך אינו תקין.";

    public override string InvalidNumber => "יש לכתוב מספר.";

    public override string GetNumberRange(string? minimum, string? maximum) => (minimum, maximum) switch
    {
        (null, null) => InvalidNumber,
        (null, _) => $"יש לכתוב מספר עד {maximum}.",
        (_, null) => $"יש לכתוב מספר מ־{minimum} ומעלה.",
        _ => $"יש לכתוב מספר בין {minimum} ל־{maximum}.",
    };

    public override string ResizeParts => "שינוי גודל";

    public override string Minimize => "מזעור";

    public override string Maximize => "הגדלה";

    public override string Restore => "שחזור";

    public override string MoveWindow => "הזזה";

    public override string ResizeWindow => "שינוי גודל";

    public override string PartHasFailed => "החלק הזה נכשל";

    public override string TryAgain => "ניסיון נוסף";

    public override string Ok => "אישור";

    public override string Cancel => "ביטול";

    public override string Save => "שמירה";

    public override string Discard => "מחיקת השינויים";

    public override string Yes => "כן";

    public override string No => "לא";

    public override string Close => "סגירה";

    public override string? GetUnit(Setting setting) => setting.Node.Unit switch
    {
        "min" => "דק׳",
        "days" => "ימים",
        var unit => unit,
    };

    public override string AppTitle => "הגדרות";

    public override string FindSetting => "חיפוש הגדרה";

    public override string GetFound(int count, string first) => count == 1 ? $"נמצאה הגדרה אחת: {first}" : $"נמצאו {count} הגדרות, הראשונה: {first}";

    public override string GetNothingFound(string text) => $"אין הגדרה עם “{text}” בשם או בהסבר";

    public override string AllPages => "כל הדפים";

    public override string NotSaved => "עדיין לא נשמר";

    public override string Loading => "ההגדרות בדרך";

    public override string CountsAtOnce => "שינויים חלים מיד";

    public override string CountsAfterSave => "שינויים חלים אחרי שמירה";

    public override string Saving => "שומר";

    public override string SavedTitle => "ההגדרות נשמרו";

    public override string NotSet => "לא הוגדר";

    public override string On => "פועל";

    public override string Off => "כבוי";

    public override string BringDefaultBack => "חזרה לברירת המחדל";

    public override string IsFixed => "נקבע בהפעלת המערכת. אי אפשר לשנות כאן.";

    public override string IsUnknown => "הגרסה הזאת לא יכולה לשנות את זה";

    public override string Add => "הוספה";

    public override string Remove => "הסרה";

    public override string MoveUp => "הזזה למעלה";

    public override string MoveDown => "הזזה למטה";

    public override string NoEntries => "אין כאן כלום עדיין";

    public override string GetNewEntryTitle(string title) => $"הוספה אל {title}";

    public override string EntryKey => "שם";

    public override string PasswordIsSet => "יש סיסמה";

    public override string PasswordIsNotSet => "אין סיסמה";

    public override string ForgetPassword => "הסרת הסיסמה";

    public override string PasswordGoesAway => "הסיסמה תוסר בשמירה הבאה";

    public override string PasswordIsLost => "הסיסמה הנוכחית שייכת לערכים הישנים. יש לכתוב סיסמה שוב.";

    public override string GetTheirValue(string value) => $"שונה במקום אחר ל: {value}";

    public override string ValueIsMissing => "חסר ערך.";

    public override string KeyExists => "זה כבר קיים.";

    public override string GetTooShort(int length) => $"לפחות {length} תווים.";

    public override string GetTooLong(int length) => $"לכל היותר {length} תווים.";

    public override string GetFormatError(TextFormat format) => format switch
    {
        TextFormat.IPAddress => "יש לכתוב כתובת, למשל ‎192.168.1.1 או ‎fd00::1.",
        TextFormat.IPv4Address => "יש לכתוב כתובת, למשל ‎192.168.1.1.",
        TextFormat.IPv4Prefix => "יש לכתוב כתובת עם אורך הרשת, למשל ‎192.168.1.50/24.",
        TextFormat.HostAndPort => "יש לכתוב שם או כתובת, למשל ‎time.example.com.",
        TextFormat.HardwareAddress => "יש לכתוב כתובת, למשל ‎52:54:00:12:34:56.",
        TextFormat.MachineName => "עד 63 אותיות באנגלית, ספרות ומקפים. מקף לא יכול להיות ראשון או אחרון.",
        TextFormat.TimeZone => "יש לכתוב שם, למשל ‎Europe/Paris.",
        _ => InvalidValue,
    };

    public override string GetErrorCount(int count) => count == 1 ? "דבר לא נשמר: ערך אחד שגוי" : $"דבר לא נשמר: {count} ערכים שגויים";

    public override string ConflictText => "מישהו אחר שינה את אותן הגדרות";

    public override string KeepMine => "שמירת שלי";

    public override string TakeTheirs => "קבלת שלהם";

    public override string SaveFailed => "דבר לא נשמר";

    public override string SaveLost => "החיבור נותק. עדיין לא ידוע אם ההגדרות נשמרו.";

    public override string SaveUndone => "ההגדרות הישנות חזרו";

    public override string SourceIsAway => "אי אפשר לקרוא את ההגדרות";

    public override string SourceChangesTooOften => "ההגדרות משתנות כרגע לעתים קרובות מדי.";

    public override string CannotUndo => "אי אפשר לבטל, כי ההגדרה שונתה שוב במקום אחר.";

    public override string PasswordIsForgotten => "הסיסמה כבר נשכחה. צריך לכתוב אותה שוב.";

    public override string TrialQuestion => "ההגדרות החדשות עובדות?";

    public override string GetTimeLeft(int seconds) => $"הישנות יחזרו בעוד {seconds} שניות";

    public override string LookFirst => "יש להסתכל על השאלה שנייה אחת, ואז לענות.";

    public override string KeepSettings => "להשאיר אותן";

    public override string CloseQuestion => "לשמור את השינויים לפני הסגירה?";

    public override string SomethingIsNotSaved => "יש הגדרות שלא נשמרו";

    /// <inheritdoc/>
    public override string GetSection(string section) => section switch
    {
        "This computer" => "המחשב הזה",
        "Practice machine" => "מחשב לתרגול",
        _ => section,
    };

    /// <inheritdoc/>
    protected override string? FindTitle(string group, string pattern) => s_titles.GetValueOrDefault(pattern.Length == 0 ? group : $"{group}/{pattern}");

    /// <inheritdoc/>
    protected override string? FindHelp(string group, string pattern) => s_help.GetValueOrDefault(pattern.Length == 0 ? group : $"{group}/{pattern}");
}
