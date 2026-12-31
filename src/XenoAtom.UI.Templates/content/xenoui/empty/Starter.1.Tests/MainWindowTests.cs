using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Testing;

namespace Starter._1.Tests;

/// <summary>Uses the window as a person does. It needs no display.</summary>
[TestClass]
public sealed class MainWindowTests
{
    [TestMethod]
    public void Window_SaysHello()
    {
        using var app = new TestApplication(MainWindow.Create);
        Assert.IsTrue(app.Exists(Role.Text, "Hello"));
    }
}
