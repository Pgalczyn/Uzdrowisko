using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.Role;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using Uzdrowisko.DesktopUI.Services.Common;

namespace Uzdrowisko.DesktopUI.Services;

public class RoleService : IRoleService
{
    private readonly HttpClient _httpClient;
    public RoleService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<RoleItem>> GetAllRolesItemsAsync(CancellationToken ct = default)
    {
        _httpClient.EnsureAuthHeader();
        try
        {
            var dtos = await _httpClient.GetFromJsonAsync<List<RoleDto>>($"api/Roles", ct);
            if (dtos == null) return Array.Empty<RoleItem>();
            
            return dtos.Select(RoleItem.FromDto).ToList();
        }
        catch (HttpRequestException)
        {
            return Array.Empty<RoleItem>();
        }
        
    }
    

    public async Task<RoleItem?> GetRoleItemAsync(int id, CancellationToken ct = default)
    {
        _httpClient.EnsureAuthHeader();
        try
        {
            var dto = await _httpClient.GetFromJsonAsync<RoleDto>($"api/Roles/{id}", ct);
            
            return dto is not null ? RoleItem.FromDto(dto) : null;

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

    
}