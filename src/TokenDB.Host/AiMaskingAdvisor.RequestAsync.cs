using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using TokenDB.Domain;

namespace TokenDB.Host;

internal sealed partial class AiMaskingAdvisor
{
    /// <summary>Mengirim metadata dengan format resmi tiap API dan mengambil teks terbatas. Contoh: Gemini mengembalikan JSON lewat candidates.</summary>
    private async Task<string> RequestAsync((string Provider, Uri Endpoint, string? Key) settings, string model, string metadata,
        CancellationToken cancellationToken)
    {
        var endpoint = settings.Provider == "google" ? new Uri(settings.Endpoint, Uri.EscapeDataString(model) + ":generateContent") : settings.Endpoint;
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        object payload = settings.Provider switch
        {
            "openai" => new { model, instructions = Instruction, input = metadata, max_output_tokens = 4096, store = false },
            "claude" => new { model, system = Instruction, max_tokens = 4096, messages = new[] { new { role = "user", content = metadata } } },
            "google" => new { systemInstruction = new { parts = new[] { new { text = Instruction } } },
                contents = new[] { new { parts = new[] { new { text = metadata } } } }, generationConfig = new { responseMimeType = "application/json", maxOutputTokens = 4096 } },
            _ => new { model, max_tokens = 4096, messages = new[] { new { role = "system", content = Instruction }, new { role = "user", content = metadata } } }
        };
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        if (settings.Provider == "claude")
        {
            request.Headers.Add("x-api-key", settings.Key);
            request.Headers.Add("anthropic-version", "2023-06-01");
        }
        else if (settings.Provider == "google") request.Headers.Add("x-goog-api-key", settings.Key);
        else if (!string.IsNullOrWhiteSpace(settings.Key)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.Key);

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new ScopeException("AI_REQUEST_FAILED");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[256 * 1024 + 1];
        var length = await stream.ReadAtLeastAsync(buffer, buffer.Length, false, cancellationToken);
        if (length == buffer.Length) throw new ScopeException("INVALID_AI_RESPONSE");
        using var doc = JsonDocument.Parse(buffer.AsMemory(0, length));
        return ResponseText(settings.Provider, doc.RootElement);
    }
}
