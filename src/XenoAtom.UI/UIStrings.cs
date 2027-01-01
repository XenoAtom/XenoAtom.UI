// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

/// <summary>The words that controls show by themselves, such as "Copy" in the menu of a text box. These are the English ones.</summary>
/// <remarks>
/// For another language, make a class with other words, and give it to the application, to a window or to a part of one:
/// <code>
/// sealed class GermanStrings : UIStrings
/// {
///     public override string Copy => "Kopieren";
/// }
///
/// Application.Current.Use(new GermanStrings());
/// </code>
/// A property can read a file of resources. A word that is not there stays English. The object does not tell of its changes: give another one instead.
/// </remarks>
public class UIStrings
{
    /// <summary>Gets the English words.</summary>
    public static UIStrings English { get; } = new();

    /// <summary>
    /// Gets the language of all words, also of those that the app writes itself. It decides about capitals, and which letters are the same: in Turkish, the
    /// capital of <c>i</c> is <c>İ</c>. By default it is <see cref="CultureInfo.InvariantCulture"/>, which has the capitals of English and of most other languages.
    /// </summary>
    /// <remarks>It has nothing to do with numbers and dates, which come from <see cref="Hosting.ApplicationInfo.Culture"/>.</remarks>
    public virtual CultureInfo Language => CultureInfo.InvariantCulture;

    /// <summary>Gets the command that takes back the last change.</summary>
    public virtual string Undo => "Undo";

    /// <summary>Gets the command that does again what was taken back.</summary>
    public virtual string Redo => "Redo";

    /// <summary>Gets the command that takes the selected text away and keeps it for <see cref="Paste"/>.</summary>
    public virtual string Cut => "Cut";

    /// <summary>Gets the command that keeps the selected text for <see cref="Paste"/>.</summary>
    public virtual string Copy => "Copy";

    /// <summary>Gets the command that writes what was copied.</summary>
    public virtual string Paste => "Paste";

    /// <summary>Gets the command that selects the whole text.</summary>
    public virtual string SelectAll => "Select all";

    /// <summary>Gets the command of a code editor that makes lines a comment, or takes the comment away.</summary>
    public virtual string ToggleComment => "Comment or uncomment lines";

    /// <summary>Gets the command of a code editor that moves lines over the one above them.</summary>
    public virtual string MoveLinesUp => "Move lines up";

    /// <summary>Gets the command of a code editor that moves lines over the one below them.</summary>
    public virtual string MoveLinesDown => "Move lines down";

    /// <summary>Gets the command of a code editor that writes lines once more, with the carets in the upper ones.</summary>
    public virtual string CopyLinesUp => "Copy lines up";

    /// <summary>Gets the command of a code editor that writes lines once more, with the carets in the lower ones.</summary>
    public virtual string CopyLinesDown => "Copy lines down";

    /// <summary>Gets the command of a code editor that deletes lines.</summary>
    public virtual string DeleteLines => "Delete lines";

    /// <summary>Gets the command of a code editor that begins a line below the one of the caret.</summary>
    public virtual string InsertLineBelow => "Insert line below";

    /// <summary>Gets the command of a code editor that begins a line above the one of the caret.</summary>
    public virtual string InsertLineAbove => "Insert line above";

    /// <summary>Gets the command of a code editor that selects whole lines.</summary>
    public virtual string SelectLines => "Select lines";

    /// <summary>Gets the command of a code editor that adds a caret in the row above.</summary>
    public virtual string AddCaretAbove => "Add caret above";

    /// <summary>Gets the command of a code editor that adds a caret in the row below.</summary>
    public virtual string AddCaretBelow => "Add caret below";

    /// <summary>Gets the command of a code editor that selects the word at the caret, and then the next place with the same text.</summary>
    public virtual string SelectNextMatch => "Select next match";

    /// <summary>Gets the command of a code editor that selects each place with the same text.</summary>
    public virtual string SelectAllMatches => "Select all matches";

    /// <summary>Gets the command of a code editor that goes from a bracket to its partner.</summary>
    public virtual string GoToBracket => "Go to bracket";

    /// <summary>Gets the command that shows the bar for a search in a text, and the name of its field.</summary>
    public virtual string Find => "Find";

    /// <summary>Gets the command that shows the bar for a search with the field for what comes in the place of a match.</summary>
    public virtual string ReplaceInText => "Find and replace";

    /// <summary>Gets the command that goes to the next match of a search.</summary>
    public virtual string FindNext => "Find next";

    /// <summary>Gets the command that goes to the match before.</summary>
    public virtual string FindPrevious => "Find previous";

    /// <summary>Gets the name of the field for what comes in the place of a match.</summary>
    public virtual string ReplaceWith => "Replace with";

    /// <summary>Gets the button that replaces the match that is selected.</summary>
    public virtual string Replace => "Replace";

    /// <summary>Gets the button that replaces all matches in a text.</summary>
    public virtual string ReplaceAll => "Replace all";

    /// <summary>Gets the name of the button that shows the field for what comes in the place of a match.</summary>
    public virtual string ShowReplace => "Show the field to replace";

    /// <summary>Gets the name of the option of a search in which large and small letters are not the same.</summary>
    public virtual string MatchCase => "Match case";

