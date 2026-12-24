using Api.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Api.Persistence.Entities;

internal sealed class Session : AppBaseEntity<Session>
{
    private const int TokenHashLength = 64;

    public Guid UserId { get; private set; }
    public string AccessTokenHash { get; private set; } = null!;
    public DateTimeOffset AccessTokenExpiresAt { get; private set; }
    public string RefreshTokenHash { get; private set; } = null!;
    public DateTimeOffset RefreshTokenExpiresAt { get; private set; }

    private Session() { }

    private Session(
        Guid userId,
        string accessTokenHash,
        DateTimeOffset accessTokenExpiresAt,
        string refreshTokenHash,
        DateTimeOffset refreshTokenExpiresAt,
        DateTimeOffset createdAt
    )
        : base(createdAt)
    {
        UserId = userId;
        SetTokens(accessTokenHash, accessTokenExpiresAt, refreshTokenHash, refreshTokenExpiresAt);
    }

    public override void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("Sessions");
        builder
            .Property(s => s.AccessTokenHash)
            .HasMaxLength(TokenHashLength)
            .IsFixedLength()
            .IsUnicode(false)
            .IsRequired();
        builder
            .Property(s => s.RefreshTokenHash)
            .HasMaxLength(TokenHashLength)
            .IsFixedLength()
            .IsUnicode(false)
            .IsRequired()
            .IsConcurrencyToken();
        builder.Property(s => s.AccessTokenExpiresAt).IsRequired();
        builder.Property(s => s.RefreshTokenExpiresAt).IsRequired();

        builder.HasIndex(s => s.AccessTokenHash).IsUnique();
        builder.HasIndex(s => s.RefreshTokenHash).IsUnique();
        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        base.Configure(builder);
    }

    public static Outcome<Session> Create(
        Guid userId,
        string accessTokenHash,
        DateTimeOffset accessTokenExpiresAt,
        string refreshTokenHash,
        DateTimeOffset refreshTokenExpiresAt,
        DateTimeOffset createdAt
    ) =>
        new Session(
            userId,
            accessTokenHash,
            accessTokenExpiresAt,
            refreshTokenHash,
            refreshTokenExpiresAt,
            createdAt
        );

    public Outcome<Session> Refresh(
        string accessTokenHash,
        DateTimeOffset accessTokenExpiresAt,
        string refreshTokenHash,
        DateTimeOffset refreshTokenExpiresAt,
        DateTimeOffset updatedAt
    )
    {
        if (updatedAt >= RefreshTokenExpiresAt)
        {
            return (IReadOnlyList<Error>)[Errors.RefreshTokenInvalid];
        }

        SetTokens(accessTokenHash, accessTokenExpiresAt, refreshTokenHash, refreshTokenExpiresAt);
        UpdatedAt = updatedAt;
        return this;
    }

    public Outcome<Session> Revoke(DateTimeOffset revokedAt)
    {
        DeletedAt = revokedAt;
        UpdatedAt = revokedAt;
        return this;
    }

    private void SetTokens(
        string accessTokenHash,
        DateTimeOffset accessTokenExpiresAt,
        string refreshTokenHash,
        DateTimeOffset refreshTokenExpiresAt
    )
    {
        AccessTokenHash = accessTokenHash;
        AccessTokenExpiresAt = accessTokenExpiresAt;
        RefreshTokenHash = refreshTokenHash;
        RefreshTokenExpiresAt = refreshTokenExpiresAt;
    }

    internal static class Errors
    {
        public static readonly Error Unauthorized = Error.Unauthorized(
            "session.unauthorized",
            "A valid access token is required."
        );
        public static readonly Error RefreshTokenInvalid = Error.Unauthorized(
            "session.refresh_token.invalid",
            "The refresh token is invalid or expired."
        );
    }
}
