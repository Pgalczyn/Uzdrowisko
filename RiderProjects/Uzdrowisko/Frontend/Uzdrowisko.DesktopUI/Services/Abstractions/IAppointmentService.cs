using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Uzdrowisko.DesktopUI.Models;

namespace Uzdrowisko.DesktopUI.Services.Abstractions;

public interface IAppointmentService
{
    Task<IReadOnlyList<AppointmentItem>> GetAllAppointments();
    Task<AppointmentItem?> GetAppointmentAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<AppointmentItem>> GetForDayAsync(DateTime day, CancellationToken ct = default);
    Task<bool> DeleteAppointmentAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<AppointmentItem>> GetAllPrivateAppointmentById(int patientId, CancellationToken ct = default);
}