    /// <summary>Gets the name of the option of a search that finds only whole words.</summary>
    public virtual string WholeWords => "Whole words";

    /// <summary>Gets the name of the option of a search whose text is a pattern.</summary>
    public virtual string Pattern => "Regular expression";

    /// <summary>Gets what a bar for a search says while the pattern in it is not complete or not right.</summary>
    /// <param name="place">The place of the character where it is wrong. The first one is 1.</param>
    public virtual string GetWrongPattern(string place) => $"The pattern is not right at character {place}.";

    /// <summary>Gets what a bar for a search says when a pattern needs too long for a line.</summary>
    public virtual string SlowPattern => "The pattern takes too long.";

    /// <summary>Gets the command of an editor that folds the lines around the caret.</summary>
    public virtual string FoldLines => "Fold";

    /// <summary>Gets the command of an editor that shows folded lines again.</summary>
    public virtual string UnfoldLines => "Unfold";

    /// <summary>Gets the command of an editor that folds all that can be folded.</summary>
    public virtual string FoldAll => "Fold all";

    /// <summary>Gets the command of an editor that shows all folded lines again.</summary>
    public virtual string UnfoldAll => "Unfold all";

    /// <summary>Gets what a screen reader says when lines were folded.</summary>
    public virtual string LinesFolded => "Folded";

    /// <summary>Gets what a screen reader says when folded lines are shown again.</summary>
    public virtual string LinesShown => "Unfolded";

    /// <summary>Gets the command of an editor that shows how the word at the caret can go on.</summary>
    public virtual string ShowCompletions => "Show suggestions";

    /// <summary>Gets the command of an editor that shows what there is to say about the word at the caret.</summary>
    public virtual string ShowHint => "Show hint";

    /// <summary>Gets the command of an editor that goes to the next error or warning in the text.</summary>
    public virtual string GoToNextNote => "Next problem";

    /// <summary>Gets the command of an editor that goes to the error or warning before.</summary>
    public virtual string GoToPreviousNote => "Previous problem";

    /// <summary>Gets the command that asks for a line and goes there, and the name of its field.</summary>
    public virtual string GoToLine => "Go to line";

    /// <summary>Gets how many lines a text has.</summary>
    /// <param name="count">The number. It stands at <c>{0}</c>.</param>
    /// <returns>The words. They have to be short.</returns>
    public virtual string GetLineCount(long count) => count == 1 ? "{0} line" : "{0} lines";

    /// <summary>Gets what a screen reader says about an editor in which the Tab key writes. Without it, nobody would find the way out.</summary>
    public virtual string LeaveWithTab => "Press Esc and then Tab to leave the editor";

    /// <summary>Gets what a screen reader says about a <see cref="CellGrid"/> in which Tab goes to the next cell. Without it, nobody would find the way out.</summary>
    public virtual string LeaveCellsWithTab => "Press Esc and then Tab to leave the cells";

    /// <summary>Gets the name of the button that empties a field. A screen reader says it.</summary>
    public virtual string Clear => "Clear";

    /// <summary>Gets what a screen reader says for a row of a list whose item is on its way.</summary>
    public virtual string ItemIsLoading => "Loading";

    /// <summary>Gets what a screen reader says for a row of a list whose item could not be loaded.</summary>
    public virtual string ItemHasFailed => "Not loaded";

    /// <summary>Gets what an empty <see cref="Controls.SearchBox"/> shows.</summary>
    public virtual string Search => "Search";

    /// <summary>Gets what a screen reader says for the title of a column by which a grid is sorted, with the smallest value first.</summary>
    public virtual string SortedAscending => "Sorted ascending";

    /// <summary>Gets what a screen reader says for the title of a column by which a grid is sorted, with the largest value first.</summary>
    public virtual string SortedDescending => "Sorted descending";

    /// <summary>Gets the name of the field that filters a column of a grid.</summary>
    /// <param name="title">The title of the column.</param>
    /// <returns>The name.</returns>
    public virtual string GetFilterName(string title) => $"Filter {title}";

    /// <summary>Gets what a <see cref="Controls.SearchBox"/> says about its results.</summary>
    /// <param name="count">How many there are, as it is written.</param>
    /// <param name="total">Among how many items, or <see langword="null"/> when nobody knows.</param>
    /// <returns>The text. It has to be short.</returns>
    public virtual string GetResultCount(string count, string? total) => total is null ? count : $"{count} of {total}";

    /// <summary>Gets what a field says while its text is no value. <see cref="Controls.TextBox{T}.InvalidText"/> can say more, because it knows the value.</summary>
    public virtual string InvalidValue => "This is not a valid value.";

    /// <summary>Gets what a field with <see cref="Controls.Field.IsRequired"/> says when it has been left without a value. It is for a text, and also for a choice or a check box.</summary>
    public virtual string Required => "This is required.";

    /// <summary>Gets what a <see cref="Controls.ComboBox{T}"/> says while no choice has what somebody has written.</summary>
    public virtual string NoSuchChoice => "No choice has this text.";

    /// <summary>Gets what stands in the place of a value that there is not.</summary>
    public virtual string NotSet => "Not set";

