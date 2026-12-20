using System.Text.Json;
using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public sealed partial class RedisTokenStore
{
    /// <summary>Menyusun identitas dan izin kanonis untuk Redis. Contoh: daftar ops,hr setara dengan hr,ops.</summary>
    private (string Owner, string Grant) AccessKeys(AnalysisAccess access)
    {
        if (access.PrincipalId is not { Length: > 0 and <= 256 } || access.TenantId is not { Length: > 0 and <= 256 } ||
            access.Sources is null || access.Sources.Count is < 1 or > 32)
            throw new ScopeException("SCOPE_FORBIDDEN");
        var sources = access.Sources.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (sources.Any(id => !_catalog.Sources.Any(source => source.Id == id))) throw new ScopeException("SCOPE_FORBIDDEN");
        return (JsonSerializer.Serialize(new[] { access.PrincipalId, access.TenantId }),
            JsonSerializer.Serialize(new { access.PolicyVersion, Sources = sources }));
    }
}
