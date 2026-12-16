using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.Employee;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using Uzdrowisko.DesktopUI.Services.Common;

namespace Uzdrowisko.DesktopUI.Services;

public class EmployeeService : IEmployeeService
{
    private readonly HttpClient _httpClient;

    public EmployeeService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }


    public async Task<IReadOnlyList<EmployeeItem>> GetAllEmployeesAsync(CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        
        try
        {
            var dtos = await _httpClient.GetFromJsonAsync<List<EmployeeResponseDto>>($"api/employee", ct);
            if (dtos == null) return Array.Empty<EmployeeItem>();
            
            return dtos.Select(EmployeeItem.FromDto).ToList();
        }
        catch (HttpRequestException)
        {
            return Array.Empty<EmployeeItem>();
        }

    }

    public async Task<EmployeeItem?> GetEmployeeItemAsync(int id, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        
        try
        {
            var dto = await _httpClient.GetFromJsonAsync<EmployeeResponseDto>($"api/employee/{id}", ct);
            
            return dto is not null ? EmployeeItem.FromDto(dto) : null;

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

    public async Task<(EmployeeItem? Employee, string? ErrorMessage)> CreateEmployeeItemAsync(RegisterEmployeeDto dto, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        try
        {
            var response =await _httpClient.PostAsJsonAsync("api/employee/register",dto, ct);
            if (response.IsSuccessStatusCode)
            {
                var createdDto = await response.Content.ReadFromJsonAsync<EmployeeResponseDto>(cancellationToken: ct);
                return createdDto is not null
                    ? (EmployeeItem.FromDto(createdDto), null)
                    : (null, "Serwer zwrócił pustą odpowiedź po utworzeniu pracownika.");
            }
            
            var rawContent = await response.Content.ReadAsStringAsync(ct);

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var conflictMessage = rawContent.Trim('"');
                return (null, string.IsNullOrWhiteSpace(conflictMessage)
                    ? "Pracownik o podanych danych już istnieje w systemie."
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
            return "Niepoprawne dane wejściowe.";
        }

        var cleaned = rawContent.Trim('"');
        return string.IsNullOrWhiteSpace(cleaned) ? "Niepoprawne dane wejściowe." : cleaned;
    }
    public  async Task<bool>  UpdateEmployeeItemAsync(int id,UpdateEmployeeDto dto, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        
        try
        {
            var response = await _httpClient.PatchAsJsonAsync($"api/employee/{id}", dto, ct);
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

    public async Task<bool> DeleteEmployeeItemAsync(int id, CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        try
        {
            var response = await _httpClient.DeleteAsync($"api/employee/{id}", ct);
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