    /// <summary>Gets what a <see cref="Controls.PropertyGrid"/> says of a value that nobody can change.</summary>
    public virtual string ValueIsReadOnly => "This value cannot be changed here.";

    /// <summary>Gets what a <see cref="Controls.PropertyGrid"/> says when no property has the text that somebody searches.</summary>
    public virtual string NoPropertyFound => "No property has this name.";

    /// <summary>Gets what brings the default of a property back.</summary>
    /// <param name="name">The name of the property.</param>
    /// <returns>The text.</returns>
    public virtual string GetResetName(string name) => $"Reset {name}";

    /// <summary>Gets what a field for a number says while its text is none.</summary>
    public virtual string InvalidNumber => "Use a number.";

    /// <summary>Gets what a grid says when somebody pastes a text into a cell with a check box, and it is none of the words for it.</summary>
    public virtual string InvalidCheck => "Use Yes or No.";

    /// <summary>Gets what a field for a number says while the number is too small or too large.</summary>
    /// <param name="minimum">The smallest number, as it is written, or <see langword="null"/> when there is none.</param>
    /// <param name="maximum">The largest one, or <see langword="null"/>.</param>
    /// <returns>What works.</returns>
    public virtual string GetNumberRange(string? minimum, string? maximum) => (minimum, maximum) switch
    {
        (null, null) => InvalidNumber,
        (null, _) => $"Use {maximum} or less.",
        (_, null) => $"Use {minimum} or more.",
        _ => $"Use a number from {minimum} to {maximum}.",
    };

    /// <summary>Gets what a <see cref="Controls.DatePicker"/> says while its text is no date.</summary>
    /// <param name="example">The date of today as it is written.</param>
    /// <returns>What works.</returns>
    public virtual string GetInvalidDate(string example) => $"Use a date, such as {example}.";

    /// <summary>Gets what a <see cref="Controls.DatePicker"/> says while the date is outside of its limits.</summary>
    /// <param name="first">The first date, as it is written, or <see langword="null"/> when there is none.</param>
    /// <param name="last">The last one, or <see langword="null"/>.</param>
    /// <returns>What works.</returns>
    public virtual string GetDateRange(string? first, string? last) => (first, last) switch
    {
        (null, null) => InvalidValue,
        (null, _) => $"Use {last} or an earlier date.",
        (_, null) => $"Use {first} or a later date.",
        _ => $"Use a date from {first} to {last}.",
    };

    /// <summary>Gets what a <see cref="Controls.TimePicker"/> says while its text is no time.</summary>
    /// <param name="example">A time as it is written.</param>
    /// <returns>What works.</returns>
    public virtual string GetInvalidTime(string example) => $"Use a time, such as {example}.";

    /// <summary>Gets what a <see cref="Controls.TimePicker"/> says while the time is outside of its limits.</summary>
    /// <param name="first">The first time, as it is written, or <see langword="null"/> when there is none.</param>
    /// <param name="last">The last one, or <see langword="null"/>.</param>
    /// <returns>What works.</returns>
    public virtual string GetTimeRange(string? first, string? last) => (first, last) switch
    {
        (null, null) => InvalidValue,
        (null, _) => $"Use {last} or an earlier time.",
        (_, null) => $"Use {first} or a later time.",
        _ => $"Use a time from {first} to {last}.",
    };

    /// <summary>Gets what the field of a <see cref="Controls.ColorPanel"/> says while its text is no color.</summary>
    public virtual string InvalidColor => "Use a color, such as #4BB6FF.";

    /// <summary>Gets the name of the field with the text of a color. A screen reader says it.</summary>
    public virtual string ColorText => "Color";

    /// <summary>Gets the name of the fader for the lightness of a color.</summary>
    public virtual string Lightness => "Lightness";

    /// <summary>Gets the name of the fader for the strength of a color.</summary>
    public virtual string Chroma => "Chroma";

    /// <summary>Gets the name of the fader for the hue of a color.</summary>
    public virtual string Hue => "Hue";

    /// <summary>Gets the name of the fader for the alpha of a color.</summary>
    public virtual string Alpha => "Opacity";

    /// <summary>Gets the name of the strip with all hues beside the area of a color.</summary>
    public virtual string HueStrip => "Hue strip";

    /// <summary>Gets the name of the fader and of the number for the red of a color.</summary>
    public virtual string Red => "Red";

    /// <summary>Gets the name of the fader and of the number for the green of a color.</summary>
    public virtual string Green => "Green";

    /// <summary>Gets the name of the fader and of the number for the blue of a color.</summary>
    public virtual string Blue => "Blue";

    /// <summary>Gets the name of the fader and of the number for the saturation of a color.</summary>
    public virtual string Saturation => "Saturation";

    /// <summary>Gets the name of the fader and of the number for the brightness of a color, which HSV calls its value.</summary>
    public virtual string Brightness => "Brightness";

    /// <summary>Gets the name of the area in which somebody chooses the saturation and the brightness of a color.</summary>
    public virtual string SaturationAndBrightness => "Saturation and brightness";

    /// <summary>Gets the name of the area in which somebody chooses the chroma and the lightness of a color.</summary>
    public virtual string ChromaAndLightness => "Chroma and lightness";

