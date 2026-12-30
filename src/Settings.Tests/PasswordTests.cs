// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;

namespace Settings.Tests;

/// <summary>A password goes to the account that somebody has meant, and only when they still want it.</summary>
[TestClass]
public sealed class PasswordTests
{
    [TestMethod]
    public void LettersDuringASave_Stay()
    {
        using var bench = Open(MelodySchemas.All, "password", out var secret);
        bench.Machine.Latency = TimeSpan.FromSeconds(1);
        secret.Text = "12345678";
        var save = bench.Start(bench.Editor.SaveAsync);
        secret.Text += "abcd";
        bench.PassTime(save);
        Assert.AreEqual("12345678abcd", secret.Text);
        Assert.IsTrue(bench.Editor.IsChanged);
        Assert.IsTrue(secret.Copies.TrueForAll(static copy => copy.IsDisposed));
    }

    [TestMethod]
    public void ForgottenPassword_IsNotSentAgain()
    {
        using var bench = Open(MelodySchemas.All, "password", out var secret);
        bench.Machine.Latency = TimeSpan.FromSeconds(1);
        bench.Machine.NextFailure = new SettingsException(SettingsFailure.Lost, "The machine does not answer.");
        secret.Text = "12345678";
        var save = bench.Start(bench.Editor.SaveAsync);
        bench.App.Run(bench.Editor.ForgetPasswords);
        bench.PassTime(save);
        Assert.AreEqual(GroupNoticeKind.Lost, bench.Editor.Notice!.Kind);
        Assert.IsTrue(secret.Copies.TrueForAll(static copy => copy.IsDisposed));
        bench.Machine.Latency = TimeSpan.Zero;
        bench.Finish(bench.Editor.RetryAsync);
        Assert.AreEqual(SettingJson.Null, bench.Saved("password"));
        Assert.IsNull(bench.Editor.Notice);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PasswordForAnAccountThatSomebodyElseChanges_IsAskedFor(bool keepsMine)
    {
        using var bench = Open(MelodySchemas.All, "password", out var secret);
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("account", SettingEditKind.Set, "\"alice\""));
        bench.App.WaitUntil(() => bench.Value("account").Value == "\"alice\"");
        secret.Text = "12345678";
        bench.Machine.ChangeElsewhere(Bench.Group, new SettingEdit("account", SettingEditKind.Set, "\"bob\""));
        bench.App.WaitUntil(() => bench.Value("account").Value == "\"bob\"");
        bench.Save();
        Assert.AreEqual(GroupNoticeKind.Conflict, bench.Editor.Notice!.Kind);
        Assert.AreEqual(SettingJson.Null, bench.Saved("password"));
        if (keepsMine)
        {
            bench.Finish(bench.Editor.KeepMineAsync);
            bench.Settle();
            Assert.AreEqual(SettingJson.Secret, bench.Saved("password"));
        }
        else
        {
            bench.App.Run(bench.Editor.TakeTheirs);
            Assert.AreEqual("", secret.Text);
        }

        Assert.IsNull(bench.Editor.Notice);
        Assert.IsFalse(bench.Editor.IsChanged);
    }

    [TestMethod]
    public void NewAccountWithItsPassword_IsNoConflict()
    {
        using var bench = Open(MelodySchemas.All, "password", out var secret);
        bench.Machine.Latency = TimeSpan.FromSeconds(1);
        bench.Edit("account", "\"alice\"");
        secret.Text = "12345678";
        var save = bench.Start(bench.Editor.SaveAsync);
        secret.Text = "12345678a";
        bench.PassTime(save);
        Assert.IsNull(bench.Editor.Notice);
        Assert.AreEqual("12345678a", secret.Text);
    }

    [TestMethod]
    public void PasswordOfAnEntry_GoesWithItsAccount()
    {
        using var bench = new Bench(MelodySchemas.Accounts);
        var accounts = (DictionarySetting)bench.Editor.Find("accounts")!;
        bench.App.Run(() => accounts.Add("mail"));
        var secret = new TestSecret { Text = "12345678" };
        ((SecretSetting)bench.Editor.Find("accounts/mail/token")!).Input = secret;
        bench.Edit("accounts/mail/user", "\"alice\"");
        bench.Save();
        bench.Settle();
        Assert.AreEqual(SettingJson.Secret, bench.Saved("accounts/mail/token"));
        bench.Edit("accounts/mail/user", "\"bob\"");
        Assert.IsTrue(((SecretSetting)bench.Editor.Find("accounts/mail/token")!).IsLost);
        bench.Save();
        bench.Settle();
        Assert.AreEqual("\"bob\"", bench.Saved("accounts/mail/user"));
        Assert.AreEqual(SettingJson.Null, bench.Saved("accounts/mail/token"));
    }

    [TestMethod]
    public void PasswordOfAnEntryThatGoes_GoesToo()
    {
        using var bench = new Bench(MelodySchemas.Accounts);
        var accounts = (DictionarySetting)bench.Editor.Find("accounts")!;
        bench.App.Run(() => accounts.Add("mail"));
        var secret = new TestSecret { Text = "12345678" };
        ((SecretSetting)bench.Editor.Find("accounts/mail/token")!).Input = secret;
        bench.App.Run(() => accounts.Remove(accounts.Entries[0]));
        Assert.AreEqual("", secret.Text);
    }

    private static Bench Open(string schema, string path, out TestSecret secret)
    {
        var bench = new Bench(schema);
        ((SecretSetting)bench.Editor.Find(path)!).Input = secret = new TestSecret();
        return bench;
    }
}
