using Api.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Api.Persistence.Entities;

internal sealed class Tag : AppBaseEntity<Tag>
{
    private const int MaxNameLength = 15;
    private const int ColorLength = 7;

    public Guid UserId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Color { get; private set; } = null!;

    private Tag() { }

    private Tag(Guid userId, string name, string color, DateTimeOffset createdAt)
        : base(createdAt)
    {
        UserId = userId;
        Name = name;
        Color = color;
    }

    public override void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("Tags");
        builder.Property(t => t.Name).HasMaxLength(MaxNameLength).IsRequired();
        builder.Property(t => t.Color).HasMaxLength(ColorLength).IsRequired();
        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        base.Configure(builder);
    }

    public static Outcome<Tag> Create(
        Guid userId,
        string name,
        string color,
        DateTimeOffset createdAt
    )
    {
        var (normalizedName, normalizedColor) = Normalize(name, color);

        if (Validate(normalizedName, normalizedColor).IsFailure(out var errors, out _))
        {
            return errors;
        }

        return new Tag(userId, normalizedName, normalizedColor, createdAt);
    }

    public Outcome<Tag> Edit(string name, string color, DateTimeOffset updatedAt)
    {
        var (normalizedName, normalizedColor) = Normalize(name, color);

        if (Validate(normalizedName, normalizedColor).IsFailure(out var errors, out _))
        {
            return errors;
        }

        Name = normalizedName;
        Color = normalizedColor;
        UpdatedAt = updatedAt;
        return this;
    }

    public Outcome<Tag> Delete(DateTimeOffset deletedAt)
    {
        DeletedAt = deletedAt;
        UpdatedAt = deletedAt;
        return this;
    }

    private static (string Name, string Color) Normalize(string? name, string? color) =>
        (name?.Trim() ?? string.Empty, color?.Trim().ToUpperInvariant() ?? string.Empty);

    private static Outcome<bool> Validate(string name, string color) =>
        Validation
            .Begin()
            .Check(name, nameof(name), ValidName)
            .Check(color, nameof(color), ValidColor)
            .Done();

    internal static Rule<string> ValidName(Rule<string> r) =>
        r.NotEmpty(Errors.NameRequired).MaxLength(MaxNameLength, Errors.NameTooLong);

    internal static Rule<string> ValidColor(Rule<string> r) =>
        r.NotEmpty(Errors.ColorRequired).Matches(Regexes.HexColorRegex, Errors.ColorInvalid);

    internal static class Errors
    {
        public static readonly Error NotFound = Error.NotFound("tag.not_found", "Tag not found.");
        public static readonly Error NameRequired = Error.Validation(
            "tag.name.required",
            "Tag name is required."
        );
        public static readonly Error NameTooLong = Error.Validation(
            "tag.name.too_long",
            $"Tag name must not exceed {MaxNameLength} characters."
        );
        public static readonly Error ColorRequired = Error.Validation(
            "tag.color.required",
            "Tag color is required."
        );
        public static readonly Error ColorInvalid = Error.Validation(
            "tag.color.invalid",
            "Tag color must be a valid hexadecimal color (e.g. #FF5733)."
        );
    }
}