    /// <summary>Gets the name of the choice between RGB, HSL, HSV and OKLCH.</summary>
    public virtual string ColorModel => "Color model";

    /// <summary>Gets the name of the button that takes a color from the screen, with the pipette of the system.</summary>
    public virtual string PickColor => "Pick a color from the screen";

    /// <summary>Gets what a press on the label of the text of a color does. The other form stands at <c>{0}</c>, such as "RGB".</summary>
    public virtual string ShowColorAs => "Show it as {0}";

    /// <summary>Gets the name of the color from before. Its text stands at <c>{0}</c>.</summary>
    public virtual string ColorBefore => "Back to {0}";

    /// <summary>Gets how well black text can be read on a color. The contrast stands at <c>{0}</c>.</summary>
    public virtual string BlackTextContrast => "Black {0}:1";

    /// <summary>Gets how well white text can be read on a color. The contrast stands at <c>{0}</c>.</summary>
    public virtual string WhiteTextContrast => "White {0}:1";

    /// <summary>Gets what stands there in the place of a contrast when something can be seen through the color.</summary>
    public virtual string ContrastDepends => "Contrast depends on the background";

    /// <summary>Gets what a screen reader says about text on a color.</summary>
    /// <param name="isBlack">Whether black text can be read.</param>
    /// <param name="isWhite">Whether white text can be read.</param>
    /// <returns>The words.</returns>
    public virtual string GetReadableText(bool isBlack, bool isWhite) => (isBlack, isWhite) switch
    {
        (true, true) => "Black and white text can be read on it.",
        (true, _) => "Black text can be read on it, white text cannot.",
        _ => "White text can be read on it, black text cannot.",
    };

    /// <summary>Gets the name of the button of a <see cref="Controls.DatePicker"/> that shows the month before.</summary>
    public virtual string PreviousMonth => "Previous month";

    /// <summary>Gets the name of the button of a <see cref="Controls.DatePicker"/> that shows the month after.</summary>
    public virtual string NextMonth => "Next month";

    /// <summary>Gets what a screen reader says about the day of now in a <see cref="Controls.DatePicker"/>.</summary>
    public virtual string Today => "Today";

    /// <summary>Gets what a <see cref="Controls.Link"/> says when no application opens its address. The address stands below.</summary>
    public virtual string NothingOpensLink => "No app opens this address.";

    /// <summary>Gets what stands beside the pointer while the user drags several files.</summary>
    /// <param name="count">How many. The number stands at <c>{0}</c>.</param>
    /// <returns>The words.</returns>
    public virtual string GetFileCount(long count) => count == 1 ? "{0} file" : "{0} files";

    /// <summary>Gets what stands beside the pointer while the user drags rows of a list, when there is no other text for them.</summary>
    /// <param name="count">How many. The number stands at <c>{0}</c>.</param>
    /// <returns>The words.</returns>
    public virtual string GetItemCount(long count) => count == 1 ? "{0} item" : "{0} items";

    /// <summary>Gets what a window says to a tool while a <see cref="FileDialog"/> is open over it.</summary>
    public virtual string SystemDialogIsOpen => "A dialog of the system is open.";

    /// <summary>Gets what a screen reader says for a <see cref="Controls.Image"/> whose file cannot be shown.</summary>
    public virtual string ImageHasFailed => "This image cannot be shown.";

    /// <summary>Gets the title in the place of a <see cref="Controls.SceneView"/> that this computer cannot show.</summary>
    public virtual string SceneIsNotSupported => "This view cannot be shown here";

    /// <summary>Gets the line below <see cref="SceneIsNotSupported"/>.</summary>
    public virtual string SceneNeedsGraphics => "It needs a graphics card with a newer driver.";

    /// <summary>Gets the title in the place of a <see cref="Controls.SceneView"/> whose engine has failed.</summary>
    public virtual string SceneHasFailed => "This view has failed";

    /// <summary>Gets what a screen reader says of the step at which the work is.</summary>
    /// <param name="name">The name of the step.</param>
    /// <param name="step">Its number, from 1 on.</param>
    /// <param name="count">How many there are.</param>
    /// <returns>Such as "Check, step 2 of 3".</returns>
    public virtual string GetStep(string name, int step, int count) => $"{name}, step {step} of {count}";

    /// <summary>Gets what a screen reader says for a measured value, such as the one of a <see cref="Controls.Meter"/>.</summary>
    /// <param name="value">The value, as it is written.</param>
    /// <param name="maximum">The largest value, or <see langword="null"/> when it says nothing.</param>
    /// <param name="unit">The unit.</param>
    /// <returns>The text, such as "12.4 of 32 GiB".</returns>
    public virtual string GetMeasure(string value, string? maximum, string unit) => maximum is null ? $"{value} {unit}" : $"{value} of {maximum} {unit}";

