using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.Flood;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using Uzdrowisko.DesktopUI.Services.Common;

namespace Uzdrowisko.DesktopUI.Services;

public class FloodService : IFloodService
{
    
    private readonly HttpClient _httpClient;

    public FloodService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }
    public async Task<bool> RescheduleAppointmentsFlood(FloodDto floodDto,CancellationToken ct)
    {
        _httpClient.EnsureAuthHeader();
        
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/Appointment/reschedule-flood",floodDto, ct);
            // Console.WriteLine(response.StatusCode);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }


    }
}