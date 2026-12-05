using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Data;

public static class DatabaseInitializer
{
    /// <summary>
    /// Applies pending migrations on startup. Seeding hooks in here from Phase 1.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();

        await db.Database.MigrateAsync();
    }
}
