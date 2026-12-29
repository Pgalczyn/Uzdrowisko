using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.PrescribedTreatments;
using Uzdrowisko.DesktopUI.Models;

namespace Uzdrowisko.DesktopUI.Services.Abstractions;

public interface IPrescribedTreatmentService
{
    Task<(bool IsSuccess, string? Error)> PrescribeTreatmentItemAsync(int id, List<CreatePrescribedTreatmentDto> dto, CancellationToken ct);
    
    Task<bool> PrescribePrivateTreatmentItemAsync(int id, List<CreatePrescribedTreatmentDto> dto, CancellationToken ct);

}