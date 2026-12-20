using TokenDB.Domain;

namespace TokenDB.Host;

internal sealed partial class AiMaskingAdvisor
{
    /// <summary>Memilih endpoint resmi atau 9router loopback, dengan kredensial environment. Contoh: Claude memakai ANTHROPIC_API_KEY.</summary>
    private static (string Provider, Uri Endpoint, string? Key) Settings(string provider, string? overrideUrl)
    {
        var (url, variable) = provider switch
        {
            "openai" => ("https://api.openai.com/v1/responses", "OPENAI_API_KEY"),
            "claude" => ("https://api.anthropic.com/v1/messages", "ANTHROPIC_API_KEY"),
            "google" => ("https://generativelanguage.googleapis.com/v1beta/models/", "GEMINI_API_KEY"),
            "9router" => (overrideUrl ?? Environment.GetEnvironmentVariable("TOKENDB_9ROUTER_URL") ?? "http://127.0.0.1:20128/v1/chat/completions", "TOKENDB_9ROUTER_API_KEY"),
            _ => throw new ScopeException("INVALID_AI_PROVIDER")
        };
        if ((overrideUrl is not null && provider != "9router") || !Uri.TryCreate(url, UriKind.Absolute, out var endpoint) ||
            (provider == "9router" && (endpoint is not { Scheme: "http" or "https", UserInfo.Length: 0, Query.Length: 0, Fragment.Length: 0 } ||
                endpoint.Host != "127.0.0.1" || !endpoint.AbsolutePath.EndsWith("/chat/completions", StringComparison.Ordinal))))
            throw new ScopeException("INVALID_AI_ENDPOINT");
        var key = Environment.GetEnvironmentVariable(variable);
        if (provider != "9router" && string.IsNullOrWhiteSpace(key)) throw new ScopeException("AI_KEY_UNAVAILABLE");
        return (provider, endpoint, key);
    }
}
