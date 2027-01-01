namespace ColdWatch.Domain.Enums;

public enum RoleType
{
    Operator,
    RegionalManager,
    Admin
}

public enum RoomStatus
{
    Operational,
    Maintenance,
    Offline
}

public enum StockMovementDirection
{
    In,
    Out
}

public enum WeatherReadingKind
{
    Observation,
    Forecast,
    StaleData
}
