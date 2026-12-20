using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using TokenDB.Domain;
using TokenDB.Tokenization;

namespace TokenDB.Host;

public sealed partial class DiscoveryTools
{
    /// <summary>Membuat scope memakai izin proses lokal. Contoh: scope baru dapat dipakai untuk query employee dan attendance.</summary>
    [McpServerTool(Name = "create_scope", ReadOnly = false, Destructive = false, OpenWorld = false)]
    [Description("Create an analysis scope for subsequent queries.")]
    public static CallToolResult CreateScope(IAnalysisScopeService scopes, AnalysisAccess access)
    {
        try { return Result(new { scopeId = scopes.Create(access) }); }
        catch (ScopeException error) { return Result(new { code = error.Message }, isError: true); }
    }
}
