// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What reads the error of a field hears of another function that checks it.</summary>
[TestClass]
public sealed class ValidatorTests
{
    [TestMethod]
    public void AnotherCheck_IsAnotherErrorAtOnce()
    {
        var (text, area, password, number, date) = (new TextBox(), new TextArea(), new PasswordBox(), new NumberBox<int>(), new DatePicker());
        using var app = TestApplication.Show(new VStack(text, area, password, number, date));
        Expect(app, () => text.Error, () => text.Validate(static _ => "Wrong"));
        Expect(app, () => area.Error, () => area.Validate(static _ => "Wrong"));
        Expect(app, () => password.Error, () => password.Validate(static _ => "Wrong"));
        Expect(app, () => number.Error, () => number.Validate(static _ => "Wrong"));
        Expect(app, () => date.Error, () => date.Validate(static _ => "Wrong"));
    }

    private static void Expect(TestApplication app, Func<string?> error, Action change) => app.Run(() =>
    {
        var seen = new Computed<string?>(error);
        Assert.IsNull(seen.Value);
        change();
        Assert.AreEqual("Wrong", seen.Value);
    });
}
