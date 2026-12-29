using System.Threading;
using System.Threading.Tasks;

namespace Uzdrowisko.DesktopUI.Services.Abstractions;

public interface IGenPdfSchedule
{
    Task<(bool IsSuccess, string? ErrorMessage)> GenPdfSchedule(int patientId, CancellationToken ct);
}