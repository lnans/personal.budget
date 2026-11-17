using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Personal.Budget.Api.Persistence;

internal abstract class AppBaseEntity<TSelf> : IEntityTypeConfiguration<TSelf>
    where TSelf : AppBaseEntity<TSelf>
{
    public Guid Id { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; protected set; }
    public DateTimeOffset? DeletedAt { get; protected set; }

    protected AppBaseEntity() { }

    protected AppBaseEntity(DateTimeOffset createdAt)
    {
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public virtual void Configure(EntityTypeBuilder<TSelf> builder)
    {
        builder.Property(e => e.Id).ValueGeneratedOnAdd().IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();

        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.CreatedAt);

        builder.HasQueryFilter(e => e.DeletedAt == null);
    }
}
