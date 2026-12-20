using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace TokenDB.Host;

public sealed partial class DiscoveryTools
{
    /// <summary>Membentuk hasil MCP dari JSON terstruktur dan teks cadangan. Contoh: NOT_FOUND dikirim sebagai objek dengan isError aktif.</summary>
    private static CallToolResult Result<T>(T value, bool isError = false)
    {
        var json = JsonSerializer.SerializeToElement(value, JsonSerializerOptions.Web);
        return new CallToolResult
        {
            IsError = isError,
            StructuredContent = json,
            Content = [new TextContentBlock { Text = json.GetRawText() }]
        };
    }
}
