using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.PrescribedTreatments;

namespace Uzdrowisko.DesktopUI.Services.Abstractions;

public interface IPrescribedTreatmentService
{
    Task<bool> PrescribeTreatmentItemsAsync(int patientId, List<CreatePrescribedTreatmentDto> dtos, CancellationToken ct = default);

}