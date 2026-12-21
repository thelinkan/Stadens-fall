using CsCheck;
using StadensFall.Core;
using Xunit;

namespace StadensFall.Core.Tests;

public class CoreSmokeTests
{
    [Fact]
    public void Core_assembly_is_identified()
    {
        Assert.Equal("StadensFall.Core", CoreMarker.AssemblyName);
    }

    [Fact]
    public void Property_library_runs()
    {
        Gen.Int.Sample(i => (long)i + 0 == i, iter: 50);
    }
}