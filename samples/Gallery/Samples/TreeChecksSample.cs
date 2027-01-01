// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>What an installer puts on the disk. A box counts for all that is in it, and the sum follows.</summary>
internal static partial class TreeChecksSample
{
    public static Visual Create()
    {
        BindableList<Feature> features =
        [
            new("Studio", Icons.Faders, ThemeColor.Chart1, "Record, cut and mix")
            {
                Parts =
                {
                    new("Recorder and mixer", Icons.Microphone, 420) { IsOn = true },
                    new("Instruments", Icons.Headphones)
                    {
                        Parts =
                        {
                            new("Grand piano", Icons.Piano, 2_860) { IsOn = true },
                            new("String quartet", Icons.Note, 1_940),
                            new("Drum machines", Icons.Metronome, 310) { IsOn = true },
                            new("Church organ", Icons.Sound, 3_400),
                        },
                    },
                    new("Effects", Icons.Wave) { Parts = { new("Echo and room", Icons.Repeat, 85) { IsOn = true }, new("Old tape", Icons.Record, 40) { IsOn = true } } },
                },
            },
            new("Audio plug-ins", Icons.Plug, ThemeColor.Chart2, "The same effects in another program")
            {
                Parts = { new("VST3", Icons.Plug, 96), new("CLAP", Icons.Plug, 94) },
            },
            new("Help", Icons.Book, ThemeColor.Chart3) { Parts = { new("Guide", Icons.Book, 18) { IsOn = true }, new("Videos", Icons.Video, 1_250) } },
        ];
        var tree = new TreeView<Feature, Feature>(features, static f => f, static f => f.Parts.Count > 0 ? f.Parts : TreeItems<Feature>.None)
        {
            Name = "Features",
            ItemText = static f => f.Name,
            ItemDetail = static f => f.Detail,
            ItemEnd = static f => $"{(f.Parts.Count > 0 ? f.ChosenSize : f.Size):N0} MB",
            ItemIcon = static f => f.Icon,
            ItemIconColor = static f => f.Hue,
            Checks = new TreeChecks<Feature>(static f => f.IsChosen, static (f, isOn) => f.Choose(isOn)),
            ShowsLines = true,
            Height = 400,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        tree.Expanded.SetAll();

        const int Free = 9_000;
        int GetSum() => features.Sum(static f => f.ChosenSize);
        return new VStack(
            tree,
            new Meter { Name = "Room on the disk", Color = ThemeColor.Accent, Maximum = Free, FaultFrom = Free, HorizontalAlignment = HorizontalAlignment.Stretch }.Value(() => GetSum()),
            new TextBlock(() => $"{GetSum():N0} MB of {Free:N0} MB free").Color(() => GetSum() > Free ? ThemeColor.FaultInk : ThemeColor.InkSoft)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private sealed partial class Feature(string name, IconData icon, ThemeColor hue = default, string? detail = null)
    {
        private readonly int _size;

        public Feature(string name, IconData icon, int size) : this(name, icon) => _size = size;

        public string Name => name;

        public IconData Icon => icon;

        public ThemeColor Hue => hue;

        public string? Detail => detail;

        public BindableList<Feature> Parts { get; } = [];

        [Bindable]
        public partial bool IsOn { get; set; }

        public int Size => _size;

        public int ChosenSize => Parts.Count == 0 ? IsOn ? _size : 0 : Parts.Sum(static part => part.ChosenSize);

        /// <summary>Gets whether all parts are on, or none, or <see langword="null"/> for some.</summary>
        public bool? IsChosen => Parts.Count == 0 ? IsOn
            : Parts.All(static part => part.IsChosen == true) ? true
            : Parts.All(static part => part.IsChosen == false) ? false
            : null;

        public void Choose(bool isOn)
        {
            IsOn = isOn;
            foreach (var part in Parts)
            {
                part.Choose(isOn);
            }
        }
    }
}
