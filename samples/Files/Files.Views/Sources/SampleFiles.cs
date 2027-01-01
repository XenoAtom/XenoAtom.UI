// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Pictures;

namespace Files.Sources;

/// <summary>
/// What is on the practice disk: the folder of somebody with pictures, music, films, documents and a small program, and a stick. Nobody has to show their own files to try the app. All of it is made
/// here, and the dates are counted from now on.
/// </summary>
internal static class SampleFiles
{
    /// <summary>The folder of the user on the disk.</summary>
    public const string Home = "Ada";

    private const long Megabyte = 1_000_000;
    private const long Gigabyte = 1000 * Megabyte;

    /// <summary>Fills an empty disk.</summary>
    /// <param name="disk">The disk.</param>
    /// <param name="time">The clock.</param>
    public static void Fill(PracticeFiles disk, TimeProvider time)
    {
        disk.Main.Capacity = 250 * Gigabyte;
        var writer = new Writer(disk, TimeZoneInfo.ConvertTime(time.GetUtcNow(), time.LocalTimeZone).DateTime, time.LocalTimeZone);
        AddDocuments(writer);
        AddPictures(writer);
        AddMusic(writer);
        AddFilms(writer);
        AddDownloads(writer);
        AddCode(writer);
        AddSystem(writer);

        // Written last, because each file in a folder gives the folder another date.
        writer.FinishFolders();
        var root = PracticeFiles.Root;
        var home = Path.Join(root, Home);
        disk.Places.Clear();
        disk.Places.AddRange(
        [
            new FilePlace(home, Home, PlaceKind.Home),
            new FilePlace(Path.Join(home, "Desktop"), "Desktop", PlaceKind.Desktop),
            new FilePlace(Path.Join(home, "Documents"), "Documents", PlaceKind.Documents),
            new FilePlace(Path.Join(home, "Downloads"), "Downloads", PlaceKind.Downloads),
            new FilePlace(Path.Join(home, "Pictures"), "Pictures", PlaceKind.Pictures),
            new FilePlace(Path.Join(home, "Music"), "Music", PlaceKind.Music),
            new FilePlace(Path.Join(home, "Films"), "Films", PlaceKind.Films),
            new FilePlace(root, "Practice disk", PlaceKind.Disk),
            new FilePlace(Path.Join(root, "Stick"), "Stick", PlaceKind.Disk),
        ]);
    }

    private static void AddDocuments(Writer writer)
    {
        writer.Text("Desktop/Read me first.txt", 0, "08:15", """
            This disk is only played. It is in memory, and all that you do with it is gone when the app ends.

            Try to copy, to move and to delete, and take it back with Ctrl+Z. Open a folder in a new tab with the
            middle button, put two folders side by side, or give one a color.

            The stick is a disk of its own, so a move to it is a copy first. There is not much room on it.
            """);
        writer.Text("Desktop/To do.txt", 0, "11:02", "- water the tomatoes\n- call the school\n- print the boarding pass\n- choose ten pictures for the calendar\n");
        writer.File("Desktop/Boarding pass.pdf", 1, "19:40", 212_480);
        writer.File("Desktop/Map of the old town.pdf", 3, "10:12", 4 * Megabyte + 318_000);
        writer.Text("Documents/Letters/Garden.txt", 2, "09:30", "Dear Grace,\n\nthe tomatoes are red at last. Come on Sunday, and bring a basket.\n\nWe will be twelve at the table, so the long bench has to go outside. If it rains, we eat in the barn as last year, and nobody will mind.\n\nYours,\nAda\n");
        writer.Text("Documents/Letters/To the school.txt", 9, "07:55", "Good morning,\n\nMika has a cold and stays at home today and tomorrow.\n\nKind regards\nAda\n");
        writer.File("Documents/Letters/Contract of the flat.pdf", 118, "16:21", 1_843_200);
        string[] months = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
        for (var i = 0; i < months.Length; i++)
        {
            writer.File($"Documents/Invoices/{i + 1:00} {months[i]}.pdf", 12 + ((months.Length - 1 - i) * 30), "18:00", 84_000 + (i * i * 3_517));
        }

        writer.File("Documents/Budget.xlsx", 1, "21:18", 48_640);
        writer.File("Documents/Talk about kettles.pptx", 4, "15:44", 18 * Megabyte + 420_000);
        writer.File("Documents/Travel plan.docx", 6, "12:05", 386_048);
        writer.File("Documents/Manual of the camera.pdf", 240, "09:00", 22 * Megabyte + 710_000);
        writer.Text("Documents/Recipe for bread.txt", 16, "17:32", "500 g flour\n350 g water\n10 g salt\n3 g yeast\n\nMix, and leave it alone for a night. Fold it twice in the morning, and bake it for 45 minutes at 240 °C.\n");
        writer.Text("Documents/Books to read.md", 33, "22:41", "# Books to read\n\n- A house by the sea\n- The slow kettle\n- Letters from the garden\n");
        writer.Text("Documents/Birthdays.csv", 61, "08:08", "name,day\nGrace,9 December\nMika,14 March\nEdsger,11 May\n");
    }

