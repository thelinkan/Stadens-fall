using System.Reflection;
using StadensFall.Application;
using StadensFall.Core;
using StadensFall.Persistence.Spikes;
using Xunit;

namespace StadensFall.Persistence.Tests;

/// <summary>Only StadensFall.Persistence may reference SQLite; Core and Application must not know it (R16.1).</summary>
public class PersistenceArchitectureTests
{
    private static bool ReferencesSqlite(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Any(a =>
            a.Name is { } n && (n.StartsWith("Microsoft.Data.Sqlite", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("SQLitePCL", StringComparison.OrdinalIgnoreCase)));

    [Fact]
    public void Persistence_references_SQLite() =>
        Assert.True(ReferencesSqlite(typeof(SqliteSnapshotStore).Assembly));

    [Fact]
    public void Core_and_Application_do_not_reference_SQLite_or_Persistence()
    {
        foreach (var assembly in new[] { typeof(CoreMarker).Assembly, typeof(ApplicationMarker).Assembly })
        {
            Assert.False(ReferencesSqlite(assembly));
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), a => a.Name == "StadensFall.Persistence");
        }
    }
}
