namespace ColdWatch.Application.Common.Interfaces;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
