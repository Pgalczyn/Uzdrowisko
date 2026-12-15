using System;
using System.Net;
using System.Text.Json;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.Patient;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using Uzdrowisko.DesktopUI.Services.Common;

namespace Uzdrowisko.DesktopUI.Services;

public class PatientService : IPatientService
{
    private readonly HttpClient _httpClient;
    
    public PatientService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }
    
    public async Task<IReadOnlyList<PatientItem>> GetAllPatientsAsync(CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        
        try
        {
            var dtos = await _httpClient.GetFromJsonAsync<List<PatientResponseDto>>($"api/patients", ct);
            if (dtos == null) return Array.Empty<PatientItem>();
            
            return dtos.Select(PatientItem.FromDto).ToList();
        }
        catch (HttpRequestException)
        {
            return Array.Empty<PatientItem>();
        }

    }

    public async Task<PatientItem?> GetPatientItemAsync(int id, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        
        try
        {
            var dto = await _httpClient.GetFromJsonAsync<PatientResponseDto>($"api/patients/register{id}", ct);
            
            return dto is not null ? PatientItem.FromDto(dto) : null;

        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return null;
        }

    }

public async Task<(PatientItem? Patient, string? ErrorMessage)> CreatePatientItemAsync(
    CreatePatientDto dto,
    CancellationToken ct)
{
    _httpClient.EnsureAuthHeader();

    try
    {
        var response = await _httpClient.PostAsJsonAsync("api/patients/register", dto, ct);

        if (response.IsSuccessStatusCode)
        {
            var createdDto = await response.Content.ReadFromJsonAsync<PatientResponseDto>(cancellationToken: ct);
            return createdDto is not null
                ? (PatientItem.FromDto(createdDto), null)
                : (null, "Serwer zwrócił pustą odpowiedź po utworzeniu pacjenta.");
        }

        var rawContent = await response.Content.ReadAsStringAsync(ct);

        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            var conflictMessage = rawContent.Trim('"');
            return (null, string.IsNullOrWhiteSpace(conflictMessage)
                ? "Pacjent o podanych danych już istnieje w systemie."
                : conflictMessage);
        }

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            return (null, ExtractValidationErrors(rawContent));
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return (null, "Brak uprawnień do rejestracji pacjenta. Zaloguj się ponownie.");
        }

        return (null, $"Błąd serwera ({(int)response.StatusCode}): {rawContent.Trim('"')}");
    }
    catch (OperationCanceledException)
    {
        throw;
    }
    catch (HttpRequestException)
    {
        return (null, "Brak połączenia z serwerem. Sprawdź, czy API jest uruchomione.");
    }
}

private static string ExtractValidationErrors(string rawContent)
{
    try
    {
        using var doc = JsonDocument.Parse(rawContent);
        if (doc.RootElement.TryGetProperty("errors", out var errorsElement) &&
            errorsElement.ValueKind == JsonValueKind.Object)
        {
            var messages = errorsElement.EnumerateObject()
                .SelectMany(prop => prop.Value.EnumerateArray().Select(v => v.GetString()))
                .Where(msg => !string.IsNullOrWhiteSpace(msg))
                .ToList();

            if (messages.Count > 0)
            {
                return string.Join(Environment.NewLine, messages);
            }
        }
    }
    catch (JsonException)
    {
        // Odpowiedź nie była strukturą JSON (np. zwykły string zwrócony przez BadRequest("..."))
    }

    var cleaned = rawContent.Trim('"');
    return string.IsNullOrWhiteSpace(cleaned) ? "Niepoprawne dane wejściowe." : cleaned;
}


    public async Task<bool> UpdatePatientItemAsync(int id, UpdatePatientDto dto, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        try
        {
            var response = await _httpClient.PatchAsJsonAsync($"api/patients/{id}", dto, ct);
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

    public async Task<bool> DeletePatientItemAsync(int id, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        try
        {
            var response = await _httpClient.DeleteAsync($"api/patients/{id}", ct);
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