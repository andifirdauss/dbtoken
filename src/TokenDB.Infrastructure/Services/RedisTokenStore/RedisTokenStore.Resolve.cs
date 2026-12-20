using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public sealed partial class RedisTokenStore
{
    /// <summary>Menerjemahkan token dalam scope dan grup yang sah. Contoh: NIK_1 dipulihkan menjadi 0012 untuk filter internal.</summary>
    public string Resolve(ScopeRequest request, string source, string table, string column, string token)
    {
        var group = GetGroup(request, source, table, column);
        if (token is not { Length: > 0 and <= 43 }) { Validate(request); throw new ScopeException("TOKEN_UNKNOWN"); }
        return Execute("resolve", request, $"{source}:{group}", group, token)!;
    }
}