    private static void AddPictures(Writer writer)
    {
        for (var i = 0; i < SamplePhoto.All.Length; i++)
        {
            var photo = SamplePhoto.All[i];
            var folder = photo.Name switch
            {
                "Turbine" or "Spillway" => "Pictures/Power stations",
                "Autumn stream" or "Wind farm" => "Pictures/Water",
                _ => "Pictures",
            };
            var (day, clock) = i switch
            {
                < 6 => (0, $"{12 - i}:{7 + (i * 9):00}"),
                < 9 => (1, $"{18 - i}:{(i * 13) % 60:00}"),
                < 14 => (i - 6, $"17:{(i * 7) % 60:00}"),
                _ => (20 + (i * 11), $"15:{(i * 17) % 60:00}"),
            };
            writer.Picture($"{folder}/{photo.Name}.jpg", day, clock, photo);
        }

        writer.File("Pictures/Balloons over the valley.mp4", 0, "10:31", 412 * Megabyte);
        writer.File("Pictures/Waves.mov", 5, "18:20", 96 * Megabyte);
    }

    private static void AddMusic(Writer writer)
    {
        (string Name, string[] Songs)[] albums =
        [
            ("Kettle songs", ["First steam", "Copper", "Waiting for tea", "Lid", "Whistle", "Low flame", "The last cup"]),
            ("Night train", ["Platform nine", "Rails", "A window at two", "Tunnel", "Dining car", "Border", "Morning in the station", "Home"]),
        ];
        var seed = 0;
        foreach (var (album, songs) in albums)
        {
            for (var i = 0; i < songs.Length; i++)
            {
                seed++;
                writer.Sound($"Music/{album}/{i + 1:00} {songs[i]}.wav", 14 * seed, "20:10", seed, seconds: 128 + (seed * 53 % 140));
            }
        }

        writer.Sound("Music/Idea in the kitchen.wav", 0, "07:48", 41, seconds: 47);
        writer.Sound("Music/Rain on the roof.wav", 8, "23:12", 42, seconds: 185);
        writer.File("Music/Radio of last week.mp3", 7, "19:00", 58 * Megabyte + 400_000);
    }

    private static void AddFilms(Writer writer)
    {
        (string Name, int Day, long Size)[] films =
        [
            ("Holiday by the sea.mp4", 11, 8 * Gigabyte + (340 * Megabyte)),
            ("Mika learns to ride.mov", 3, 2 * Gigabyte + (115 * Megabyte)),
            ("The wedding.mp4", 420, 14 * Gigabyte + (702 * Megabyte)),
            ("Trains.mkv", 95, 6 * Gigabyte + (90 * Megabyte)),
            ("Garden in fast motion.mp4", 25, 1 * Gigabyte + (480 * Megabyte)),
        ];
        foreach (var (name, day, size) in films)
        {
            writer.File($"Films/{name}", day, "21:30", size);
        }

        writer.File("Films/From the archive/Grandmother 1962.mp4", 800, "12:00", 3 * Gigabyte + (870 * Megabyte));
        writer.File("Films/From the archive/The old house.avi", 800, "12:20", 2 * Gigabyte + (240 * Megabyte));
    }

    private static void AddDownloads(Writer writer)
    {
        writer.File("Downloads/Kettle 2.1.dmg", 0, "09:12", 84 * Megabyte + 200_000);
        writer.File("Downloads/Ticket for the concert.pdf", 0, "08:40", 156_672);
        writer.Picture("Downloads/Wallpaper.jpg", 1, "20:55", SamplePhoto.NorthernLight);
        writer.File("Downloads/Fonts for the poster.zip", 1, "14:31", 12 * Megabyte + 90_000);
        writer.File("Downloads/Talk on type.mp4", 4, "22:02", 734 * Megabyte);
        writer.File("Downloads/Sheet music.pdf", 5, "16:48", 2 * Megabyte + 480_000);
        writer.File("Downloads/Weather of ten years.csv", 13, "11:11", 38 * Megabyte + 512_000);
        writer.File("Downloads/Map of the lake.zip", 34, "10:20", 210 * Megabyte);
        writer.File("Downloads/Setup of the printer.pkg", 88, "13:13", 146 * Megabyte + 800_000);
    }

