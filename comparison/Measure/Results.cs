// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Measure;

/// <summary>Keeps all numbers, writes each one into a file, and prints the medians.</summary>
internal sealed class Results(TextWriter writer, string renderer)
{
    private readonly Dictionary<(string Measure, string Unit), Dictionary<string, List<double>>> _values = [];

    public void Add(int round, string app, string measure, string unit, params ReadOnlySpan<double> values)
    {
        if (!_values.TryGetValue((measure, unit), out var apps))
        {
            _values.Add((measure, unit), apps = []);
        }

        if (!apps.TryGetValue(app, out var all))
        {
            apps.Add(app, all = []);
        }

        foreach (var value in values)
        {
            all.Add(value);
        }

        writer.WriteLine(string.Join(';', round.ToString(CultureInfo.InvariantCulture), app, renderer, measure, unit,
            string.Join(' ', values.ToArray().Select(static v => v.ToString("0.###", CultureInfo.InvariantCulture)))));
        writer.Flush();
    }

    public void Print()
    {
        var names = _values.Values.SelectMany(static a => a.Keys).Distinct().ToArray();
        Console.WriteLine();
        Console.WriteLine($"| {renderer} | {string.Join(" | ", names)} |");
        Console.WriteLine($"| :--- |{string.Concat(names.Select(static _ => " ---: |"))}");
        foreach (var ((measure, unit), apps) in _values)
        {
            var cells = names.Select(name => apps.TryGetValue(name, out var values) ? Describe(values) : "–");
            Console.WriteLine($"| {measure}, {unit} | {string.Join(" | ", cells)} |");
        }
    }

    // The median, and between which values the middle 80 % are.
    private static string Describe(List<double> values)
    {
        var sorted = values.Where(static v => !double.IsNaN(v)).Order().ToArray();
        var missing = values.Count - sorted.Length;
        var text = sorted.Length == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $"{At(sorted, .5):0.##} ({At(sorted, .1):0.##} to {At(sorted, .9):0.##})");
        return missing == 0 ? text : $"{text} {missing} of {values.Count} not seen";
    }

    private static double At(double[] sorted, double share)
    {
        var place = share * (sorted.Length - 1);
        var index = (int)place;
        return index + 1 < sorted.Length ? sorted[index] + ((sorted[index + 1] - sorted[index]) * (place - index)) : sorted[index];
    }
}