    /// <summary>Gets what a screen reader says for a measured value of which it is known to which side it goes.</summary>
    /// <param name="measure">The value, as <see cref="GetMeasure"/> has written it, or in percent.</param>
    /// <param name="trend">To which side it goes.</param>
    /// <returns>The text, such as "12.4 of 32 GiB, rising".</returns>
    public virtual string GetMeasureTrend(string measure, ValueTrend trend) => trend switch
    {
        ValueTrend.Steady => $"{measure}, steady",
        ValueTrend.Rising => $"{measure}, rising",
        ValueTrend.Falling => $"{measure}, falling",
        _ => measure,
    };

    /// <summary>Gets what a screen reader says for a measured value that is not there.</summary>
    public virtual string NoSignal => "No signal";

    /// <summary>Gets what a screen reader says for what waits until somebody goes on with it: a <see cref="Controls.Scope"/> that stands still, or the work of a <see cref="Controls.ProgressBar"/>.</summary>
    public virtual string Paused => "Paused";

    /// <summary>Gets the name of the seam of a <see cref="Controls.Splitter"/>. A screen reader says it.</summary>
    public virtual string ResizeParts => "Resize";

    /// <summary>Gets the name of the button of a <see cref="Controls.TitleBar"/> that minimizes the window. A screen reader says it, as those of the other two.</summary>
    public virtual string Minimize => "Minimize";

    /// <summary>Gets the name of the button that lets the window fill the display.</summary>
    public virtual string Maximize => "Maximize";

    /// <summary>Gets the name of the same button while the window fills the display.</summary>
    public virtual string Restore => "Restore";

    /// <summary>Gets the text of <see cref="Controls.WindowCommands.Next"/>.</summary>
    public virtual string NextWindow => "Next window";

    /// <summary>Gets the text of <see cref="Controls.WindowCommands.Previous"/>.</summary>
    public virtual string PreviousWindow => "Previous window";

    /// <summary>Gets the text of <see cref="Controls.WindowCommands.Close"/>.</summary>
    public virtual string CloseWindow => "Close window";

    /// <summary>Gets the text of <see cref="Controls.WindowCommands.CloseAll"/>.</summary>
    public virtual string CloseAllWindows => "Close all windows";

    /// <summary>Gets the text of <see cref="Controls.WindowCommands.Tile"/>.</summary>
    public virtual string TileWindows => "Windows side by side";

    /// <summary>Gets the text of <see cref="Controls.WindowCommands.Cascade"/>.</summary>
    public virtual string CascadeWindows => "Windows in steps";

    /// <summary>Gets the text of the command with which the arrow keys move a window in a <see cref="Controls.WindowArea"/>.</summary>
    public virtual string MoveWindow => "Move";

    /// <summary>Gets the text of the command with which the arrow keys change the size of a window in a <see cref="Controls.WindowArea"/>.</summary>
    public virtual string ResizeWindow => "Size";

    /// <summary>Gets the name of the button for what has no room, such as in a <see cref="Controls.MenuBar"/>. A screen reader says it.</summary>
    public virtual string More => "More";

    /// <summary>Gets what the empty field of a <see cref="CommandPalette"/> shows, and its name.</summary>
    public virtual string FindCommand => "Find a command";

    /// <summary>Gets the name above the commands of a <see cref="CommandPalette"/> that were used last.</summary>
    public virtual string LastUsed => "Last used";

    /// <summary>Gets the name above the commands of a <see cref="CommandPalette"/> that are in no other group.</summary>
    public virtual string OtherCommands => "Other";

    /// <summary>Gets what a <see cref="CommandPalette"/> says when no command has what somebody has written.</summary>
    public virtual string NoCommandFound => "No command found";

    /// <summary>Gets what the arrow keys do in a <see cref="CommandPalette"/>. It stands after them.</summary>
    public virtual string ChooseHint => "choose";

    /// <summary>Gets what Enter does in a <see cref="CommandPalette"/>. It stands after the key.</summary>
    public virtual string RunHint => "run";

    /// <summary>Gets the word between the two halves of a <see cref="Controls.KeyCap"/>: first Ctrl and K, then S.</summary>
    public virtual string ThenKey => "then";

    /// <summary>Gets what the command is called that opens the next tab of a <see cref="Controls.TabView"/>.</summary>
    public virtual string NextTab => "Next tab";

    /// <summary>Gets what the command is called that opens the tab before.</summary>
    public virtual string PreviousTab => "Previous tab";

    /// <summary>Gets what the cross of a <see cref="Controls.Tab"/> is called, and the command that closes the open one.</summary>
    public virtual string CloseTab => "Close tab";

    /// <summary>Gets what a screen reader says for a <see cref="Controls.Tab"/> with something that is not saved.</summary>
    public virtual string TabIsNotSaved => "Not saved";

    /// <summary>Gets what the button is called that lists all tabs, when some have no room.</summary>
    public virtual string AllTabs => "All tabs";

    /// <summary>Gets what a screen reader says for a document of a <see cref="DockView"/> that stays before the others.</summary>
    public virtual string TabIsPinned => "Pinned";

    /// <summary>Gets what a screen reader says for a document of a <see cref="DockView"/> that gives its place to the next one.</summary>
    public virtual string TabIsPreview => "Preview";

    /// <summary>Gets what the command of a <see cref="DockView"/> is called that keeps a document before the others.</summary>
    public virtual string PinTab => "Pin tab";

