using Api.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Api.Persistence.Entities;

internal sealed class User : AppBaseEntity<User>
{
    private const int MaxLoginLength = 20;
    private const int MinPasswordLength = 8;
    private const int MaxPasswordLength = 128;
    private const int MaxPasswordHashLength = 256;

    public string Login { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;

    private User() { }

    private User(string login, string passwordHash, DateTimeOffset createdAt)
        : base(createdAt)
    {
        Login = login;
        PasswordHash = passwordHash;
    }

    public override void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.Property(u => u.Login).HasMaxLength(MaxLoginLength).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(MaxPasswordHashLength).IsRequired();

        builder.HasIndex(u => u.Login).IsUnique().HasFilter("[DeletedAt] IS NULL");

        base.Configure(builder);
    }

    public static Outcome<User> Create(
        string login,
        string password,
        Func<string, string> hashPassword,
        DateTimeOffset createdAt
    )
    {
        var normalizedLogin = NormalizeLogin(login);

        if (Validate(normalizedLogin, password).IsFailure(out var errors, out _))
        {
            return errors;
        }

        return new User(normalizedLogin, hashPassword(password), createdAt);
    }

    public Outcome<User> ChangePassword(
        string newPassword,
        Func<string, string> hashPassword,
        DateTimeOffset updatedAt
    )
    {
        if (ValidateNewPassword(newPassword).IsFailure(out var errors, out _))
        {
            return errors;
        }

        PasswordHash = hashPassword(newPassword);
        UpdatedAt = updatedAt;
        return this;
    }

    internal static string NormalizeLogin(string? login) =>
        login?.Trim().ToLowerInvariant() ?? string.Empty;

    private static Outcome<bool> Validate(string login, string password) =>
        Validation
            .Begin()
            .Check(login, nameof(login), ValidLogin)
            .Check(password, nameof(password), ValidPassword)
            .Done();

    private static Outcome<bool> ValidateNewPassword(string newPassword) =>
        Validation.Begin().Check(newPassword, nameof(newPassword), ValidPassword).Done();

    internal static Rule<string> ValidLogin(Rule<string> r) =>
        r.NotEmpty(Errors.LoginRequired).MaxLength(MaxLoginLength, Errors.LoginTooLong);

    internal static Rule<string> ValidPassword(Rule<string> r) =>
        r.MinLength(MinPasswordLength, Errors.PasswordTooShort)
            .MaxLength(MaxPasswordLength, Errors.PasswordTooLong);

    internal static class Errors
    {
        public static readonly Error InvalidCredentials = Error.Validation(
            "user.credentials.invalid",
            "Invalid login or password."
        );
        public static readonly Error LoginRequired = Error.Validation(
            "user.login.required",
            "User login is required."
        );
        public static readonly Error LoginTooLong = Error.Validation(
            "user.login.too_long",
            $"User login must not exceed {MaxLoginLength} characters."
        );
        public static readonly Error PasswordTooShort = Error.Validation(
            "user.password.too_short",
            $"Password must be at least {MinPasswordLength} characters long."
        );
        public static readonly Error PasswordTooLong = Error.Validation(
            "user.password.too_long",
            $"Password must not exceed {MaxPasswordLength} characters."
        );
        public static readonly Error CurrentPasswordIncorrect = Error.Validation(
            "user.current_password.incorrect",
            "Current password is incorrect."
        ) with
        {
            Field = "currentPassword",
        };
    }
}
