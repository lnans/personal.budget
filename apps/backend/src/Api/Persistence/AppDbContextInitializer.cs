using Api.Authentication;
using Api.Common;
using Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Persistence;

public static class InitializerExtensions
{
    public static async Task InitialiseDatabaseAsync(this IServiceProvider provider)
    {
        using var scope = provider.CreateScope();

        var initializer = scope.ServiceProvider.GetRequiredService<AppDbContextInitializer>();

        await initializer.InitialiseAsync();
    }
}

internal class AppDbContextInitializer
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<AppDbContextInitializer> _logger;
    private readonly DefaultUserSettings _defaultUser;
    private readonly TimeProvider _time;

    public AppDbContextInitializer(
        ILogger<AppDbContextInitializer> logger,
        AppDbContext dbContext,
        IOptions<AppSettings> settings,
        TimeProvider time
    )
    {
        _logger = logger;
        _dbContext = dbContext;
        _defaultUser = settings.Value.DefaultUser;
        _time = time;
    }

    public async Task InitialiseAsync()
    {
        try
        {
            if (_dbContext.Database.IsSqlServer())
            {
                await _dbContext.Database.MigrateAsync();
            }

            await SeedDefaultUserAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while initialising the database.");
            throw;
        }
    }

    // Deleted users count too: the default user is only for a brand-new database.
    private async Task SeedDefaultUserAsync()
    {
        if (await _dbContext.Users.IgnoreQueryFilters().AnyAsync())
        {
            return;
        }

        if (string.IsNullOrEmpty(_defaultUser.Login) || string.IsNullOrEmpty(_defaultUser.Password))
        {
            throw new InvalidOperationException(
                "The database has no user: set 'DefaultUser:Login' and 'DefaultUser:Password' to create one."
            );
        }

        var userResult = User.Create(
            _defaultUser.Login,
            _defaultUser.Password,
            PasswordHasher.Hash,
            _time.GetUtcNow()
        );
        if (userResult.IsFailure(out var errors, out var user))
        {
            throw new InvalidOperationException(
                $"The default user is invalid: {string.Join(" ", errors.Select(e => e.Description))}"
            );
        }

        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();
        _logger.LogInformation("Created the default user '{Login}'.", user.Login);
    }
}
