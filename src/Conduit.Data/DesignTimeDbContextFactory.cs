using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Conduit.Data;

/// <summary>
/// Lets <c>dotnet ef</c> construct a context without booting the web host. Without this,
/// adding a migration requires the server project to start, which drags configuration
/// and a port binding into what should be a design-time operation.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ConduitDbContext>
{
    public ConduitDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ConduitDbContext>()
            .UseSqlite("Data Source=conduit-design.db")
            .Options;

        return new ConduitDbContext(options);
    }
}
