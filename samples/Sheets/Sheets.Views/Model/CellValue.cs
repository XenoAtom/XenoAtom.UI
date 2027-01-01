// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Sheets.Model;

/// <summary>What a value is.</summary>
public enum CellValueKind
{
    /// <summary>Nothing.</summary>
    Empty,

    /// <summary>A number. A date is one too: the days since the end of 1899, as in other spreadsheets.</summary>
    Number,

    /// <summary>A text.</summary>
    Text,

    /// <summary>TRUE or FALSE.</summary>
    Truth,

    /// <summary>A formula that has no result.</summary>
    Error,
}

/// <summary>Why a formula has no result.</summary>
/// <param name="Code">The short sign in the cell.</param>
/// <param name="Reason">What is wrong, in a sentence.</param>
public sealed record CellError(string Code, string Reason)
{
    /// <summary>A division by zero.</summary>
    public static CellError Division { get; } = new("#DIV/0!", "This divides by zero, or by an empty cell.");

    /// <summary>A reference to a cell or a sheet that is no longer there.</summary>
    public static CellError Reference { get; } = new("#REF!", "This refers to cells that do not exist any more.");

    /// <summary>A number that is too large, or that there is none for, such as the root of -1.</summary>
    public static CellError Number { get; } = new("#NUM!", "There is no such number.");

    /// <summary>Something that is no number where one is needed.</summary>
    public static CellError NoNumber(string text) => new("#VALUE!", $"\u201c{text}\u201d is not a number.");

    /// <summary>Several cells where one value is needed.</summary>
    public static CellError NoRange { get; } = new("#VALUE!", "One value is needed here, and this has several cells.");

    /// <summary>A sheet that does not exist.</summary>
    public static CellError NoSheet(string name) => new("#REF!", $"There is no sheet \u201c{name}\u201d.");

    /// <summary>Cells that need each other.</summary>
    /// <param name="path">The way around, such as B2, C4 and B2 again.</param>
    public static CellError Circle(string path) => new("#CIRCLE!", $"These cells need each other: {path}.");
}

/// <summary>The value of a cell.</summary>
public readonly struct CellValue : IEquatable<CellValue>
{
    private static readonly object s_number = new();
    private static readonly object s_truth = new();

    // A sign for a number and a truth, or the text, or the error. So a value has 16 bytes.
    private readonly object? _object;
    private readonly double _number;

    private CellValue(object? value, double number) => (_object, _number) = (value, number);

    /// <summary>Gets what it is.</summary>
    public CellValueKind Kind => _object switch
    {
        null => CellValueKind.Empty,
        string => CellValueKind.Text,
        CellError => CellValueKind.Error,
        var sign => ReferenceEquals(sign, s_number) ? CellValueKind.Number : CellValueKind.Truth,
    };

    /// <summary>Gets the number, or 1 for TRUE, and 0 for everything else.</summary>
    public double Number => _number;

    /// <summary>Gets the text, or <see langword="null"/> when it is none.</summary>
    public string? Text => _object as string;

    /// <summary>Gets what is wrong, or <see langword="null"/>.</summary>
    public CellError? Error => _object as CellError;

    /// <summary>Gets whether it is nothing.</summary>
    public bool IsEmpty => _object is null;

    /// <summary>Makes a number.</summary>
    public static implicit operator CellValue(double number)
        => double.IsFinite(number) ? new CellValue(s_number, number == 0 ? 0 : number) : CellError.Number;

    /// <summary>Makes a text.</summary>
    public static implicit operator CellValue(string text) => new(text, 0);

    /// <summary>Makes a truth.</summary>
    public static implicit operator CellValue(bool truth) => new(s_truth, truth ? 1 : 0);

    /// <summary>Makes an error.</summary>
    public static implicit operator CellValue(CellError error) => new(error, 0);

    /// <summary>Compares two values.</summary>
    public static bool operator ==(CellValue left, CellValue right) => left.Equals(right);

    /// <summary>Compares two values.</summary>
    public static bool operator !=(CellValue left, CellValue right) => !left.Equals(right);

    /// <inheritdoc/>
    public bool Equals(CellValue other) => _number.Equals(other._number) && Equals(_object, other._object);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is CellValue other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_object, _number);

    /// <summary>Gets the value as formulas write it, such as for <c>&amp;</c>.</summary>
    public override string ToString() => Kind switch
    {
        CellValueKind.Number => _number.ToString("0.###############", System.Globalization.CultureInfo.CurrentCulture),
        CellValueKind.Text => Text!,
        CellValueKind.Truth => _number != 0 ? "TRUE" : "FALSE",
        CellValueKind.Error => Error!.Code,
        _ => "",
    };
}
