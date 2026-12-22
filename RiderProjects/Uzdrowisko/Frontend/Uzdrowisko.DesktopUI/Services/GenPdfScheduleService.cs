using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.Services;

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

public class GenPdfScheduleService : IGenPdfSchedule
{
    private readonly HttpClient _httpClient;
    

    public GenPdfScheduleService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    private static IStorageProvider? GetStorageProvider()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            return desktop.MainWindow?.StorageProvider;
        return null;
    }
    
    public async Task<(bool IsSuccess, string? ErrorMessage)> GenPdfSchedule(int patientId, CancellationToken ct)
    {
        try
        {
            var response = await _httpClient.GetAsync($"api/Appointment/{patientId}", ct);

            if (response.IsSuccessStatusCode)
            {
                
                var pdfBytes = await response.Content.ReadAsByteArrayAsync(ct);
                var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                               ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                               ?? "$plan-zabiegow-{patientId}.pdf";
                
                
                var storageProvider = GetStorageProvider();
                if (storageProvider is null)
                    return (false, "Nie znaleziono aktywnego okna aplikacji.");
                
                var file = await storageProvider.SaveFilePickerAsync(
                    new FilePickerSaveOptions
                    {
                        Title = "Zapisz plan zabiegów",
                        SuggestedFileName = fileName,
                        DefaultExtension = "pdf",
                        ShowOverwritePrompt = true,
                        FileTypeChoices =
                        [
                            new FilePickerFileType("Dokument PDF")
                            {
                                Patterns = ["*.pdf"]
                            }
                        ]
                    });
                if (file is null) return (false, "Anulowano zapis pliku");
                
                await using var stream = await file.OpenWriteAsync();
                stream.SetLength(0);
                await stream.WriteAsync(pdfBytes, ct);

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
}