    /// <summary>Gets what the command is called that lets it go.</summary>
    public virtual string UnpinTab => "Unpin tab";

    /// <summary>Gets what the command of a <see cref="DockView"/> is called after which a preview stays.</summary>
    public virtual string KeepTab => "Keep open";

    /// <summary>Gets what the command is called that opens a document a second time, beside itself.</summary>
    public virtual string SecondView => "Open beside";

    /// <summary>Gets what the command of a <see cref="DockView"/> is called that closes the other tabs of a group.</summary>
    public virtual string CloseOtherTabs => "Close the others";

    /// <summary>Gets what the command is called that closes all tabs of a group.</summary>
    public virtual string CloseAllTabs => "Close all";

    /// <summary>Gets what the button of a <see cref="DockView"/> is called with the menu of the open pane.</summary>
    public virtual string PaneMenu => "More for this pane";

    /// <summary>Gets what the command is called that brings a folded tool back beside the others.</summary>
    public virtual string PinPane => "Keep in the layout";

    /// <summary>Gets what the command is called that folds a tool to its icon.</summary>
    public virtual string FoldPane => "Fold to the edge";

    /// <summary>Gets what the command is called that lets a group cover all others.</summary>
    public virtual string MaximizePane => "Make large";

    /// <summary>Gets what the command is called that brings the others back.</summary>
    public virtual string RestorePane => "Make small again";

    /// <summary>Gets what the menu is called with the places to which a pane can go.</summary>
    public virtual string MovePane => "Move to";

    /// <summary>Gets what the command is called that takes a pane into the next group.</summary>
    public virtual string NextGroup => "Next group";

    /// <summary>Gets what the command is called after which the arrows move a pane.</summary>
    public virtual string MoveWithKeys => "Move with the keyboard";

    /// <summary>Gets what a screen reader says then.</summary>
    public virtual string MoveWithKeysHint => "The arrows move the pane, Enter leaves it there, and Escape brings it back";

    /// <summary>Gets what the command is called that takes back where a pane went, or that it was closed.</summary>
    public virtual string UndoMove => "Undo the last move";

    /// <summary>Gets what the list of a <see cref="DockView"/> is called with the panes that were used last, and the command that opens it.</summary>
    public virtual string SwitchPane => "Go to another pane";

    /// <summary>Gets what the command is called that opens this list at its end.</summary>
    public virtual string SwitchPaneBack => "Go to another pane, from the end";

    /// <summary>Gets what the icons at the edge of a <see cref="DockView"/> are called.</summary>
    public virtual string AllTools => "Tools";

    /// <summary>Gets where a pane goes when it is let go, after its name and a colon: back to its place.</summary>
    public virtual string PlaceBefore => "where it was";

    /// <summary>Gets the same for the group of another pane, whose name stands at <c>{0}</c>.</summary>
    public virtual string PlaceWith => "with {0}";

    /// <summary>Gets the same for the documents.</summary>
    public virtual string PlaceInDocuments => "in the documents";

    /// <summary>Gets the same for a window of its own.</summary>
    public virtual string PlaceInWindow => "in a window of its own";

    /// <summary>Gets what the command is called that gives a pane a window of its own.</summary>
    public virtual string OwnWindow => "Window of its own";

    /// <summary>Gets what the command is called that brings a pane back to the main window from another one.</summary>
    public virtual string MainWindow => "Main window";

    /// <summary>Gets the same for a new group beside the one of another pane, whose name stands at <c>{0}</c>.</summary>
    /// <param name="side">On which side of it.</param>
    /// <returns>The words.</returns>
    public virtual string GetPlaceBeside(DockSide side) => side switch
    {
        DockSide.Left => "left of {0}",
        DockSide.Top => "above {0}",
        DockSide.Right => "right of {0}",
        _ => "below {0}",
    };

    /// <summary>Gets what a new group is called beside the one of a pane, in the menu with the places.</summary>
    /// <param name="side">On which side of it.</param>
    /// <returns>The words.</returns>
    public virtual string GetNewGroup(DockSide side) => side switch
    {
        DockSide.Left => "New group at the left",
        DockSide.Top => "New group above",
        DockSide.Right => "New group at the right",
        _ => "New group below",
    };

    /// <summary>Gets what an edge of the whole area is called, in the menu with the places and for a screen reader.</summary>
    /// <param name="side">The edge.</param>
    /// <returns>The words.</returns>
    public virtual string GetWindowSide(DockSide side) => side switch
    {
        DockSide.Left => "Left edge",
        DockSide.Top => "Upper edge",
        DockSide.Right => "Right edge",
        _ => "Lower edge",
    };

    /// <summary>Gets what the field of a <see cref="Controls.Breadcrumb"/> is called, in which somebody writes where to go.</summary>
    public virtual string Path => "Path";

    /// <summary>Gets what a screen reader says for the arrow of a <see cref="Controls.SplitButton"/> that has no name of its own.</summary>
    public virtual string OtherActions => "Other actions";

    /// <summary>Gets the button of a <see cref="DropZone"/> that opens the dialog for files.</summary>
    public virtual string ChooseFiles => "Choose files…";

    /// <summary>Gets what a <see cref="DropZone"/> says while something is over it, and nobody knows yet how much it is.</summary>
    public virtual string DropHere => "Let go to add it";

