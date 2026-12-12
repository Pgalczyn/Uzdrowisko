using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Enums;
using Uzdrowisko.DesktopUI.Models;

namespace Uzdrowisko.DesktopUI.Services.Abstractions;

public interface IGenSchedule
{
    Task<(bool IsSuccess, string? ErrorMessage)> GenScheduleResultAsync(int patientId, List<int> treatmentIds,CostEvaluator costEvaluator, CancellationToken ct = default);

    Task<List<AppointmentItem>> GetPossibleAppointmentsAsync(int patientId, int treatmentId, DateOnly date,
        CancellationToken ct = default);
    Task<(bool IsSuccess, string? ErrorMessage)> BookSelectedAppointmentsAsync(
        int patientId,
        List<AppointmentItem> appointments,
        CancellationToken ct = default);
}