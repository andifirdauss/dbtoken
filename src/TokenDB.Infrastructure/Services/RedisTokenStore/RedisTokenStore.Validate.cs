using TokenDB.Domain;

namespace TokenDB.Infrastructure;

public sealed partial class RedisTokenStore
{
    /// <summary>Memeriksa kepemilikan dan memperbarui TTL idle. Contoh: scope yang sudah kedaluwarsa menghasilkan SCOPE_EXPIRED.</summary>
    public void Validate(ScopeRequest request) => Execute("validate", request);
}
