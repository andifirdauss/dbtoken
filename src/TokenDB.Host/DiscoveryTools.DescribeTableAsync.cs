using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using TokenDB.Application;
using TokenDB.Domain;

namespace TokenDB.Host;

public sealed partial class DiscoveryTools
{
    /// <summary>Meminta deskripsi kolom dan mengemas hasil untuk MCP. Contoh: hr/employee mengembalikan metadata nik tanpa isi kolom.</summary>
    [McpServerTool(Name = "describe_table", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Describe approved columns for an approved table without reading any rows.")]
    public static async Task<CallToolResult> DescribeTableAsync(IDiscoveryService discovery, AnalysisAccess access,
        [Description("Approved source ID.")] string source, [Description("Approved table ID.")] string table,
        CancellationToken cancellationToken)
    {
        if (!access.Sources.Contains(source, StringComparer.Ordinal)) return Result(new { code = "NOT_FOUND" }, isError: true);
        try { return Result(await discovery.DescribeTableAsync(source, table, cancellationToken)); }
        catch (DiscoveryException error) { return Result(new { code = error.Message }, isError: true); }
    }
}
