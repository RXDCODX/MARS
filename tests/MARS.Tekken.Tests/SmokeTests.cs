using System.Reflection;
using MARS.TestKit;

namespace MARS.Tekken.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void ServiceAssemblyIsLoadable()
    {
        var assembly = Assembly.Load("MARS.Tekken.Host");

        Assert.Equal("MARS.Tekken.Host", assembly.GetName().Name);
    }

    [Fact]
    public void DesignTimeFactoryBuildsRelationalContext()
    {
        var failures = DesignTimeFactoryVerifier.Verify("MARS.Tekken.Infrastructure.Postgres");

        Assert.Empty(failures);
    }
}
