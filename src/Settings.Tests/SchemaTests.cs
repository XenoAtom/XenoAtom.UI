// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Settings.Model;
using Settings.Words;

namespace Settings.Tests;

/// <summary>The app reads what a service says about its settings, and does not fall over what it does not know.</summary>
[TestClass]
public sealed class SchemaTests
{
    [TestMethod]
    public void SchemaOfMelody_HasEachKind()
    {
        var schema = SettingsSchema.Parse(MelodySchemas.All);
        Assert.AreEqual("test.all", schema.Name);
        Assert.AreEqual(SettingRisk.None, schema.Risk);
        Assert.AreEqual("isOn Boolean, mode Choice, count Integer, zone Text?, servers List, account Text?, password Secret?, cards Dictionary, server Text",
            string.Join(", ", schema.Root.Members.Select(static node => $"{node.Name} {node.Shape}{(node.CanBeNull ? "?" : "")}")));
        var (mode, password, cards) = (schema.Root.Members[1], schema.Root.Members[6], schema.Root.Members[7]);
        Assert.AreEqual("With care.", mode.Choices[1].Description);
        Assert.AreEqual("account", password.BelongsTo.Single());
        Assert.AreEqual("cards/*/address", cards.Members.Single().Pattern);
    }

    [TestMethod]
    [DataRow("""{"type":"tensor"}""")]
    [DataRow("""{"type":["string","integer"]}""")]
    [DataRow("""{"type":"array","items":{"type":"object"}}""")]
    [DataRow("""{"type":"array"}""")]
    [DataRow("""{"type":"object","additionalProperties":{"type":"object","properties":{"deep":{"type":"object","additionalProperties":{"type":"object","properties":{"a":{"type":"string"}}}}}}}""")]
    [DataRow("""{}""")]
    [DataRow("""true""")]
    public void TypeOfALaterVersion_CanBeSeenAndNotChanged(string property)
    {
        var schema = SettingsSchema.Parse($$"""{"title":"a","x-risk":"LosesMind","properties":{"new": {{property}} } }""");
        Assert.AreEqual(SettingShape.Unknown, schema.Root.Members.Single().Shape);
        Assert.AreEqual(SettingRisk.Unknown, schema.Risk);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("[]")]
    [DataRow("""{"title":"a"}""")]
    [DataRow("""{"properties":{}}""")]
    public void SomethingElse_IsRefused(string json) => Assert.ThrowsExactly<FormatException>(() => SettingsSchema.Parse(json));

    [TestMethod]
    [DataRow(TextFormat.IPAddress, "FD00::1", "fd00::1")]
    [DataRow(TextFormat.IPAddress, "10.1", null)]
    [DataRow(TextFormat.IPv4Address, " 10.0.0.1 ", "10.0.0.1")]
    [DataRow(TextFormat.IPv4Address, "fd00::1", null)]
    [DataRow(TextFormat.IPv4Prefix, "192.168.1.50/24", "192.168.1.50/24")]
    [DataRow(TextFormat.IPv4Prefix, "192.168.1.0/24", null, DisplayName = "The network itself")]
    [DataRow(TextFormat.IPv4Prefix, "192.168.1.255/24", null, DisplayName = "All machines")]
    [DataRow(TextFormat.IPv4Prefix, "192.168.1.255/32", "192.168.1.255/32")]
    [DataRow(TextFormat.IPv4Prefix, "192.168.1.50/33", null)]
    [DataRow(TextFormat.IPv4Prefix, "127.0.0.1/8", null)]
    [DataRow(TextFormat.HostAndPort, "Time.Example.com:123", "time.example.com:123")]
    [DataRow(TextFormat.HostAndPort, "[FD00::1]:123", "[fd00::1]:123")]
    [DataRow(TextFormat.HostAndPort, "fe80::1%eth0", "fe80::1%eth0")]
    [DataRow(TextFormat.HostAndPort, "a:70000", null)]
    [DataRow(TextFormat.HostAndPort, "[fd00::1", null)]
    [DataRow(TextFormat.HostAndPort, "a..b", null)]
    [DataRow(TextFormat.HardwareAddress, "52-54-00-12-34-AB", "52:54:00:12:34:ab")]
    [DataRow(TextFormat.HardwareAddress, "52:54:00:12:34", null)]
    [DataRow(TextFormat.MachineName, "Cedar-2", "cedar-2")]
    [DataRow(TextFormat.MachineName, "-cedar", null)]
    [DataRow(TextFormat.MachineName, "localhost", null)]
    [DataRow(TextFormat.TimeZone, "Europe/Paris", "Europe/Paris")]
    [DataRow(TextFormat.TimeZone, "../etc", null)]
    [DataRow(TextFormat.Any, " a ", " a ")]
    public void Texts_AreReadAsMelodyDoes(TextFormat format, string text, string? expected) => Assert.AreEqual(expected, TextFormats.Normalize(format, text));

    [TestMethod]
    public void FormatOfALaterVersion_IsAnyText()
    {
        Assert.AreEqual(TextFormat.Any, TextFormats.Parse("PostalCode"));
        Assert.AreEqual(TextFormat.Any, TextFormats.Parse("3"));
        Assert.AreEqual(TextFormat.Any, TextFormats.Parse(null));
        Assert.AreEqual(TextFormat.IPAddress, TextFormats.Parse("IPAddress"));
    }

    [TestMethod]
    public void EqualValues_HaveOneText()
    {
        Assert.AreEqual("1", SettingJson.Normalize("1.0"));
        Assert.AreEqual("150", SettingJson.Normalize("1.5e2"));
        Assert.AreEqual("""["a",1,{"b":null}]""", SettingJson.Normalize(""" [ "\u0061" , 1.00, { "b" : null } ] """));
    }

    [TestMethod]
    [DataRow("nameServers", "Name servers")]
    [DataRow("DNSServer", "DNS server")]
    [DataRow("isOn", "Is on")]
    [DataRow("address", "Address")]
    public void NameWithoutATitle_IsWrittenForPeople(string name, string expected) => Assert.AreEqual(expected, SettingsWords.MakeTitle(name));

    [TestMethod]
    public void Numbers_AreCheckedInTheCultureOfTheUser()
    {
        var node = new SettingNode { Shape = SettingShape.Number, Minimum = .5m, Maximum = 10, CanBeNull = true };
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            // What somebody writes is a text. What comes from a source is a number.
            Assert.IsNull(SettingRules.Check(node, "\"4,5\"", SettingsWords.English, out var value));
            Assert.AreEqual("4.5", value);
            Assert.IsNull(SettingRules.Check(node, "4.5", SettingsWords.English, out _));
            Assert.AreEqual("Use a number from 0,5 to 10.", SettingRules.Check(node, "11", SettingsWords.English, out value));
            Assert.IsNull(value);
            Assert.AreEqual("Use a number.", SettingRules.Check(node, "\"four\"", SettingsWords.English, out _));
            Assert.AreEqual("Use a number.", SettingRules.Check(node with { Shape = SettingShape.Integer }, "4.5", SettingsWords.English, out _));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
