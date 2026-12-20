using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using TokenDB.Application;
using TokenDB.Domain;

namespace TokenDB.Host;

public sealed partial class DiscoveryTools
{
    /// <summary>Menerjemahkan subset SELECT dan memakai jalur query yang sama. Contoh: SELECT nik FROM employee tetap menghasilkan token.</summary>
    [McpServerTool(Name = "execute_sql", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Translate a restricted SQL Server SELECT projection; no joins, filters, aliases, or expressions.")]
    public static Task<CallToolResult> ExecuteSqlAsync(ISqlProjectionParser parser, IQueryService service, IQueryAuditSink audit,
        IQueryAdmission admission, ApprovedCatalog catalog, AnalysisAccess access, Guid scopeId, string source, string sql,
        CancellationToken cancellationToken, int limit = 100)
    {
        if (!access.Sources.Contains(source, StringComparer.Ordinal) ||
            !catalog.Sources.Any(s => s.Id == source && s.Provider == DatabaseProvider.SqlServer))
            return Task.FromResult(Result(new { code = "SQL_UNSUPPORTED" }, isError: true));
        try
        {
            var query = parser.Parse(source, sql, limit);
            return QueryDataAsync(service, audit, admission, access, scopeId, query, cancellationToken);
        }
        catch (ScopeException error) { return Task.FromResult(Result(new { code = error.Message }, isError: true)); }
    }
}
