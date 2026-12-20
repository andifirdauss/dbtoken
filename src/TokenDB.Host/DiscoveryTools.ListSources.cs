using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using TokenDB.Application;

namespace TokenDB.Host;

public sealed partial class DiscoveryTools
{
    /// <summary>Meneruskan permintaan ke layanan, lalu membungkus daftar sumber sebagai hasil MCP. Contoh: { "sources": ["hr"] }.</summary>
    [McpServerTool(Name = "list_sources", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("List source IDs approved for this TokenDB process.")]
    public static CallToolResult ListSources(IDiscoveryService discovery) => Result(new { sources = discovery.ListSources() });
}
