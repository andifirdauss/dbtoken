using System.ComponentModel;
using System.Diagnostics;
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
    public static async Task<CallToolResult> QueryDataAsync(IQueryService service, IQueryAuditSink audit, IQueryAdmission admission, AnalysisAccess access, Guid scopeId,
        QueryInput query, CancellationToken cancellationToken)
    {
        var requestId = Guid.NewGuid();
        var started = Stopwatch.GetTimestamp();
        var outcome = QueryOutcome.Rejected;
        var rowCount = 0;
        try
        {
            using var slot = admission.TryEnter();
            if (slot is null) return Result(new { code = "QUERY_RATE_LIMITED" }, isError: true);
            var response = await service.ExecuteAsync(new ScopeRequest(scopeId, access), query, cancellationToken);
            var result = new CallToolResult { StructuredContent = JsonSerializer.SerializeToElement(response, JsonSerializerOptions.Web) };
            rowCount = response.Rows.Count;
            outcome = QueryOutcome.Succeeded;
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { outcome = QueryOutcome.Cancelled; throw; }
        catch (ScopeException error) { return Result(new { code = error.Message }, isError: true); }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Result(new { code = "QUERY_UNAVAILABLE" }, isError: true);
        }
        finally
        {
            audit.Record(new QueryAuditEvent(requestId, outcome, access.PolicyVersion, rowCount,
                (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds));
        }
    }
}
