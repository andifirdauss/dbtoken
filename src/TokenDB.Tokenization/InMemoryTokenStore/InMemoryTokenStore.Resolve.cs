using TokenDB.Domain;

namespace TokenDB.Tokenization;

public sealed partial class InMemoryTokenStore
{
    /// <summary>Mencari token di grup kolom pada scope yang sah. Contoh: NIK_1 dari hr tidak mengembalikan nilai jika grup hr/NIK belum punya token itu.</summary>
    public string Resolve(ScopeRequest request, string source, string table, string column, string token)
    {
        lock (_gate)
        {
            var state = GetScope(request);
            var key = GetGroup(state, source, table, column);
            if (token is { Length: > 0 and <= 43 } && state.Groups.TryGetValue(key, out var group) &&
                group.Reverse.TryGetValue(token, out var value)) return value;
            throw new ScopeException("TOKEN_UNKNOWN");
        }
    }
}
