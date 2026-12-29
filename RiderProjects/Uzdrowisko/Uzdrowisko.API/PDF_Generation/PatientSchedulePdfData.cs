using SharedStructures.Dtos.Appointment;

namespace Uzdrowisko.API.PDF_Generation;

public sealed record PatientSchedulePdfData(){

    public required int StayId { get; init; }
    public required string PatientFullName { get; init; }
    public required DateOnly DateFrom { get; init; }
    public required DateOnly DateTo { get; init; }
    public required int StartWorkMinutes { get; init; }
    public required int EndWorkMinutes { get; init; }
    public required int TimeBlockLengthMinutes { get; init; }
    public required int BufferTimeMinutes { get; init; }
    public required List<AppointmentResponseDto> Appointments { get; init; }
}