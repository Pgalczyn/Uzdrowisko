using System;
using System.Net;
using System.Text.Json;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos;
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
                return (null, ValidationErrors.ExtractValidationErrors(rawContent));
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


    public async Task<string?> UpdatePatientItemAsync(int id, UpdatePatientDto dto, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();

        try
        {
            var response = await _httpClient.PatchAsJsonAsync($"api/Patients/{id}", dto, ct);

            if (response.IsSuccessStatusCode)
                return null;

            var body = await response.Content.ReadAsStringAsync(ct);
            Console.WriteLine($"{(int)response.StatusCode} {body}");

            return string.IsNullOrWhiteSpace(body)
                ? $"Błąd serwera ({(int)response.StatusCode})."
                : body.Trim('"');
        }
        catch (HttpRequestException)
        {
            return "Brak połączenia z serwerem.";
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

    public async Task<string?> ChangePasswordItemAsync(int userId, ChangePasswordDto dto, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        try
        {
            var response = await _httpClient.PatchAsJsonAsync($"api/patients/{userId}/password", dto, ct);
            if (response.IsSuccessStatusCode) return null;
            

            var body = await response.Content.ReadAsStringAsync(ct);
            Console.WriteLine(body);
            Console.WriteLine($"{(int)response.StatusCode} {body} czy to wgl działa");
            return string.IsNullOrWhiteSpace(body) ? $"Błąd ({(int)response.StatusCode})" : body.Trim('"');
        }
        catch (HttpRequestException)
        {
            return "Brak połączenia z serwerem.";
        }
    }
}