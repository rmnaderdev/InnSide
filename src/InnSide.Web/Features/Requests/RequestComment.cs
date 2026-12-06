using InnSide.Contracts.Requests;
using InnSide.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InnSide.Web.Features.Requests;

public sealed class RequestComment : ITenantOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PropertyId { get; set; }

    public Guid RequestId { get; set; }

    public Guid AuthorId { get; set; }

    public AppUser Author { get; set; } = null!;

    public required string Text { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

internal sealed class RequestCommentConfiguration : IEntityTypeConfiguration<RequestComment>
{
    public void Configure(EntityTypeBuilder<RequestComment> builder)
    {
        builder.Property(c => c.Text).HasMaxLength(RequestLimits.CommentMaxLength);
        builder.HasIndex(c => new { c.RequestId, c.CreatedAt });
        builder.HasOne(c => c.Author).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}
