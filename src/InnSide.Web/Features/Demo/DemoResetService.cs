using System.Security.Claims;
using InnSide.Contracts.Messaging;
using InnSide.Contracts.Realtime;
using InnSide.Web.Data;
using InnSide.Web.Data.Seed;
using InnSide.Web.Features.Auth;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InnSide.Web.Features.Demo;

/// <summary>
/// "Reset demo data": puts the demo hotel back the way it was seeded, with fresh times, so the pitch
/// starts from a clean state. Only a manager can, only with demo mode on, and only at the demo hotel.
/// </summary>
public sealed class DemoResetService(
    InnSideDbContext db,
    DemoSeeder seeder,
    IOptions<DemoOptions> demo,
    IHubContext<InnSideHub, IInnSideClient> hub,
    ILogger<DemoResetService> logger)
{
    /// <summary>
    /// Deletes every request, room update, shift note, message and direct message at the user's
    /// property, then seeds the demo history again, all in one transaction. Staff, rooms, departments,
    /// shifts and channels stay. Every open client is told to reload. Returns why it didn't, or null.
    /// </summary>
    public async Task<ServiceFailure?> ResetAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        if (!demo.Value.Enabled)
        {
            return ServiceFailure.NotFound("Demo mode is off.");
        }

        if (!user.IsManager())
        {
            return ServiceFailure.Forbidden("Only a manager can reset the demo data.");
        }

        var propertyId = user.GetPropertyId();
        var isDemoHotel = await db.Properties.AnyAsync(p => p.Id == propertyId && p.Name == DemoData.PropertyName, cancellationToken);
        if (!isDemoHotel)
        {
            return ServiceFailure.Forbidden("Only the demo hotel can be reset.");
        }

        // The connection retries transient failures, so the transaction runs as one retriable unit:
        // a retry starts again from the top. The query filters scope every delete to the user's property.
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            await db.Messages.ExecuteDeleteAsync(cancellationToken);
            await db.ConversationMembers.ExecuteDeleteAsync(cancellationToken);
            await db.Conversations.Where(c => c.Kind == ConversationKind.Direct).ExecuteDeleteAsync(cancellationToken);
            await db.ShiftNoteAcknowledgments.ExecuteDeleteAsync(cancellationToken);
            await db.ShiftNotes.ExecuteDeleteAsync(cancellationToken);
            await db.RoomUpdates.ExecuteDeleteAsync(cancellationToken);
            await db.RequestComments.ExecuteDeleteAsync(cancellationToken);
            await db.Requests.ExecuteDeleteAsync(cancellationToken);

            // Each seeding step fills in what's missing, which is now all of the history.
            await seeder.SeedAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });

        logger.LogInformation("Demo data reset by {UserId}.", user.GetUserId());

        try
        {
            await hub.Clients.Group(HubGroups.Property(propertyId)).DemoDataReset();
        }
        catch (Exception ex)
        {
            // The reset is done; open screens catch up when they reload.
            logger.LogWarning(ex, "Couldn't tell clients about the demo reset.");
        }

        return null;
    }
}
