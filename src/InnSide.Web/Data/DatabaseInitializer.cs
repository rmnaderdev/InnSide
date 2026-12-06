using InnSide.Web.Data.Seed;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Data;

public static class DatabaseInitializer
{
    /// <summary>
    /// Applies pending migrations, then seeds the demo hotel. Both are idempotent.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();

        await db.Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync();
    }
}
