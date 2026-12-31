using Starter._1.Controls;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace Starter._1.Tests;

/// <summary>What each control must do: keys, focus, screen readers, themes, and no memory for a frame.</summary>
[TestClass]
[DoNotParallelize] // It counts allocations.
public sealed class DayMarkTests
{
    [TestMethod]
    public void DayMark_KeepsTheContract() => ControlContract.Verify(static probe => new DayMark { Name = "Monday" }.OnToggled(probe.Acted));
}
