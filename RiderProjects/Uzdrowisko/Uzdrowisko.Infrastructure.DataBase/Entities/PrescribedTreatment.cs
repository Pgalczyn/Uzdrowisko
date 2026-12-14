namespace Uzdrowisko.Infrastructure.DataBase.Entities;

public class PrescribedTreatment
{
    public int Id { get; set; }
    
    public int StayId { get; set; }
    public Stay Stay { get; set; } = null!;
    
    public int TreatmentId { get; set; }
    public Treatment Treatment { get; set; } = null!;
    
    public int Quantity { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}