// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Reactive;

namespace Sheets.Model;

/// <summary>A document with sheets, and everything that somebody has done to it.</summary>
public sealed class Workbook
{
    private readonly BindableList<Sheet> _sheets = [];
    private readonly TimeProvider _time;
    private readonly Calculator _calculator;

    /// <summary>Initializes a new instance of the <see cref="Workbook"/> class without a sheet.</summary>
    /// <param name="time">Tells which day it is.</param>
    public Workbook(TimeProvider time)
    {
        _time = time;
        _calculator = new Calculator(this);
        History = new BookHistory();
        Today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
    }

    /// <summary>Gets the sheets, in the order of their tabs.</summary>
    public IReadOnlyList<Sheet> Sheets => _sheets;

    /// <summary>Gets what can be taken back.</summary>
    public BookHistory History { get; }

    /// <summary>Gets the day for the formulas.</summary>
    public DateOnly Today { get; private set; }

    /// <summary>Gets how many formulas the last change has calculated.</summary>
    public int LastCalculated => _calculator.LastCount;

    internal Calculator Calculator => _calculator;

    internal BindableList<Sheet> SheetList => _sheets;

    /// <summary>Finds a sheet by its name.</summary>
    /// <param name="name">The name, in any case, or <see langword="null"/> for the own one.</param>
    /// <param name="own">The sheet of the formula.</param>
    public Sheet? FindSheet(string? name, Sheet own)
    {
        if (name is null)
        {
            return own;
        }

        using var untracked = Run.Untracked();
        foreach (var sheet in _sheets)
        {
            if (string.Equals(sheet.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return sheet;
            }
        }

        return null;
    }

    /// <summary>Gets why a sheet cannot have a name, or <see langword="null"/>.</summary>
    /// <param name="name">The name.</param>
    /// <param name="sheet">The sheet that gets it, or <see langword="null"/> for a new one.</param>
    public string? CheckName(string name, Sheet? sheet)
        => name.Trim() is not { Length: > 0 } text ? "A sheet needs a name."
            : text.Length > 60 ? "This name is too long for a tab."
            : text.Any(char.IsControl) ? "A name has one line."
            : _sheets.Any(other => !ReferenceEquals(other, sheet) && string.Equals(other.Name, text, StringComparison.OrdinalIgnoreCase)) ? "Another sheet has this name."
            : null;

    /// <summary>Gets a name that no sheet has yet.</summary>
    /// <param name="wanted">The name, which gets a number when there is one already.</param>
    public string GetFreeName(string wanted)
    {
        var name = wanted;
        for (var i = 2; CheckName(name, null) is not null; i++)
        {
            name = string.Create(CultureInfo.InvariantCulture, $"{wanted} {i}");
        }

        return name;
    }

    /// <summary>Begins a step that somebody can take back as a whole.</summary>
    /// <param name="name">What it does, for the command that takes it back, such as Paste.</param>
    public BookEdit Edit(string name) => new(this, name);

    /// <summary>Looks at the clock. On another day the formulas with TODAY are calculated again.</summary>
    public void UpdateToday()
    {
        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        if (today != Today)
        {
            Today = today;
            _calculator.RunVolatile();
        }
    }
}
