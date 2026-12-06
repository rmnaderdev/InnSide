using InnSide.Contracts.Requests;
using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.Requests;

/// <summary>
/// A request from one department to another, e.g. "Room 305 early check-in at 11" for Housekeeping.
/// Status only moves forward, so the timestamps below double as its activity history.
/// </summary>
public sealed class Request : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    /// <summary>Unique within the property; shown as "R-1042".</summary>
    public int Number { get; set; }

    public required string Title { get; set; }

    public string? Details { get; set; }

    public RequestPriority Priority { get; set; }

    public RequestStatus Status { get; set; }

    /// <summary>The department the request is for.</summary>
    public Guid DepartmentId { get; set; }

    public Department Department { get; set; } = null!;

    public Guid? LocationId { get; set; }

    public Location? Location { get; set; }

    public Guid CreatedById { get; set; }

    public AppUser CreatedBy { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? ClaimedById { get; set; }

    public AppUser? ClaimedBy { get; set; }

    public DateTimeOffset? ClaimedAt { get; set; }

    public Guid? CompletedById { get; set; }

    public AppUser? CompletedBy { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>Only the creator can cancel, so there's no "cancelled by".</summary>
    public DateTimeOffset? CancelledAt { get; set; }

    public List<RequestComment> Comments { get; } = [];

    /// <summary>PostgreSQL's xmin, so two people claiming at once can't both win.</summary>
    public uint Version { get; set; }
}

internal sealed class RequestConfiguration : IEntityTypeConfiguration<Request>
{
    /// <summary>The unique index on (property, number). Creating a request retries when it hits this.</summary>
    public const string NumberIndexName = "IX_Requests_PropertyId_Number";

    public void Configure(EntityTypeBuilder<Request> builder)
    {
        builder.Property(r => r.Title).HasMaxLength(RequestLimits.TitleMaxLength);
        builder.Property(r => r.Details).HasMaxLength(RequestLimits.DetailsMaxLength);
        builder.Property(r => r.Priority).HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Version).IsRowVersion();

        builder.HasIndex(r => new { r.PropertyId, r.Number }).IsUnique().HasDatabaseName(NumberIndexName);
        builder.HasIndex(r => new { r.PropertyId, r.DepartmentId, r.Status });
        builder.HasIndex(r => new { r.PropertyId, r.CreatedById });

        builder.HasOne(r => r.Department).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Location).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.CreatedBy).WithMany().HasForeignKey(r => r.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.ClaimedBy).WithMany().HasForeignKey(r => r.ClaimedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.CompletedBy).WithMany().HasForeignKey(r => r.CompletedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Comments).WithOne().HasForeignKey(c => c.RequestId).OnDelete(DeleteBehavior.Cascade);
    }
}
