using ColdWatch.Application.Common.Interfaces;

namespace ColdWatch.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
