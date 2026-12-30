namespace ColdWatch.Domain.Entities;

public class RoomRequirement
{
    public int RoomRequirementId { get; set; }
    public int RoomId { get; set; }
    public decimal MinTempC { get; set; }
    public decimal MaxTempC { get; set; }
    public decimal MinHumidity { get; set; }
    public decimal MaxHumidity { get; set; }
    public decimal AmbientMinC { get; set; }
    public decimal AmbientMaxC { get; set; }
    public DateOnly EffectiveFrom { get; set; }
}
