namespace Api.Tests;

internal sealed class TestTimeProvider : TimeProvider
{
    public static readonly DateTimeOffset StartTime = new(2026, 1, 15, 10, 30, 0, TimeSpan.Zero);

    public DateTimeOffset UtcNow { get; set; } = StartTime;

    public override DateTimeOffset GetUtcNow() => UtcNow;
}
