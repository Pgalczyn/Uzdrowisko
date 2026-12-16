using System;
using System.Linq;
using System.Text.Json;

namespace Uzdrowisko.DesktopUI.Services.Common;

public class ValidationErrors
{
    public static string ExtractValidationErrors(string rawContent)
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
}