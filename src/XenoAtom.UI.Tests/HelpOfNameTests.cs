// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class HelpOfNameTests
{
    [TestMethod]
    public void PlaceholderThatIsTheName_IsNotSaidTwice()
    {
        using var app = TestApplication.Show(new VStack(
            new TextBox().Name("Find").Placeholder("Find"),
            new TextBox().Name("Host").Placeholder("db.example.com")));
        Assert.IsNull(app.Find(Role.TextBox, "Find").Help);
        Assert.AreEqual("db.example.com", app.Find(Role.TextBox, "Host").Help);
    }
}
