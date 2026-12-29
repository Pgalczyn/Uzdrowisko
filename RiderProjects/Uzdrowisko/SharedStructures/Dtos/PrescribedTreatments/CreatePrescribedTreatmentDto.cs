using System.ComponentModel.DataAnnotations;

namespace SharedStructures.Dtos.PrescribedTreatments;

public class CreatePrescribedTreatmentDto
{

    [Required(ErrorMessage = "Identyfikator zabiegu jest wymagany.")]
    [Range(1, int.MaxValue, ErrorMessage = "Identyfikator zabiegu musi być liczbą większą od zera.")]
    public required int TreatmentId { get; set; }

    [Required(ErrorMessage = "Liczba zabiegów jest wymagana.")]
    [Range(1, 10, ErrorMessage = "Liczba zabiegów musi wynosić od 1 do 10.")]
    public required int Quantity { get; set; }
}