    private static void AddCode(Writer writer)
    {
        writer.Text("Documents/Kettle/readme.md", 6, "10:00", "# Kettle\n\nA small program that says when the water boils.\n\n## How it works\n\nA sensor tells the temperature twice in a second, and at 100 °C the bell rings.\n");
        writer.Text("Documents/Kettle/Kettle.cs", 0, "13:20", """
            namespace Kettle;

            /// <summary>Rings a bell when the water boils.</summary>
            public sealed class Kettle(ISensor sensor, IBell bell)
            {
                public async Task WatchAsync(CancellationToken cancellationToken = default)
                {
                    while (sensor.Temperature < 100)
                    {
                        await Task.Delay(500, cancellationToken);
                    }

                    bell.Ring();
                }
            }

            """);
        writer.Text("Documents/Kettle/Program.cs", 2, "18:09", "using Kettle;\n\nvar kettle = new Kettle.Kettle(new Thermometer(\"/dev/thermo0\"), new Bell(volume: 7));\nawait kettle.WatchAsync();\nConsole.WriteLine(\"Tea!\");\n");
        writer.Text("Documents/Kettle/Kettle.csproj", 40, "09:09", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <OutputType>Exe</OutputType>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        writer.Text("Documents/Kettle/limits.json", 21, "16:16", "{\n  \"least\": 20,\n  \"most\": 100,\n  \"bell\": { \"volume\": 7, \"times\": 3 }\n}\n");
        writer.Text("Documents/Kettle/.editorconfig", 40, "09:10", "root = true\n");
        writer.Picture("Documents/Kettle/Cover.jpg", 21, "16:40", SamplePhoto.All.Single(static photo => photo.Name == "Breaking wave"));
        writer.File("Documents/Kettle/kettle 2.1.zip", 1, "17:17", 3 * Megabyte + 48_128);
    }

    private static void AddSystem(Writer writer)
    {
        // Beside the folder of the user, as on each disk.
        var disk = writer.Disk;
        disk.AddFolder("Shared");
        disk.AddFile("Shared/Backup of the old computer.zip", 48 * Gigabyte + (300 * Megabyte), writer.GetDate(300, "04:00"));
        disk.AddFile("Shared/Photos of the club.zip", 6 * Gigabyte + (442 * Megabyte), writer.GetDate(45, "12:12"));
        disk.AddDisk("Stick").Capacity = 16 * Gigabyte;
        disk.AddFile("Stick/Films for the train/Trains.mkv", 6 * Gigabyte + (90 * Megabyte), writer.GetDate(20, "08:00"));
        disk.AddFile("Stick/Films for the train/Lighthouse.mkv", 4 * Gigabyte + (210 * Megabyte), writer.GetDate(21, "08:00"));
        disk.AddFile("Stick/Slides.pdf", 9 * Megabyte + 200_000, writer.GetDate(4, "16:00"));
        disk.Write("Stick/Read me.txt", "This stick belongs to Ada. Please give it back.\n");
    }

    /// <summary>Writes into the folder of the user, with dates that are counted from now on.</summary>
    private sealed class Writer(PracticeFiles disk, DateTime now, TimeZoneInfo zone)
    {
        // The newest date in each folder.
        private readonly Dictionary<string, DateTime> _folders = [];

        public PracticeFiles Disk => disk;

        /// <summary>Gets a time some days ago, and never one that is still to come.</summary>
        public DateTime GetDate(int day, string clock)
        {
            var date = now.Date.AddDays(-day) + TimeOnly.Parse(clock, System.Globalization.CultureInfo.InvariantCulture).ToTimeSpan();
            while (date > now)
            {
                // Early in the morning, what is from today would be from tomorrow.
                date -= (date - now) + TimeSpan.FromMinutes(1 + (date.Minute % 7));
            }

            // One hour in the year is not there on the clock.
            return TimeZoneInfo.ConvertTimeToUtc(zone.IsInvalidTime(date) ? date.AddHours(1) : date, zone);
        }

        public void File(string path, int day, string clock, long size)
        {
            disk.AddFile(Get(path), size);
            SetDate(path, day, clock);
        }

        public void Text(string path, int day, string clock, string text)
        {
            // The sizes of the sample files and the space left on the disk must not depend on the checkout.
            disk.Write(Get(path), text.ReplaceLineEndings("\n"));
            SetDate(path, day, clock);
        }

        public void Picture(string path, int day, string clock, SamplePhoto photo)
        {
            // The disk needs the length now. The reader on a worker thread asks for the bytes later.
            using var file = Open();
            disk.AddFile(Get(path), file.Length, (position, part) =>
            {
                using var stream = Open();
                stream.Position = position;
                stream.ReadExactly(part);
            }, photo.Description);
            SetDate(path, day, clock);

            Stream Open() => typeof(SampleFiles).Assembly.GetManifestResourceStream(photo.Path) ?? throw new FileNotFoundException(photo.Path);
        }

        public void Sound(string path, int day, string clock, int seed, int seconds)
        {
            disk.AddFile(Get(path), SampleSounds.GetSize(seconds), SampleSounds.Create(seed, seconds));
            SetDate(path, day, clock);
        }

        /// <summary>Gives each folder the date of the newest file in it.</summary>
        public void FinishFolders()
        {
            foreach (var (folder, date) in _folders)
            {
                disk.SetNode(folder, modified: date);
            }
        }

        private static string Get(string path) => $"{Home}/{path}";

        private void SetDate(string path, int day, string clock)
        {
            var date = GetDate(day, clock);
            disk.SetNode(Get(path), modified: date);
            for (var folder = Get(path); (folder = folder[..Math.Max(0, folder.LastIndexOf('/'))]).Length > 0;)
            {
                _folders[folder] = _folders.TryGetValue(folder, out var newest) && newest > date ? newest : date;
            }
        }
    }
}
