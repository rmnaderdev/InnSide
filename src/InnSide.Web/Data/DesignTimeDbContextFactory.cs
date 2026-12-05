using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace InnSide.Web.Data;

/// <summary>
/// Lets <c>dotnet ef</c> create the context without starting the app or the AppHost.
/// Adding a migration never connects, so the connection string only has to parse.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<InnSideDbContext>
{
    public InnSideDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<InnSideDbContext>()
            .UseNpgsql("Host=localhost;Database=innsidedb")
            .Options;

        return new InnSideDbContext(options);
    }
}
