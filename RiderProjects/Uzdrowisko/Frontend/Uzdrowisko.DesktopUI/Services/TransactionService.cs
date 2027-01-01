using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.Transaction;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using Uzdrowisko.DesktopUI.Services.Common;
using System;
using System.Linq;

namespace Uzdrowisko.DesktopUI.Services;

public class TransactionService : ITransactionsService
{
    private readonly HttpClient _httpClient;
    public TransactionService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }
    
    public async Task<IReadOnlyList<TransactionItem>> GetTransactionByPatientId(int patientId,CancellationToken ct = default)
    {
        _httpClient.EnsureAuthHeader();
        
        
        try
        {
            var dtos = await _httpClient.GetFromJsonAsync<List<TransactionResponseDto>>($"api/Transaction/{patientId}", ct);
            if (dtos == null) return Array.Empty<TransactionItem>();
            
            return dtos.Select(TransactionItem.FromDto).ToList();
        }
        catch (HttpRequestException)
        {
            return Array.Empty<TransactionItem>();
        }
    }

    
    public async Task<(TransactionItem?,string? ErrorMessage)>CreateTransaction(CreateTransactionDto createTransactionDto,CancellationToken ct = default)
    {
        _httpClient.EnsureAuthHeader();
        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/Transaction", createTransactionDto, ct);
            // Console.WriteLine(response);
            if (!response.IsSuccessStatusCode)
            {
                return (null,"Transakcja nie mogła zostać zrealizowana");
            }

            var createdDto = await response.Content.ReadFromJsonAsync<TransactionResponseDto>(cancellationToken: ct);

            return (createdDto is not null ? TransactionItem.FromDto(createdDto) : null,null);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return (null,"Błąd HTTP");
        }
        
    }

    public async Task<bool> MarkTransactionAsPaidOff(int transactionId, CancellationToken ct = default)
    {
        _httpClient.EnsureAuthHeader();

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Patch, $"api/Transaction/{transactionId}/paid");
            var response = await _httpClient.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync(ct)}");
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