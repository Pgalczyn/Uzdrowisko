using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.Flood;

namespace Uzdrowisko.DesktopUI.Services.Abstractions;

public interface IFloodService
{
    Task<bool> RescheduleAppointmentsFlood(FloodDto  floodDto, CancellationToken ct);
}