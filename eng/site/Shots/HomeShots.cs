// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Shots;

/// <summary>The code on the front page, with its picture.</summary>
internal static class HomeShots
{
    public static IEnumerable<Shot> All => [new Shot<bool>("bill", static () => (CreateBill(), true), static (_, _) => { }) { Size = new SizeF64(380, 290), Widths = [380, 760] }];

    private static Window CreateBill()
    {
        var bill = new State<double>(86.40);
        var people = new State<int>(4);
        return new Window("Share a bill")
        {
            Content = new VStack(
                new TextBlock(() => $"{bill.Value / people.Value:0.00} each")
                    .Kind(TextKind.Display),
                new TextBlock(() => $"The bill is {bill.Value:0.00}"),
                new Slider(bill)
                    { Name = "Bill", Maximum = 200, Step = .1, Width = 300 },
                new HStack(
                    new Button("One less").Click(() => people.Value--)
                        .IsEnabled(() => people.Value > 1),
                    new TextBlock(() => $"{people.Value} people"),
                    new Button("One more").Primary().Click(() => people.Value++))
                    .Spacing(12))
                .Spacing(16).Padding(24),
        };
    }
}
