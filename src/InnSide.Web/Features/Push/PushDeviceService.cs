using System.Security.Claims;
using InnSide.Web.Data;
using InnSide.Web.Features.Auth;
using Microsoft.EntityFrameworkCore;

namespace InnSide.Web.Features.Push;

/// <summary>Keeps track of which phone each person is signed in on.</summary>
public sealed class PushDeviceService(InnSideDbContext db, TimeProvider time)
{
    /// <summary>
    /// Registers the phone to the user, taking it over from whoever had it before. It's one SQL
    /// upsert because that person may be at another property, where the query filter would hide
    /// the row, and because the app can register twice at once.
    /// </summary>
    public Task RegisterAsync(ClaimsPrincipal user, string installationId, CancellationToken cancellationToken)
    {
        var id = Guid.CreateVersion7();
        var userId = user.GetUserId();
        var now = time.GetUtcNow();

        return db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "PushDevices" ("Id", "OrganizationId", "PropertyId", "UserId", "InstallationId", "LastSeenAt")
            SELECT {id}, u."OrganizationId", u."PropertyId", u."Id", {installationId}, {now}
            FROM "AspNetUsers" u
            WHERE u."Id" = {userId}
            ON CONFLICT ("InstallationId") DO UPDATE SET
                "OrganizationId" = EXCLUDED."OrganizationId",
                "PropertyId" = EXCLUDED."PropertyId",
                "UserId" = EXCLUDED."UserId",
                "LastSeenAt" = EXCLUDED."LastSeenAt"
            """,
            cancellationToken);
    }

    /// <summary>Removes the phone if it's still the user's. Does nothing otherwise.</summary>
    public Task RemoveAsync(ClaimsPrincipal user, string installationId, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        return db.PushDevices
            .Where(d => d.InstallationId == installationId && d.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
