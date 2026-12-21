using StadensFall.Application;
using Xunit;

namespace StadensFall.Application.Tests;

public class ApplicationSmokeTests
{
    [Fact]
    public void Application_builds_on_core()
    {
        Assert.Equal("StadensFall.Core", ApplicationMarker.CoreAssemblyName);
    }
}