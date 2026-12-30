// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using Settings.Sources;
using XenoAtom.Drawing.Text;

namespace Settings.Tests;

/// <summary>A letter that is in no font of the tests comes from a font of the computer, and then the pictures are others on each one.</summary>
[TestClass]
public sealed class FontTests
{
    [TestMethod]
    public void EachLetterOfTheWordsAndSchemas_IsInAFontOfTheTests()
    {
        var assembly = typeof(FontTests).Assembly;
        FontFace[] faces = [Load("Recursive.ttf"), Load("NotoSansHebrew.ttf")];
        var texts = assembly.GetManifestResourceNames().Where(static name => name.StartsWith("Words/", StringComparison.Ordinal)).Select(name => (Name: name, Text: Read(name)))
            .Concat(new[] { "look", "gallery", "practice.machine", "practice.network", "practice.display", "practice.backup" }.Select(static name => (Name: name, Text: Schemas.Read(name))))
            .ToArray();
        Assert.HasCount(8, texts);
        var missing = texts.SelectMany(static text => text.Text.EnumerateRunes().Distinct().Select(rune => (text.Name, Rune: rune)))
            .Where(letter => !Rune.IsControl(letter.Rune) && !faces.Any(face => face.HasCharacter(letter.Rune.Value)))
            .Select(static letter => $"{letter.Name}: {letter.Rune} (U+{letter.Rune.Value:X4})");
        Assert.AreEqual("", string.Join('\n', missing));

        FontFace Load(string name)
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            return FontFace.Load(stream);
        }

        string Read(string name)
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            return reader.ReadToEnd();
        }
    }
}
