using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public sealed partial class RedisTokenStore
{
    /// <summary>Membuat atau mengambil token dari Redis. Contoh: 0012 kembali sebagai NIK_1 pada kedua host.</summary>
    public string? Tokenize(ScopeRequest request, string source, string table, string column, string? value)
    {
        var group = GetGroup(request, source, table, column);
        if (value is null) { Validate(request); return null; }
        if (value.Length > _limits.MaxValueLength) throw new ScopeException("TOKEN_VALUE_TOO_LARGE");
        return Execute("tokenize", request, $"{source}:{group}", group, value);
    }
}
