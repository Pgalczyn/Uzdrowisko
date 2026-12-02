using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.PrescribedTreatments;

namespace Uzdrowisko.DesktopUI.Services.Abstractions;

public interface IPrescribedTreatmentService
{
    Task<bool> PrescribeTreatmentItemAsync(int id, CreatePrescribedTreatmentDto dto, CancellationToken ct);

}