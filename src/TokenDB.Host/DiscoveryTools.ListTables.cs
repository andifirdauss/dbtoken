using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using TokenDB.Application;
using TokenDB.Domain;

namespace TokenDB.Host;

public sealed partial class DiscoveryTools
{
    /// <summary>Meminta daftar tabel suatu sumber dan mengemas hasil atau kode aman. Contoh: hr mengembalikan employee.</summary>
    [McpServerTool(Name = "list_tables", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("List approved table IDs for an approved source.")]
    public static CallToolResult ListTables(IDiscoveryService discovery, AnalysisAccess access, [Description("Approved source ID.")] string source)
    {
        if (!access.Sources.Contains(source, StringComparer.Ordinal)) return Result(new { code = "NOT_FOUND" }, isError: true);
        try { return Result(new { tables = discovery.ListTables(source) }); }
        catch (DiscoveryException error) { return Result(new { code = error.Message }, isError: true); }
    }
}
