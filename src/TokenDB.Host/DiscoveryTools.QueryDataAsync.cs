using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using TokenDB.Application;
using TokenDB.Domain;

namespace TokenDB.Host;

public sealed partial class DiscoveryTools
{
    /// <summary>Menggabungkan referensi scope dengan izin proses, lalu mengirim hasil aman. Contoh: filter token NIK_1 mengembalikan baris attendance yang disetujui.</summary>
    [McpServerTool(Name = "query_data", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Query approved columns and optionally filter them by exact text or scope token.")]
    public static async Task<CallToolResult> QueryDataAsync(IQueryService service, AnalysisAccess access, Guid scopeId,
        QueryInput query, CancellationToken cancellationToken)
    {
        try
        {
            var response = await service.ExecuteAsync(new ScopeRequest(scopeId, access), query, cancellationToken);
            return new CallToolResult { StructuredContent = JsonSerializer.SerializeToElement(response, JsonSerializerOptions.Web) };
        }
        catch (ScopeException error) { return Result(new { code = error.Message }, isError: true); }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Result(new { code = "QUERY_UNAVAILABLE" }, isError: true);
        }
    }
}
