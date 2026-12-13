using CodeKitchen.Application.Abstractions.Platform;

namespace CodeKitchen.Platform;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
