using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.Appointment;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using Uzdrowisko.DesktopUI.Services.Common;

namespace Uzdrowisko.DesktopUI.Services;

public class GenScheduleService : IGenSchedule
{
    private readonly HttpClient _httpClient;
    
    public GenScheduleService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<(bool IsSuccess, string? ErrorMessage)> GenScheduleResultAsync(int patientId, List<int> treatmentIds, CancellationToken ct = default)
    {
        // _httpClient.EnsureAuthHeader();

        try
        {
            // Tworzymy prosty obiekt (payload), który wyślemy w ciele żądania do API
            var requestData = new
            {
                PatientId = patientId,
                TreatmentIds = treatmentIds
            };

            var response = await _httpClient.GetAsync($"api/GenSchedule/{patientId}", ct);

            if (response.IsSuccessStatusCode)
            {
                return (true, null);
            }
            
            var rawError = await response.Content.ReadAsStringAsync(ct);
            var cleanError = rawError.Trim('"');
            
            if (!string.IsNullOrWhiteSpace(cleanError))
            {
                return (false, cleanError);
            }

            return (false, $"Błąd serwera (kod HTTP: {(int)response.StatusCode}).");
        }
        catch (HttpRequestException)
        {
            return (false, "Nie można połączyć się z serwerem. Sprawdź połączenie lub upewnij się, że API działa.");
        }
        catch (OperationCanceledException)
        {
            return (false, "Operacja została anulowana lub przekroczono czas oczekiwania.");
        }
        catch (Exception ex)
        {
            return (false, $"Wystąpił nieoczekiwany błąd po stronie aplikacji: {ex.Message}");
        }
    }
    public async Task<List<AppointmentItem>> GetPossibleAppointmentsAsync(int patientId, int treatmentId, DateOnly date, CancellationToken ct = default)
    {
        _httpClient.EnsureAuthHeader();

        var dateStr = date.ToString("yyyy-MM-dd");
        var response = await _httpClient.GetAsync(
            $"api/GenSchedule/possible?patientId={patientId}&treatmentId={treatmentId}&date={dateStr}", ct);
        if (!response.IsSuccessStatusCode)
        {
            return new List<AppointmentItem>();
        }
        var dtos = await response.Content.ReadFromJsonAsync<List<AppointmentResponseDto>>(cancellationToken: ct);
        return dtos?.Select(AppointmentItem.FromDto).ToList() ?? new List<AppointmentItem>();

    }
    public async Task<(bool IsSuccess, string? ErrorMessage)> BookSelectedAppointmentsAsync(
        int patientId,
        List<AppointmentItem> appointments,
        CancellationToken ct = default)
    {
        _httpClient.EnsureAuthHeader();

        var response = await _httpClient.PostAsJsonAsync(
            $"api/GenSchedule/book-selected/{patientId}",
            appointments,
            ct);

        if (response.IsSuccessStatusCode)
        {
            return (true, null);
        }

        var error = await response.Content.ReadAsStringAsync(ct);
        return (false, string.IsNullOrWhiteSpace(error) ? response.ReasonPhrase : error);
    }
}