    /// <summary>Gets what a <see cref="DropZone"/> says while something is over it.</summary>
    /// <param name="count">How many things. The number can stand at <c>{0}</c>.</param>
    /// <returns>The words.</returns>
    public virtual string GetDropCount(long count) => count == 1 ? "Let go to add it" : "Let go to add {0}";

    /// <summary>Gets what a <see cref="DropZone"/> says while it works with what was dropped.</summary>
    /// <param name="count">How many things. The number can stand at <c>{0}</c>.</param>
    /// <returns>The words.</returns>
    public virtual string GetAddingCount(long count) => count == 1 ? "Adding it" : "Adding {0}";

    /// <summary>Gets what a <see cref="DropZone"/> says when all that was dropped is there.</summary>
    /// <param name="count">How many things. The number can stand at <c>{0}</c>.</param>
    /// <returns>The words.</returns>
    public virtual string GetAddedCount(long count) => count == 1 ? "Added" : "{0} added";

    /// <summary>Gets what a screen reader says when somebody has moved an item of a list to another place in it.</summary>
    /// <param name="place">The place of the item now, from 1 on. The number can stand at <c>{0}</c>.</param>
    /// <returns>The words.</returns>
    public virtual string GetMovedTo(long place) => "Moved to place {0}";

    /// <summary>Gets why a <see cref="DropZone"/> does not take a file.</summary>
    /// <param name="names">The names of what it takes, such as "Pictures".</param>
    /// <returns>The words.</returns>
    public virtual string GetOnly(string names) => $"Only {names}";

    /// <summary>Gets what a <see cref="DropZone"/> says when it does not take something and the app gives no reason.</summary>
    public virtual string NotTaken => "This does not go here";

    /// <summary>Gets the title of what stands in the place of a component that has failed.</summary>
    public virtual string PartHasFailed => "This part has failed";

    /// <summary>Gets the button that makes a failed component again.</summary>
    public virtual string TryAgain => "Try again";

    /// <summary>Gets what stands below a <see cref="BackgroundTask"/> that has done its work.</summary>
    public virtual string TaskIsDone => "Done";

    /// <summary>Gets what stands below a <see cref="BackgroundTask"/> that was canceled and has not ended yet.</summary>
    public virtual string TaskIsStopping => "Stopping";

    /// <summary>Gets what stands below a <see cref="BackgroundTask"/> that has ended because it was canceled.</summary>
    public virtual string TaskIsCanceled => "Canceled";

    /// <summary>Gets how long a <see cref="BackgroundTask"/> still takes. Nobody knows it exactly, so the words are not exact either.</summary>
    /// <param name="left">The time.</param>
    /// <returns>The text, such as "About 2 minutes left".</returns>
    public virtual string GetTimeLeft(TimeSpan left)
    {
        var (seconds, minutes) = (Math.Ceiling(left.TotalSeconds / 5) * 5, Math.Round(left.TotalMinutes));
        return seconds <= 5 ? "A few seconds left"
            : seconds < 60 ? string.Create(CultureInfo.InvariantCulture, $"About {seconds} seconds left")
            : minutes <= 1 ? "About 1 minute left"
            : minutes < 90 ? string.Create(CultureInfo.InvariantCulture, $"About {minutes} minutes left")
            : string.Create(CultureInfo.InvariantCulture, $"About {Math.Round(left.TotalHours)} hours left");
    }

    /// <summary>Gets the question of a window that the user closes while a <see cref="BackgroundTask"/> of it runs.</summary>
    /// <param name="name">The name of the task.</param>
    /// <returns>The text.</returns>
    public virtual string GetRunningTask(string name) => $"“{name}” is not done";

    /// <summary>Gets the same question while several tasks run.</summary>
    /// <param name="count">How many. The number stands at <c>{0}</c>.</param>
    /// <returns>The words.</returns>
    public virtual string GetRunningTasks(long count) => "{0} tasks are not done";

    /// <summary>Gets the answer that cancels the tasks and closes the window.</summary>
    public virtual string StopAndClose => "Stop and close";

    /// <summary>Gets the answer with which the window stays open and the tasks go on.</summary>
    public virtual string KeepRunning => "Keep open";

    /// <summary>Gets the text of <see cref="DialogButton.Ok"/>.</summary>
    public virtual string Ok => "OK";

    /// <summary>Gets the text of <see cref="DialogButton.Cancel"/>.</summary>
    public virtual string Cancel => "Cancel";

    /// <summary>Gets the text of <see cref="DialogButton.Save"/>.</summary>
    public virtual string Save => "Save";

    /// <summary>Gets the text of <see cref="DialogButton.Discard"/>.</summary>
    public virtual string Discard => "Discard";

    /// <summary>Gets the text of <see cref="DialogButton.Yes"/>.</summary>
    public virtual string Yes => "Yes";

    /// <summary>Gets the text of <see cref="DialogButton.No"/>.</summary>
    public virtual string No => "No";

    /// <summary>Gets the text of <see cref="DialogButton.Close"/>, and the name of the button of a <see cref="Controls.TitleBar"/> that closes the window.</summary>
    public virtual string Close => "Close";

