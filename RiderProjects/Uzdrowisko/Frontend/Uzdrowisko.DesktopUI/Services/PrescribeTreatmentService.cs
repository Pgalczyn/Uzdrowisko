using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.PrescribedTreatments;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using Uzdrowisko.DesktopUI.Services.Common;

namespace Uzdrowisko.DesktopUI.Services;

public class PrescribeTreatmentService : IPrescribedTreatmentService
{
    
    private readonly HttpClient _httpClient;

    public PrescribeTreatmentService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<(bool IsSuccess, string? Error)> PrescribeTreatmentItemAsync(int id, List<CreatePrescribedTreatmentDto> dto, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();

        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/PrescribedTreatments/{id}", dto, ct);

            if (response.IsSuccessStatusCode)
                return (true, null);

            var rawContent = await response.Content.ReadAsStringAsync(ct);

            if (response.StatusCode == HttpStatusCode.BadRequest)
                return (false, ValidationErrors.ExtractValidationErrors(rawContent));

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return (false, "Brak uprawnień do przepisania zabiegu.");

            return (false, $"Błąd serwera ({(int)response.StatusCode}): {rawContent.Trim('"')}");
        }
        catch (HttpRequestException)
        {
            return (false, "Brak połączenia z serwerem.");
        }
    }

    public async Task<bool> PrescribePrivateTreatmentItemAsync(int id, List<CreatePrescribedTreatmentDto> dto, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();

        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/PrescribedTreatments", dto, ct);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }
            
            return response.IsSuccessStatusCode;

        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }
    
}