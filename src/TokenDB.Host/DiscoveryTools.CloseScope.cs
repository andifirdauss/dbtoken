using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using TokenDB.Domain;
using TokenDB.Tokenization;

namespace TokenDB.Host;

public sealed partial class DiscoveryTools
{
    /// <summary>Menghapus scope milik klien lokal. Contoh: scope yang ditutup tidak dapat melakukan query berikutnya.</summary>
    [McpServerTool(Name = "close_scope", ReadOnly = false, Destructive = true, OpenWorld = false)]
    [Description("Close an analysis scope and delete its token mappings.")]
    public static CallToolResult CloseScope(IAnalysisScopeService scopes, AnalysisAccess access, Guid scopeId)
    {
        try
        {
            scopes.Expire(new ScopeRequest(scopeId, access));
            return Result(new { closed = true });
        }
        catch (ScopeException error) { return Result(new { code = error.Message }, isError: true); }
    }
}