    /// <summary>Gets the name of the button of a <see cref="Controls.LineChart"/> that shows all points again.</summary>
    public virtual string ShowAll => "Show all";

    /// <summary>Gets what a <see cref="Controls.MaskedInput"/> says when somebody has left it and a sign is missing.</summary>
    public virtual string Incomplete => "Something is missing";

    /// <summary>Gets what a screen reader says about a <see cref="Controls.CanvasNode"/> that the user can move.</summary>
    public virtual string MoveNode => "Alt and the arrows move it";

    /// <summary>Gets what a chart shows while it has no points.</summary>
    public virtual string NoData => "No data yet";

    /// <summary>Gets what takes a log to its newest line, beside <see cref="GetNewLines"/>.</summary>
    public virtual string ToTheEnd => "to the end";

    /// <summary>Gets how many lines have come into a log below what can be seen. The number stands at <c>{0}</c>, and a language can have several forms for it.</summary>
    /// <param name="count">The number.</param>
    /// <returns>The words.</returns>
    public virtual string GetNewLines(long count) => count == 1 ? "{0} new line" : "{0} new lines";

    /// <summary>Gets what a log shows where lines are missing, because they came faster than the application could take them. The number stands at <c>{0}</c>.</summary>
    /// <param name="count">The number.</param>
    /// <returns>The words.</returns>
    public virtual string GetDroppedLines(long count) => count == 1 ? "{0} line is missing. It came too fast." : "{0} lines are missing. They came too fast.";

    /// <summary>Gets what a screen reader says before a line of a log that has a color, or nothing for the other ones.</summary>
    /// <param name="severity">How much the line matters.</param>
    /// <returns>The word.</returns>
    public virtual string? GetSeverity(LogSeverity severity) => severity switch
    {
        LogSeverity.Warning => "Warning",
        LogSeverity.Error => "Error",
        LogSeverity.Critical => "Critical",
        _ => null,
    };

    /// <summary>Gets what a <see cref="CellGrid"/> says when somebody wants to change a cell in which nobody can write.</summary>
    /// <param name="cell">The name of the cell, such as B7.</param>
    public virtual string CellIsLocked(string cell) => $"{cell} cannot be changed.";

    /// <summary>Gets what a <see cref="CellGrid"/> says when something would go over a part of merged cells.</summary>
    public virtual string MergedCellsInTheWay => "Merged cells are in the way.";

    /// <summary>Gets what is wrong when somebody moves cells over hidden ones that are not empty.</summary>
    public virtual string HiddenCellsInTheWay => "Hidden cells with something in them are in the way.";

    /// <summary>Gets what a <see cref="CellGrid"/> says when what somebody pastes or moves goes beyond the last row or column.</summary>
    /// <param name="rows">How many rows it has.</param>
    /// <param name="columns">How many columns it has.</param>
    public virtual string NoRoomForCells(int rows, int columns) => $"There is no room for {rows} {(rows == 1 ? "row" : "rows")} and {columns} {(columns == 1 ? "column" : "columns")} here.";

    /// <summary>Gets what a <see cref="CellGrid"/> says when somebody wants to change more cells at once than it does.</summary>
    public virtual string TooManyCells => "These are too many cells at once.";

    /// <summary>Gets what a <see cref="CellGrid"/> says when somebody wants to change or to cut cells that are not loaded yet.</summary>
    public virtual string CellsAreLoading => "These cells are not loaded yet.";

    /// <summary>Gets what a <see cref="CellGrid"/> says when somebody copies cells that could not be loaded.</summary>
    public virtual string CellsNotLoaded => "These cells could not be loaded.";

    /// <summary>Gets the words for a visual: those that are the nearest to it. A run that asks runs again when they change.</summary>
    /// <param name="visual">The visual. One that is in no window yet has the English words, and one that goes to a part with other words has to ask again.</param>
    /// <returns>The words.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    public static UIStrings Of(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        return visual.Scope?.Strings ?? English;
    }

    /// <summary>Gets the name of a key as it stands on the keyboard, such as <c>Strg</c> for <c>Ctrl</c>. A Mac has signs for most keys, which need no name.</summary>
    /// <param name="name">
    /// The English name: <c>Ctrl</c>, <c>Alt</c>, <c>AltGr</c>, <c>Shift</c>, <c>Win</c>, <c>Super</c>, <c>Esc</c>, <c>Del</c>, <c>Ins</c>, <c>PgUp</c>,
    /// <c>PgDn</c>, or else the name in <see cref="Key"/>.
    /// </param>
    /// <returns>The name to show.</returns>
    public virtual string GetKeyName(string name) => name;
}

/// <summary>A word for a visual, as the source of a property. All visuals share one for each word.</summary>
internal sealed class WordAccessor(Func<UIStrings, string> get) : BindingAccessor<string>("Word", isReadOnly: true, isCorrected: false)
{
    public Binding<string> For(Visual visual) => new(visual, this);

    public override string GetValue(object owner) => get(UIStrings.Of((Visual)owner));

    public override void SetValue(object owner, string value) => throw new NotSupportedException("A word of the framework comes from UIStrings.");
}
