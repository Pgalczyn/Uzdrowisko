using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.PrescribedTreatments;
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

    public async Task<bool> PrescribeTreatmentItemsAsync(int patientId, List<CreatePrescribedTreatmentDto> dtos, CancellationToken ct = default)
    {
        _httpClient.EnsureAuthHeader();
    
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/PrescribedTreatments/{patientId}", dtos, ct);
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

    public async Task<bool> PrescribePrivateTreatmentItemAsync(int id, List<CreatePrescribedTreatmentDto> dto, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();

        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/PrivateTreatments", dto, ct);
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