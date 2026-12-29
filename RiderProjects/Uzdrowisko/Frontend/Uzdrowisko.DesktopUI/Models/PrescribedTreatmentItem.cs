using System;
using SharedStructures.Dtos.PrescribedTreatments;

namespace Uzdrowisko.DesktopUI.Models;

public class PrescribedTreatmentItem
{
    public int Id { get; set; }

    public int StayId { get; set; }

    public int TreatmentId { get; set; }

    public string TreatmentName { get; set; } = string.Empty;

    public string TreatmentType { get; set; } = string.Empty;

    public int DurationMinutes { get; set; }

    public int Quantity { get; set; }

    public DateTime CreatedAt { get; set; }
    
    public decimal Price { get; set; }
    
    public string DurationDisplay => $"{DurationMinutes} min";

    public string CreatedAtDisplay => $"{CreatedAt:dd.MM.yyyy HH:mm}";

    public static PrescribedTreatmentItem? FromDto(CreatePrescribedTreatmentDto dto)
    {
        return new PrescribedTreatmentItem
        {
            TreatmentId = dto.TreatmentId,
            Quantity = dto.Quantity
        };
    }
}