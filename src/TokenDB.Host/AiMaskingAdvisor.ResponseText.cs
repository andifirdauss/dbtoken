using System.Text.Json;
using TokenDB.Domain;

namespace TokenDB.Host;

internal sealed partial class AiMaskingAdvisor
{
    /// <summary>Mengambil hanya blok teks jawaban. Contoh: blok reasoning OpenAI tidak ikut dibaca sebagai JSON aturan.</summary>
    private static string ResponseText(string provider, JsonElement root) => provider switch
    {
        "openai" => string.Concat(root.GetProperty("output").EnumerateArray()
            .Where(item => item.GetProperty("type").GetString() == "message")
            .SelectMany(item => item.GetProperty("content").EnumerateArray())
            .Where(item => item.GetProperty("type").GetString() == "output_text")
            .Select(item => item.GetProperty("text").GetString())),
        "claude" => string.Concat(root.GetProperty("content").EnumerateArray()
            .Where(item => item.GetProperty("type").GetString() == "text").Select(item => item.GetProperty("text").GetString())),
        "google" => string.Concat(root.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts").EnumerateArray()
            .Where(item => !item.TryGetProperty("thought", out var thought) || !thought.GetBoolean())
            .Select(item => item.GetProperty("text").GetString())),
        _ => root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()
            ?? throw new ScopeException("INVALID_AI_RESPONSE")
    };
}
