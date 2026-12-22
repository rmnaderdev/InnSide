using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.Events;

/// <summary>
/// Something that happened, waiting to be sent to the job queue. Save it in the same SaveChanges
/// as the change it describes, so neither is ever stored without the other.
/// </summary>
/// <remarks>
/// Not <see cref="Data.ITenantOwned"/>: events are sent with nobody signed in, when the tenant
/// filter would hide every row. Never return these from an endpoint.
/// </remarks>
public sealed class OutboxEvent
{
    /// <summary>Also used as the BullMQ job ID, so sending an event twice doesn't queue it twice.</summary>
    public Guid Id { get; set; }

    /// <summary>The property to run as when handling the event.</summary>
    public Guid PropertyId { get; set; }

    /// <summary>What happened: one of <see cref="OutboxEventTypes"/>.</summary>
    public required string Type { get; set; }

    /// <summary>The row it happened to, e.g. the request's ID.</summary>
    public Guid SubjectId { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    /// <summary>When it reached the job queue, or null while it's still waiting.</summary>
    public DateTimeOffset? SentAt { get; set; }
}

public static class OutboxEventTypes
{
    public const string RequestCreated = "request-created";
}

internal sealed class OutboxEventConfiguration : IEntityTypeConfiguration<OutboxEvent>
{
    public void Configure(EntityTypeBuilder<OutboxEvent> builder)
    {
        builder.Property(e => e.Type).HasMaxLength(64);

        // Only waiting events are ever looked up, so the index leaves sent ones out.
        builder.HasIndex(e => e.OccurredAt).HasFilter("\"SentAt\" IS NULL");
    }
}
