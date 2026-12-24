using Api.Common;
using Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Authentication;

// Sessions whose refresh token expired, or that were revoked, can never be used again: delete them
// for good instead of keeping their token hashes forever.
internal sealed class ExpiredSessionsCleanup(
    IServiceScopeFactory scopeFactory,
    IOptions<AppSettings> settings,
    TimeProvider time,
    ILogger<ExpiredSessionsCleanup> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(settings.Value.Auth.SessionCleanupInterval, time);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await DeleteExpiredSessionsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A failed run must not stop the service: the next tick tries again.
                logger.LogError(ex, "Deleting the expired sessions failed.");
            }
        }
    }

    public async Task<int> DeleteExpiredSessionsAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = time.GetUtcNow();

        var deleted = await db
            .Sessions.IgnoreQueryFilters()
            .Where(s => s.RefreshTokenExpiresAt <= now || s.DeletedAt != null)
            .ExecuteDeleteAsync(ct);

        if (deleted > 0)
        {
            logger.LogInformation("Deleted {Count} expired or revoked sessions.", deleted);
        }

        return deleted;
    }
}
